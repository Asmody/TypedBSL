using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Codegen;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Passes;

/// <summary>
/// UFCS (Uniform Function Call Syntax) — только для интринсиков:
///   arr.Преобразовать(f)  →  Преобразовать(arr, f)
///
/// НЕ разворачивает:
///   - пользовательские функции (hazard модульного неймспейса 1С);
///   - вызовы через имя модуля проекта: `Коллекции.Преобразовать(...)`
///     остаётся как есть, потому что `Коллекции` — модуль, а не переменная.
///     Такая запись — ошибка пользователя (интринсики не живут в модулях),
///     её поймает `SemanticAnalyzer`.
/// </summary>
public sealed class UfcsDesugarPass : IAstPass
{
    public string Name => "UFCS Desugar";

    public PassResult Run(ModuleAst module, PassContext context)
    {
        var knownModules = context.Project?.ByName.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase)
                           ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var newDecls = new List<FuncDeclAst>(module.Declarations.Count);
        foreach (var f in module.Declarations)
            newDecls.Add(f with { Body = RewriteBlock(f.Body, knownModules) });

        var newTopLevel = RewriteBlock(module.TopLevelStatements, knownModules);

        return new PassResult(module with
        {
            Declarations = newDecls,
            TopLevelStatements = newTopLevel,
        }, Array.Empty<Diagnostic>());
    }

    // ───────────── statements ─────────────

    private BlockStmtAst RewriteBlock(BlockStmtAst block, HashSet<string> knownModules)
    {
        var stmts = new List<StmtAst>(block.Statements.Count);
        foreach (var s in block.Statements) stmts.Add(RewriteStmt(s, knownModules));
        return block with { Statements = stmts };
    }

    private StmtAst RewriteStmt(StmtAst stmt, HashSet<string> knownModules)
    {
        switch (stmt)
        {
            case AssignmentStmtAst a:
                return a with
                {
                    Target = RewriteExpr(a.Target, knownModules),
                    Value = RewriteExpr(a.Value, knownModules),
                };
            case CallStmtAst c:
                return c with { Call = (CallExprAst)RewriteExpr(c.Call, knownModules) };
            case ReturnStmtAst r:
                return r with { Value = r.Value is null ? null : RewriteExpr(r.Value, knownModules) };
            case IfStmtAst i:
                {
                    var newElseIfs = new List<(ExprAst, BlockStmtAst)>();
                    foreach (var (cond, body) in i.ElseIfs)
                        newElseIfs.Add((RewriteExpr(cond, knownModules), RewriteBlock(body, knownModules)));
                    return i with
                    {
                        Condition = RewriteExpr(i.Condition, knownModules),
                        ThenBody = RewriteBlock(i.ThenBody, knownModules),
                        ElseIfs = newElseIfs,
                        ElseBody = i.ElseBody is null ? null : RewriteBlock(i.ElseBody, knownModules),
                    };
                }
            case WhileStmtAst w:
                return w with
                {
                    Condition = RewriteExpr(w.Condition, knownModules),
                    Body = RewriteBlock(w.Body, knownModules),
                };
            case ForStmtAst f:
                return f with
                {
                    From = RewriteExpr(f.From, knownModules),
                    To = RewriteExpr(f.To, knownModules),
                    Body = RewriteBlock(f.Body, knownModules),
                };
            case ForEachStmtAst fe:
                return fe with
                {
                    In = RewriteExpr(fe.In, knownModules),
                    Body = RewriteBlock(fe.Body, knownModules),
                };
            case TryStmtAst t:
                return t with
                {
                    TryBody = RewriteBlock(t.TryBody, knownModules),
                    ExceptBody = RewriteBlock(t.ExceptBody, knownModules),
                };
            case RaiseStmtAst ra:
                return ra with { Value = ra.Value is null ? null : RewriteExpr(ra.Value, knownModules) };
            case ExecuteStmtAst ex:
                return ex with { Arg = RewriteExpr(ex.Arg, knownModules) };
            case AddHandlerStmtAst ah:
                return ah with
                {
                    Event = RewriteExpr(ah.Event, knownModules),
                    Handler = RewriteExpr(ah.Handler, knownModules),
                };
            case RemoveHandlerStmtAst rh:
                return rh with
                {
                    Event = RewriteExpr(rh.Event, knownModules),
                    Handler = RewriteExpr(rh.Handler, knownModules),
                };
            case WaitStmtAst ws:
                return ws with { Operand = RewriteExpr(ws.Operand, knownModules) };
            case LabelStmtAst lbl:
                return lbl.Inner is null ? lbl : lbl with { Inner = RewriteStmt(lbl.Inner, knownModules) };
            case BlockStmtAst b:
                return RewriteBlock(b, knownModules);
            default:
                return stmt;
        }
    }

    // ───────────── expressions ─────────────

    private ExprAst RewriteExpr(ExprAst expr, HashSet<string> knownModules)
    {
        switch (expr)
        {
            case LiteralExprAst:
            case IdentifierExprAst:
                return expr;
            case MemberAccessExprAst m:
                return m with { Target = RewriteExpr(m.Target, knownModules) };
            case IndexAccessExprAst ix:
                return ix with
                {
                    Target = RewriteExpr(ix.Target, knownModules),
                    Index = RewriteExpr(ix.Index, knownModules),
                };
            case BinaryExprAst b:
                return b with
                {
                    Left = RewriteExpr(b.Left, knownModules),
                    Right = RewriteExpr(b.Right, knownModules),
                };
            case UnaryExprAst u:
                return u with { Operand = RewriteExpr(u.Operand, knownModules) };
            case TernaryExprAst t:
                return t with
                {
                    Condition = RewriteExpr(t.Condition, knownModules),
                    Then = RewriteExpr(t.Then, knownModules),
                    Else = RewriteExpr(t.Else, knownModules),
                };
            case NewExprAst n:
                return n with
                {
                    TypeExpr = n.TypeExpr is null ? null : RewriteExpr(n.TypeExpr, knownModules),
                    Arguments = n.Arguments
                        .Select(a => a is null ? null : RewriteExpr(a, knownModules))
                        .ToList(),
                };
            case WaitExprAst w:
                return w with { Operand = RewriteExpr(w.Operand, knownModules) };
            case LambdaExprAst lam:
                if (lam.BlockBody is not null)
                    return lam with { BlockBody = RewriteBlock(lam.BlockBody, knownModules) };
                return lam with { Body = RewriteExpr(lam.Body, knownModules) };
            case CallExprAst c:
                return RewriteCall(c, knownModules);
            default:
                return expr;
        }
    }

    private ExprAst RewriteCall(CallExprAst c, HashSet<string> knownModules)
    {
        var newTarget = RewriteExpr(c.Target, knownModules);
        var newArgs = c.Arguments.Select(a => a is null ? null : RewriteExpr(a, knownModules)).ToList();

        // UFCS: X.M(args) → M(X, args), но ТОЛЬКО для интринсиков,
        // и только если X — не имя модуля проекта.
        if (newTarget is MemberAccessExprAst m
            && IntrinsicRegistry.TryGet(m.Member, out _)
            && !IsModuleAccess(m.Target, knownModules))
        {
            var ufcsArgs = new List<ExprAst?> { m.Target };
            ufcsArgs.AddRange(newArgs);
            return new CallExprAst(c.Span,
                new IdentifierExprAst(c.Span, m.Member),
                ufcsArgs);
        }

        return c with { Target = newTarget, Arguments = newArgs };
    }

    private static bool IsModuleAccess(ExprAst target, HashSet<string> knownModules)
        => target is IdentifierExprAst id && knownModules.Contains(id.Name);
}
