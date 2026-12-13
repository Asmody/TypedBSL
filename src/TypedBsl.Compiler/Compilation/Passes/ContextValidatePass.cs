using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Passes;

/// <summary>
/// Проверка правил контекста 1С. Покрывает те правила, которые верны
/// для всех типов модулей; не полагается на знание конкретного типа модуля.
///
/// Запрещено:
///   Server → Client, ServerNoContext → Client   (на сервере нет клиента)
///   ServerNoContext → Server                     (нет контекста формы)
///   ClientOnServerNoContext → Server, → Client   (нет ни того, ни другого)
///   Ждать в ServerNoContext / ClientOnServerNoContext
///   ЭтотОбъект в ServerNoContext / ClientOnServerNoContext
///
/// Не проверяем (не ловим):
///   Client → Server — легально в модуле формы (RPC), нелегально в
///     клиентском общем модуле. Различие — отдельная тема (знание типа
///     модуля в --module-type, которое мы пока не разворачиваем).
///   Server → ClientOnServerNoContext — по факту легально (на сервере
///     вызывается без контекста).
/// </summary>
public sealed class ContextValidatePass : IAstPass
{
    public string Name => "Context Validate";

    public PassResult Run(ModuleAst module, PassContext context)
        => new ContextValidator(module, context.ModuleKind).Run();
}

internal sealed class ContextValidator
{
    private readonly ModuleAst _module;
    private readonly ModuleKind _kind;
    private readonly Dictionary<string, MethodContext> _funcContexts
        = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Diagnostic> _diagnostics = new();
    private MethodContext _currentContext = MethodContext.Server;

    public ContextValidator(ModuleAst module, ModuleKind kind)
    {
        _module = module;
        _kind = kind;
    }

    public PassResult Run()
    {
        var kind = _kind;

        // В общих модулях разрешён ровно один контекст.
        if (kind is ModuleKind.ServerCommon or ModuleKind.ClientCommon)
        {
            var allowed = kind.DefaultContext();
            foreach (var f in _module.Declarations)
            {
                if (!kind.IsContextAllowed(f.Context))
                {
                    Error(f.Span,
                        $"Контекст {ContextName(f.Context)} недопустим в " +
                        $"{ModuleKindName(kind)}: разрешён только {ContextName(allowed)}.");
                }
            }
        }

        foreach (var f in _module.Declarations) _funcContexts[f.Name] = f.Context;

        foreach (var f in _module.Declarations)
        {
            _currentContext = f.Context;
            CheckContextRestrictions(f);
            CheckBlock(f.Body);
        }

        _currentContext = _module.DefaultContext;
        CheckBlock(_module.TopLevelStatements);

        return new PassResult(_module, _diagnostics.ToArray());
    }

    // ───────────── context-specific restrictions ─────────────

    private void CheckContextRestrictions(FuncDeclAst f)
    {
        if (!IsNoContext(f.Context)) return;

        // Ждать в no-context — нельзя (нет асинхронного контекста выполнения).
        // Обходим тело отдельно, чтобы поймать все WaitExprAst и WaitStmtAst.
        CheckNoContextRestrictions(f.Body, f.Context);
    }

    private void CheckNoContextRestrictions(StmtAst stmt, MethodContext ctx)
    {
        switch (stmt)
        {
            case WaitStmtAst ws:
                Error(ws.Span,
                    $"'Ждать' не поддерживается в контексте {ContextName(ctx)}: " +
                    "в этом контексте нет асинхронного выполнения.");
                break;
            case BlockStmtAst b:
                foreach (var s in b.Statements) CheckNoContextRestrictions(s, ctx);
                break;
            case AssignmentStmtAst a:
                CheckNoContextExpr(a.Target, ctx);
                CheckNoContextExpr(a.Value, ctx);
                break;
            case CallStmtAst c:
                CheckNoContextExpr(c.Call, ctx);
                break;
            case ReturnStmtAst r:
                if (r.Value is not null) CheckNoContextExpr(r.Value, ctx);
                break;
            case IfStmtAst i:
                CheckNoContextExpr(i.Condition, ctx);
                CheckNoContextRestrictions(i.ThenBody, ctx);
                foreach (var (cond, body) in i.ElseIfs)
                {
                    CheckNoContextExpr(cond, ctx);
                    CheckNoContextRestrictions(body, ctx);
                }
                if (i.ElseBody is not null) CheckNoContextRestrictions(i.ElseBody, ctx);
                break;
            case WhileStmtAst w:
                CheckNoContextExpr(w.Condition, ctx);
                CheckNoContextRestrictions(w.Body, ctx);
                break;
            case ForStmtAst fs:
                CheckNoContextExpr(fs.From, ctx);
                CheckNoContextExpr(fs.To, ctx);
                CheckNoContextRestrictions(fs.Body, ctx);
                break;
            case ForEachStmtAst fe:
                CheckNoContextExpr(fe.In, ctx);
                CheckNoContextRestrictions(fe.Body, ctx);
                break;
            case TryStmtAst t:
                CheckNoContextRestrictions(t.TryBody, ctx);
                CheckNoContextRestrictions(t.ExceptBody, ctx);
                break;
            case RaiseStmtAst ra:
                if (ra.Value is not null) CheckNoContextExpr(ra.Value, ctx);
                break;
            case ExecuteStmtAst ex:
                CheckNoContextExpr(ex.Arg, ctx);
                break;
            case AddHandlerStmtAst ah:
                CheckNoContextExpr(ah.Event, ctx);
                CheckNoContextExpr(ah.Handler, ctx);
                break;
            case RemoveHandlerStmtAst rh:
                CheckNoContextExpr(rh.Event, ctx);
                CheckNoContextExpr(rh.Handler, ctx);
                break;
            case LabelStmtAst lbl:
                if (lbl.Inner is not null) CheckNoContextRestrictions(lbl.Inner, ctx);
                break;
        }
    }

    private void CheckNoContextExpr(ExprAst expr, MethodContext ctx)
    {
        switch (expr)
        {
            case WaitExprAst w:
                Error(w.Span,
                    $"'Ждать' не поддерживается в контексте {ContextName(ctx)}: " +
                    "в этом контексте нет асинхронного выполнения.");
                CheckNoContextExpr(w.Operand, ctx);
                break;
            case IdentifierExprAst id when id.Name.Equals("ЭтотОбъект", StringComparison.OrdinalIgnoreCase):
                Error(id.Span,
                    $"'ЭтотОбъект' недоступен в контексте {ContextName(ctx)}: " +
                    "контекст формы отсутствует.");
                break;
            case MemberAccessExprAst m:
                CheckNoContextExpr(m.Target, ctx);
                break;
            case IndexAccessExprAst ix:
                CheckNoContextExpr(ix.Target, ctx);
                CheckNoContextExpr(ix.Index, ctx);
                break;
            case CallExprAst c:
                CheckNoContextExpr(c.Target, ctx);
                foreach (var a in c.Arguments)
                    if (a is not null) CheckNoContextExpr(a, ctx);
                break;
            case BinaryExprAst b:
                CheckNoContextExpr(b.Left, ctx);
                CheckNoContextExpr(b.Right, ctx);
                break;
            case UnaryExprAst u:
                CheckNoContextExpr(u.Operand, ctx);
                break;
            case TernaryExprAst t:
                CheckNoContextExpr(t.Condition, ctx);
                CheckNoContextExpr(t.Then, ctx);
                CheckNoContextExpr(t.Else, ctx);
                break;
            case NewExprAst n:
                if (n.TypeExpr is not null) CheckNoContextExpr(n.TypeExpr, ctx);
                foreach (var a in n.Arguments)
                    if (a is not null) CheckNoContextExpr(a, ctx);
                break;
            case LambdaExprAst lam:
                CheckNoContextExpr(lam.Body, ctx);
                break;
            case ArrayLiteralExprAst arr:
                foreach (var el in arr.Elements) CheckNoContextExpr(el.Value, ctx);
                break;
            case StructLiteralExprAst s:
                foreach (var f in s.Fields)
                {
                    switch (f)
                    {
                        case NamedStructFieldAst nf: CheckNoContextExpr(nf.Value, ctx); break;
                        case SpreadStructFieldAst sf: CheckNoContextExpr(sf.Value, ctx); break;
                    }
                }
                break;
        }
    }

    // ───────────── call-context checks ─────────────

    private void CheckBlock(BlockStmtAst block)
    {
        foreach (var s in block.Statements) CheckStmt(s);
    }

    private void CheckStmt(StmtAst stmt)
    {
        switch (stmt)
        {
            case AssignmentStmtAst a:
                CheckExpr(a.Target);
                CheckExpr(a.Value);
                break;
            case CallStmtAst c:
                CheckExpr(c.Call);
                break;
            case ReturnStmtAst r:
                if (r.Value is not null) CheckExpr(r.Value);
                break;
            case IfStmtAst i:
                CheckExpr(i.Condition);
                CheckBlock(i.ThenBody);
                foreach (var (cond, body) in i.ElseIfs)
                {
                    CheckExpr(cond);
                    CheckBlock(body);
                }
                if (i.ElseBody is not null) CheckBlock(i.ElseBody);
                break;
            case WhileStmtAst w:
                CheckExpr(w.Condition);
                CheckBlock(w.Body);
                break;
            case ForStmtAst fs:
                CheckExpr(fs.From);
                CheckExpr(fs.To);
                CheckBlock(fs.Body);
                break;
            case ForEachStmtAst fe:
                CheckExpr(fe.In);
                CheckBlock(fe.Body);
                break;
            case TryStmtAst t:
                CheckBlock(t.TryBody);
                CheckBlock(t.ExceptBody);
                break;
            case RaiseStmtAst ra:
                if (ra.Value is not null) CheckExpr(ra.Value);
                break;
            case ExecuteStmtAst ex:
                CheckExpr(ex.Arg);
                break;
            case AddHandlerStmtAst ah:
                CheckExpr(ah.Event);
                CheckExpr(ah.Handler);
                break;
            case RemoveHandlerStmtAst rh:
                CheckExpr(rh.Event);
                CheckExpr(rh.Handler);
                break;
            case WaitStmtAst ws:
                CheckExpr(ws.Operand);
                break;
            case LabelStmtAst lbl:
                if (lbl.Inner is not null) CheckStmt(lbl.Inner);
                break;
            case BlockStmtAst b:
                CheckBlock(b);
                break;
        }
    }

    private void CheckExpr(ExprAst expr)
    {
        switch (expr)
        {
            case CallExprAst c:
                CheckCall(c);
                CheckExpr(c.Target);
                foreach (var a in c.Arguments)
                    if (a is not null) CheckExpr(a);
                break;
            case MemberAccessExprAst m:
                CheckExpr(m.Target);
                break;
            case IndexAccessExprAst ix:
                CheckExpr(ix.Target);
                CheckExpr(ix.Index);
                break;
            case BinaryExprAst b:
                CheckExpr(b.Left);
                CheckExpr(b.Right);
                break;
            case UnaryExprAst u:
                CheckExpr(u.Operand);
                break;
            case TernaryExprAst t:
                CheckExpr(t.Condition);
                CheckExpr(t.Then);
                CheckExpr(t.Else);
                break;
            case NewExprAst n:
                if (n.TypeExpr is not null) CheckExpr(n.TypeExpr);
                foreach (var a in n.Arguments)
                    if (a is not null) CheckExpr(a);
                break;
            case WaitExprAst w:
                CheckExpr(w.Operand);
                break;
            case LambdaExprAst lam:
                CheckExpr(lam.Body);
                break;
            case ArrayLiteralExprAst arr:
                foreach (var el in arr.Elements) CheckExpr(el.Value);
                break;
            case StructLiteralExprAst s:
                foreach (var f in s.Fields)
                {
                    switch (f)
                    {
                        case NamedStructFieldAst nf: CheckExpr(nf.Value); break;
                        case SpreadStructFieldAst sf: CheckExpr(sf.Value); break;
                    }
                }
                break;
        }
    }

    private void CheckCall(CallExprAst c)
    {
        if (c.Target is not IdentifierExprAst id) return;
        if (!_funcContexts.TryGetValue(id.Name, out var calleeCtx)) return;
        if (IsCallAllowed(_currentContext, calleeCtx)) return;

        Error(c.Span,
            $"Нельзя вызвать '{id.Name}' ({ContextName(calleeCtx)}) " +
            $"из контекста {ContextName(_currentContext)}.");
    }

    // ───────────── compatibility table ─────────────

    private static bool IsCallAllowed(MethodContext caller, MethodContext callee)
    {
        // Тривиальные пары: вызывающий == вызываемый или вызываемый — no-context
        if (caller == callee) return true;
        if (callee == MethodContext.ServerNoContext) return true;
        if (callee == MethodContext.ClientOnServerNoContext) return true;

        return (caller, callee) switch
        {
            // Server / ServerNoContext не могут дотянуться до клиента
            (MethodContext.Server, MethodContext.Client) => false,
            (MethodContext.ServerNoContext, MethodContext.Client) => false,

            // ServerNoContext не имеет контекста формы, Server — имеет
            (MethodContext.ServerNoContext, MethodContext.Server) => false,

            // ClientOnServerNoContext выполняется без контекста где угодно,
            // значит не может дотянуться ни до клиента, ни до формы
            (MethodContext.ClientOnServerNoContext, MethodContext.Server) => false,
            (MethodContext.ClientOnServerNoContext, MethodContext.Client) => false,

            // Client → Server разрешено (RPC в модуле формы)
            _ => true,
        };
    }

    private static bool IsNoContext(MethodContext ctx)
        => ctx is MethodContext.ServerNoContext or MethodContext.ClientOnServerNoContext;

    private static string ContextName(MethodContext ctx) => ctx switch
    {
        MethodContext.Client => "&НаКлиенте",
        MethodContext.Server => "&НаСервере",
        MethodContext.ServerNoContext => "&НаСервереБезКонтекста",
        MethodContext.ClientOnServerNoContext => "&НаКлиентеНаСервереБезКонтекста",
        _ => "Unknown",
    };

    private static string ModuleKindName(ModuleKind kind) => kind switch
    {
        ModuleKind.ServerCommon => "серверном общем модуле",
        ModuleKind.ClientCommon => "клиентском общем модуле",
        _ => "модуле",
    };

    private void Error(SourceSpan span, string message)
        => _diagnostics.Add(new Diagnostic(span, message, DiagnosticSeverity.Error));

}
