using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation.Project;
using TypedBsl.Compiler.Semantics;
using BslType = TypedBsl.Compiler.Semantics.Type;

namespace TypedBsl.Compiler.Compilation.Passes;

/// <summary>
/// Десугаризация <see cref="CaseExprAst"/> в statement-последовательность.
///
/// <code>
/// X = Выбор R
///     Когда Ok  => R.Value
///     Когда Err => 0
/// КонецВыбора;
/// </code>
/// →
/// <code>
/// __match_0 = Неопределено;
/// Если ЭтоТипЗнч(R, Ok) Тогда
///     __match_0 = R.Value;
/// ИначеЕсли ЭтоТипЗнч(R, Err) Тогда
///     __match_0 = 0;
/// КонецЕсли;
/// X = __match_0;
/// </code>
///
/// Паттерн → условие:
///   literal → <c>Y = literal</c>
///   Record  → <c>ЭтоТипЗнч(Y, Ok)</c> (или <c>ЭтоТипЗнч(Y, "A.Ok")</c> для cross-module)
///   primitive → <c>ТипЗнч(Y) = Тип("Строка")</c>
///   Иначе → <c>Иначе</c> в If-цепочке (или отсутствие ветки, если exhaustive)
///
/// Разрешено только в позициях <c>X = CaseExprAst</c> и <c>Возврат CaseExprAst</c>.
/// Вложенные в другие выражения (<c>f(Case)</c>, <c>Если Case Тогда</c>) —
/// диагностика с подсказкой вынести в переменную.
/// </summary>
public sealed class MatchDesugarPass : IAstPass
{
    public string Name => "MatchDesugar";

    public PassResult Run(ModuleAst module, PassContext ctx)
    {
        var diagnostics = new List<Diagnostic>();
        var counter = new Counter();
        // ProjectContext доступен через ctx.Project (тот же accessor,
        // что используется в SemanticAnalyzePass.Run). Get<T> — keyed
        // store для CommentAttachments, для ProjectContext не работает.
        var project = ctx.Project;

        var newDecls = new List<FuncDeclAst>();
        foreach (var f in module.Declarations)
            newDecls.Add(DesugarFunc(f, module, project, diagnostics, counter));

        var newModuleVars = new List<VarDeclAst>(module.Variables);
        var newTopLevel = DesugarBlock(
            module.TopLevelStatements, module, project, diagnostics, counter, newModuleVars);

        return new PassResult(
            module with
            {
                Declarations = newDecls,
                TopLevelStatements = newTopLevel,
                Variables = newModuleVars,
            },
            diagnostics);
    }

    private sealed class Counter { public int Value; }

    // ───────────── func / block / stmt ─────────────

    private FuncDeclAst DesugarFunc(
        FuncDeclAst f, ModuleAst module, ProjectContext? project,
        List<Diagnostic> diags, Counter counter)
    {
        var newVars = new List<VarDeclAst>(f.LocalVars);
        var newBody = DesugarBlock(f.Body, module, project, diags, counter, newVars);
        return f with { Body = newBody, LocalVars = newVars };
    }

    private BlockStmtAst DesugarBlock(
        BlockStmtAst block, ModuleAst module, ProjectContext? project,
        List<Diagnostic> diags, Counter counter, List<VarDeclAst> varSink)
    {
        var newStmts = new List<StmtAst>();
        foreach (var s in block.Statements)
            newStmts.AddRange(DesugarStmt(s, module, project, diags, counter, varSink));
        return block with { Statements = newStmts };
    }

    private IReadOnlyList<StmtAst> DesugarStmt(
        StmtAst stmt, ModuleAst module, ProjectContext? project,
        List<Diagnostic> diags, Counter counter, List<VarDeclAst> varSink)
    {
        switch (stmt)
        {
            case AssignmentStmtAst a when a.Value is CaseExprAst c:
                return DesugarCaseCore(a.Span, c, module, project,
                    tmp => new AssignmentStmtAst(a.Span, a.Target, tmp),
                    diags, counter, varSink);

            case ReturnStmtAst r when r.Value is CaseExprAst c:
                return DesugarCaseCore(r.Span, c, module, project,
                    tmp => new ReturnStmtAst(r.Span, tmp),
                    diags, counter, varSink);

            case IfStmtAst i:
                CheckNoNestedCase(i.Condition, diags);
                return new[] { DesugarIf(i, module, project, diags, counter, varSink) };

            case WhileStmtAst w:
                CheckNoNestedCase(w.Condition, diags);
                return new[]
                {
                    w with { Body = DesugarBlock(w.Body, module, project, diags, counter, varSink) }
                };

            case ForStmtAst fs:
                CheckNoNestedCase(fs.From, diags);
                CheckNoNestedCase(fs.To, diags);
                return new[]
                {
                    fs with { Body = DesugarBlock(fs.Body, module, project, diags, counter, varSink) }
                };

            case ForEachStmtAst fe:
                CheckNoNestedCase(fe.In, diags);
                return new[]
                {
                    fe with { Body = DesugarBlock(fe.Body, module, project, diags, counter, varSink) }
                };

            case TryStmtAst t:
                return new[]
                {
                    t with
                    {
                        TryBody = DesugarBlock(t.TryBody, module, project, diags, counter, varSink),
                        ExceptBody = DesugarBlock(t.ExceptBody, module, project, diags, counter, varSink),
                    }
                };

            case LabelStmtAst lbl when lbl.Inner is not null:
                {
                    var inner = DesugarStmt(lbl.Inner, module, project, diags, counter, varSink);
                    var innerStmt = inner.Count == 1
                        ? inner[0]
                        : new BlockStmtAst(lbl.Inner.Span, inner);
                    return new[] { lbl with { Inner = innerStmt } };
                }

            case AssignmentStmtAst a2:
                CheckNoNestedCase(a2.Value, diags);
                return new[] { stmt };

            case CallStmtAst c2:
                CheckNoNestedCase(c2.Call, diags);
                return new[] { stmt };

            case ReturnStmtAst r2 when r2.Value is not null:
                CheckNoNestedCase(r2.Value, diags);
                return new[] { stmt };

            default:
                return new[] { stmt };
        }
    }

    private IfStmtAst DesugarIf(
        IfStmtAst i, ModuleAst module, ProjectContext? project,
        List<Diagnostic> diags, Counter counter, List<VarDeclAst> varSink)
    {
        var thenBody = DesugarBlock(i.ThenBody, module, project, diags, counter, varSink);
        var elseIfs = new List<(ExprAst, BlockStmtAst)>();
        foreach (var (cond, body) in i.ElseIfs)
        {
            CheckNoNestedCase(cond, diags);
            elseIfs.Add((cond, DesugarBlock(body, module, project, diags, counter, varSink)));
        }
        var elseBody = i.ElseBody is not null
            ? DesugarBlock(i.ElseBody, module, project, diags, counter, varSink)
            : null;
        return i with { ThenBody = thenBody, ElseIfs = elseIfs, ElseBody = elseBody };
    }

    // ───────────── case core ─────────────

    private IReadOnlyList<StmtAst> DesugarCaseCore(
        SourceSpan span, CaseExprAst caseExpr, ModuleAst module, ProjectContext? project,
        Func<ExprAst, StmtAst> makeFinal,
        List<Diagnostic> diags, Counter counter, List<VarDeclAst> varSink)
    {
        var result = new List<StmtAst>();
        var tempName = $"__match_{counter.Value++}";
        var tempId = new IdentifierExprAst(span, tempName);
        varSink.Add(new VarDeclAst(span, tempName, null, false));

        // Init temp = Неопределено (защита от uninit в не-exhaustive runtime)
        result.Add(new AssignmentStmtAst(span, tempId,
            new LiteralExprAst(span, null, LiteralKind.Undefined)));

        // Selector temp (если не identifier)
        var (selector, selectorInit) = PrepareSelector(caseExpr.Selector, counter, varSink);
        if (selectorInit is not null) result.Add(selectorInit);

        // If-цепочка: temp = body в каждой ветке
        var ifStmt = BuildIfChain(caseExpr, selector, module, project,
            body => new AssignmentStmtAst(body.Span, tempId, body),
            diags, counter, varSink);
        result.Add(ifStmt);

        // Финальный statement: X = temp или Возврат temp
        result.Add(makeFinal(tempId));
        return result;
    }

    private (ExprAst Selector, StmtAst? Init) PrepareSelector(
        ExprAst selector, Counter counter, List<VarDeclAst> varSink)
    {
        if (selector is IdentifierExprAst id)
            return (id, null);

        var tempName = $"__sel_{counter.Value++}";
        varSink.Add(new VarDeclAst(selector.Span, tempName, null, false));
        var init = new AssignmentStmtAst(
            selector.Span,
            new IdentifierExprAst(selector.Span, tempName),
            selector);
        return (new IdentifierExprAst(selector.Span, tempName), init);
    }

    private IfStmtAst BuildIfChain(
        CaseExprAst caseExpr, ExprAst selector, ModuleAst module, ProjectContext? project,
        Func<ExprAst, StmtAst> makeTarget,
        List<Diagnostic> diags, Counter counter, List<VarDeclAst> varSink)
    {
        var branches = caseExpr.Branches;
        var first = branches[0];
        var firstCond = BuildCondition(selector, first.Pattern, module, project);
        var firstBody = BuildBodyBlock(first.Body, makeTarget, module, project, diags, counter, varSink);

        var elseIfs = new List<(ExprAst, BlockStmtAst)>();
        for (int i = 1; i < branches.Count; i++)
        {
            var b = branches[i];
            var cond = BuildCondition(selector, b.Pattern, module, project);
            var body = BuildBodyBlock(b.Body, makeTarget, module, project, diags, counter, varSink);
            elseIfs.Add((cond, body));
        }

        BlockStmtAst? elseBody = null;
        if (caseExpr.Else is not null)
            elseBody = BuildBodyBlock(caseExpr.Else, makeTarget, module, project, diags, counter, varSink);

        return new IfStmtAst(caseExpr.Span, firstCond, firstBody, elseIfs, elseBody);
    }

    private BlockStmtAst BuildBodyBlock(
        ExprAst body, Func<ExprAst, StmtAst> makeTarget,
        ModuleAst module, ProjectContext? project,
        List<Diagnostic> diags, Counter counter, List<VarDeclAst> varSink)
    {
        var stmts = new List<StmtAst>();
        if (body is CaseExprAst nested)
        {
            // Nested Case — рекурсивно, с тем же makeTarget в листьях
            var (nestedSel, nestedInit) = PrepareSelector(nested.Selector, counter, varSink);
            if (nestedInit is not null) stmts.Add(nestedInit);
            var nestedIf = BuildIfChain(nested, nestedSel, module, project,
                makeTarget, diags, counter, varSink);
            stmts.Add(nestedIf);
        }
        else
        {
            CheckNoNestedCase(body, diags);
            stmts.Add(makeTarget(body));
        }
        return new BlockStmtAst(body.Span, stmts);
    }

    // ───────────── condition ─────────────

    private ExprAst BuildCondition(
        ExprAst selector, CasePatternAst pattern, ModuleAst module, ProjectContext? project)
    {
        switch (pattern)
        {
            case LiteralCasePatternAst lp:
                return new BinaryExprAst(lp.Span, selector, BinaryOp.Eq, lp.Value);

            case TypeCasePatternAst tp:
                {
                    var name = tp.TypeName.ToString();

                    // Primitive? → ТипЗнч(selector) = Тип("...")
                    var fromName = TypeConversion.FromName(name);
                    if (fromName is PrimitiveType pt)
                    {
                        var typeOfCall = new CallExprAst(
                            tp.Span,
                            new IdentifierExprAst(tp.Span, "ТипЗнч"),
                            new ExprAst?[] { selector });
                        var typeNameLit = new LiteralExprAst(
                            tp.Span, "\"" + MapPrimitiveTypeName(pt.Kind) + "\"", LiteralKind.String);
                        var typeCall = new CallExprAst(
                            tp.Span,
                            new IdentifierExprAst(tp.Span, "Тип"),
                            new ExprAst?[] { typeNameLit });
                        return new BinaryExprAst(tp.Span, typeOfCall, BinaryOp.Eq, typeCall);
                    }

                    // Record (local или cross-module) → ЭтоТипЗнч(selector, Ok | "A.Ok")
                    var recordArg = ResolveRecordArg(name, module, project);
                    return new CallExprAst(
                        tp.Span,
                        new IdentifierExprAst(tp.Span, "ЭтоТипЗнч"),
                        new ExprAst?[] { selector, recordArg });
                }

            default:
                throw new InvalidOperationException("Unknown CasePattern type");
        }
    }

    private static ExprAst ResolveRecordArg(string name, ModuleAst module, ProjectContext? project)
    {
        // Qualified (A.Point) — литерал напрямую.
        if (name.Contains('.'))
            return new LiteralExprAst(
                SourceSpan.None, "\"" + name + "\"", LiteralKind.String);

        // Local Record — identifier. Codegen (EmitEtoTipZnch + _recordNames)
        // развернёт его в литерал с qualified name.
        if (module.RecordsOrEmpty.Any(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return new IdentifierExprAst(SourceSpan.None, name);

        // Cross-module Record — литерал "A.Ok".
        // ВАЖНО: rt.Name (qualified name), НЕ rt.ToString() — ToString() включает
        // "{fields}"-суффикс, runtime-маркер = голый qualified name.
        if (project?.Symbols is not null && module.ModuleName is not null)
        {
            var usings = project.ByName.TryGetValue(module.ModuleName, out var mi)
                ? mi.Usings
                : module.UsingsOrEmpty;
            var resolved = project.Symbols.ResolveUnqualified(module.ModuleName, usings, name);
            if (resolved is NameResolution.Resolved { Type: RecordType rt })
                return new LiteralExprAst(
                    SourceSpan.None, "\"" + rt.Name + "\"", LiteralKind.String);
        }

        return new IdentifierExprAst(SourceSpan.None, name);
    }

    private static string MapPrimitiveTypeName(PrimitiveKind kind) => kind switch
    {
        PrimitiveKind.Number => "Число",
        PrimitiveKind.String => "Строка",
        PrimitiveKind.Boolean => "Булево",
        PrimitiveKind.Date => "Дата",
        PrimitiveKind.Undefined => "Неопределено",
        PrimitiveKind.Null => "Null",
        _ => throw new InvalidOperationException(),
    };

    // ───────────── nested-case check ─────────────

    private static void CheckNoNestedCase(ExprAst expr, List<Diagnostic> diags)
    {
        switch (expr)
        {
            case CaseExprAst c:
                diags.Add(new Diagnostic(
                    c.Span,
                    "Выбор в этой позиции не поддерживается. " +
                    "Присвойте результат переменной: 'T = Выбор ... КонецВыбора;'",
                    DiagnosticSeverity.Error));
                return;
            case BinaryExprAst b:
                CheckNoNestedCase(b.Left, diags);
                CheckNoNestedCase(b.Right, diags);
                break;
            case UnaryExprAst u:
                CheckNoNestedCase(u.Operand, diags);
                break;
            case TernaryExprAst t:
                CheckNoNestedCase(t.Condition, diags);
                CheckNoNestedCase(t.Then, diags);
                CheckNoNestedCase(t.Else, diags);
                break;
            case MemberAccessExprAst m:
                CheckNoNestedCase(m.Target, diags);
                break;
            case IndexAccessExprAst ix:
                CheckNoNestedCase(ix.Target, diags);
                CheckNoNestedCase(ix.Index, diags);
                break;
            case CallExprAst c2:
                CheckNoNestedCase(c2.Target, diags);
                foreach (var a in c2.Arguments)
                    if (a is not null) CheckNoNestedCase(a, diags);
                break;
            case NewExprAst n:
                if (n.TypeExpr is not null) CheckNoNestedCase(n.TypeExpr, diags);
                foreach (var a in n.Arguments)
                    if (a is not null) CheckNoNestedCase(a, diags);
                break;
            case LambdaExprAst lam:
                CheckNoNestedCase(lam.Body, diags);
                break;
            case ArrayLiteralExprAst arr:
                foreach (var el in arr.Elements) CheckNoNestedCase(el.Value, diags);
                break;
            case StructLiteralExprAst s:
                foreach (var f in s.Fields)
                    switch (f)
                    {
                        case NamedStructFieldAst nf: CheckNoNestedCase(nf.Value, diags); break;
                        case SpreadStructFieldAst sf: CheckNoNestedCase(sf.Value, diags); break;
                    }
                break;
            case WaitExprAst w:
                CheckNoNestedCase(w.Operand, diags);
                break;
        }
    }
}