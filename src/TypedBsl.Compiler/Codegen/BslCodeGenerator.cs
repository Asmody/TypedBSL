using System.Text;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;

namespace TypedBsl.Compiler.Codegen;

public sealed record CodegenResult(string Code, IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool Success => Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);
}

public sealed class BslCodeGenerator
{
    private readonly List<Diagnostic> _diagnostics = new();
    private readonly List<string> _helpers = new();
    private HashSet<string> _globalNames = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _recordNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<MethodContext>> _recordUsageContexts = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _recordQualifiedNames = new(StringComparer.OrdinalIgnoreCase);
    private int _helperCounter;
    private int _rtHelperCounter;
    private MethodContext _currentContext = MethodContext.Server;
    private bool _emitDirectives = true;
    private string? _dispatcherModuleName;
    private readonly HashSet<string> _generatedHelpers = new();
    private CommentAttachments _comments = CommentAttachments.Empty;

    public CodegenResult Generate(
        ModuleAst module,
        bool emitDirectives = true,
        string? dispatcherModuleName = null,
        CommentAttachments? comments = null)
    {
        _diagnostics.Clear();
        _helpers.Clear();
        _generatedHelpers.Clear();
        _helperCounter = 0;
        _rtHelperCounter = 0;
        _emitDirectives = emitDirectives;
        _dispatcherModuleName = dispatcherModuleName;
        _comments = comments ?? CommentAttachments.Empty;
        _recordUsageContexts.Clear();

        _globalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in module.Variables) _globalNames.Add(v.Name);
        foreach (var f in module.Declarations) _globalNames.Add(f.Name);

        _recordNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _recordQualifiedNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in module.RecordsOrEmpty)
        {
            _recordNames.Add(r.Name);
            var qual = string.IsNullOrEmpty(module.ModuleName)
                ? r.Name
                : $"{module.ModuleName}.{r.Name}";
            _recordQualifiedNames[r.Name] = qual;
        }

        CollectRecordContexts(module);

        // ─── Объединённый эмит: preprocessors + functions + top-level,
        //     отсортированные по Span.Line. Это решает проблему, что
        //     `#Область` из начала файла (TopLevelStatements) эмитилась
        //     в конце (после всех функций).
        var body = new StringBuilder();

        var allItems = new List<(int Line, int Column, Action<StringBuilder> Emit)>();

        foreach (var f in module.Declarations)
        {
            foreach (var p in f.PreprocessorsOrEmpty)
            {
                var pre = p;
                allItems.Add((pre.Span.Line, pre.Span.Column,
                    sb => EmitStmtCore(sb, pre, 0)));
            }
            var fn = f;
            allItems.Add((fn.Span.Line, fn.Span.Column,
                sb => EmitFuncDecl(sb, fn)));
        }
        foreach (var s in module.TopLevelStatements.Statements)
        {
            var st = s;
            allItems.Add((st.Span.Line, st.Span.Column,
                sb => EmitStmt(sb, st, 0)));
        }

        allItems.Sort((a, b) =>
        {
            var cmp = a.Line.CompareTo(b.Line);
            return cmp != 0 ? cmp : a.Column.CompareTo(b.Column);
        });

        var savedContext = _currentContext;
        _currentContext = module.DefaultContext;
        foreach (var item in allItems)
            item.Emit(body);
        _currentContext = savedContext;

        foreach (var h in _helpers) { body.AppendLine(); body.Append(h); }

        foreach (var record in module.RecordsOrEmpty)
        {
            // Helper генерится для КАЖДОГО Record'а, даже неиспользуемого.
            // Иначе в playground пользователь набирает `Record Вася(...)` и не видит
            // результата, пока не создаст экземпляр. Непредсказуемо. Мёртвый код
            // не критичен, DCE — отдельный проход в будущем.
            //
            // Контекст для неиспользуемого Record'а — module.DefaultContext
            // (Server в форме, Server в ServerCommon, Client в Client-модуле).
            var contexts = _recordUsageContexts.TryGetValue(record.Name, out var c)
                ? c
                : new HashSet<MethodContext> { module.DefaultContext };
            var qualifiedName = _recordQualifiedNames[record.Name];
            foreach (var ctx in contexts.OrderBy(x => x))
            {
                body.AppendLine();
                EmitWithComments(body, record.Span, 0,
                    () => EmitRecordHelperCore(body, record, ctx, qualifiedName));
            }
        }

        var sb = new StringBuilder();

        if (_comments.Header.Count > 0)
        {
            foreach (var h in _comments.Header) sb.AppendLine(h);
            sb.AppendLine();
        }

        foreach (var v in module.Variables)
            if (!v.IsExport)
            {
                var anchor = new SourceSpan(v.Span.Line, 0, v.Span.EndLine, v.Span.EndColumn);
                foreach (var cm in _comments.At(anchor))
                    if (cm.Placement == CommentPlacement.LeadingDeclaration)
                        sb.AppendLine(cm.Text);
            }

        var nonExport = module.Variables.Where(v => !v.IsExport).Select(v => v.Name).ToList();
        if (nonExport.Count > 0) sb.AppendLine($"Перем {string.Join(", ", nonExport)};");

        foreach (var v in module.Variables)
            if (v.IsExport)
            {
                var anchor = new SourceSpan(v.Span.Line, 0, v.Span.EndLine, v.Span.EndColumn);
                foreach (var cm in _comments.At(anchor))
                    if (cm.Placement == CommentPlacement.LeadingDeclaration)
                        sb.AppendLine(cm.Text);
            }

        var export = module.Variables.Where(v => v.IsExport).Select(v => v.Name).ToList();
        if (export.Count > 0) sb.AppendLine($"Перем {string.Join(", ", export)} Экспорт;");

        sb.Append(body);
        return new CodegenResult(sb.ToString(), _diagnostics.ToArray());
    }

    // ───────────── declarations ─────────────

    private void EmitFuncDecl(StringBuilder sb, FuncDeclAst f)
    {
        EmitWithComments(sb, f.Span, 0, () => EmitFuncDeclCore(sb, f));
    }

    private void EmitFuncDeclCore(StringBuilder sb, FuncDeclAst f)
    {
        // Preprocessors НЕ эмитятся здесь — они уже в общем списке Generate
        // (отсортированы по Span.Line вместе с functions и top-level statements).

        var ctxDirective = f.Context.Directive();
        if (_emitDirectives && ctxDirective is not null) sb.AppendLine(ctxDirective);

        foreach (var d in f.CompilerDirectives)
            if (MethodContextExtensions.Parse(d) == MethodContext.Unknown)
                sb.AppendLine(d);

        var kw = f.IsFunction ? "Функция" : "Процедура";
        var endKw = f.IsFunction ? "КонецФункции" : "КонецПроцедуры";
        var asyncPrefix = f.IsAsync ? "Асинх " : "";
        var exportSuffix = f.IsExport ? " Экспорт" : "";
        var paramsList = string.Join(", ", f.Params.Select(p =>
            p.DefaultValue is null
                ? p.Name
                : $"{p.Name} = {EmitExpr(p.DefaultValue)}"));

        sb.AppendLine($"{asyncPrefix}{kw} {f.Name}({paramsList}){exportSuffix}");

        if (f.LocalVars.Count > 0)
            sb.AppendLine($"    Перем {string.Join(", ", f.LocalVars.Select(v => v.Name))};");

        var savedContext = _currentContext;
        _currentContext = f.Context;
        EmitBlock(sb, f.Body, 1);
        _currentContext = savedContext;

        sb.AppendLine(endKw);
    }

    // ───────────── statements ─────────────

    private void EmitBlock(StringBuilder sb, BlockStmtAst block, int indent)
    {
        foreach (var s in block.Statements) EmitStmt(sb, s, indent);
    }

    private void EmitStmt(StringBuilder sb, StmtAst stmt, int indent)
    {
        EmitWithComments(sb, stmt.Span, indent, () => EmitStmtCore(sb, stmt, indent));
    }

    private void EmitStmtCore(StringBuilder sb, StmtAst stmt, int indent)
    {
        var ind = new string(' ', indent * 4);
        switch (stmt)
        {
            case AssignmentStmtAst a:
                sb.AppendLine($"{ind}{EmitExpr(a.Target)} = {EmitExpr(a.Value)};");
                break;

            case CallStmtAst c:
                sb.AppendLine($"{ind}{EmitExpr(c.Call)};");
                break;

            case ReturnStmtAst r:
                sb.AppendLine(r.Value is null ? $"{ind}Возврат;" : $"{ind}Возврат {EmitExpr(r.Value)};");
                break;

            case IfStmtAst i:
                sb.AppendLine($"{ind}Если {EmitExpr(i.Condition)} Тогда");
                EmitBlock(sb, i.ThenBody, indent + 1);
                foreach (var (cond, body) in i.ElseIfs)
                {
                    sb.AppendLine($"{ind}ИначеЕсли {EmitExpr(cond)} Тогда");
                    EmitBlock(sb, body, indent + 1);
                }
                if (i.ElseBody is not null)
                {
                    sb.AppendLine($"{ind}Иначе");
                    EmitBlock(sb, i.ElseBody, indent + 1);
                }
                sb.AppendLine($"{ind}КонецЕсли;");
                break;

            case WhileStmtAst w:
                sb.AppendLine($"{ind}Пока {EmitExpr(w.Condition)} Цикл");
                EmitBlock(sb, w.Body, indent + 1);
                sb.AppendLine($"{ind}КонецЦикла;");
                break;

            case ForStmtAst f:
                sb.AppendLine($"{ind}Для {f.Variable} = {EmitExpr(f.From)} По {EmitExpr(f.To)} Цикл");
                EmitBlock(sb, f.Body, indent + 1);
                sb.AppendLine($"{ind}КонецЦикла;");
                break;

            case ForEachStmtAst fe:
                sb.AppendLine($"{ind}Для Каждого {fe.Variable} Из {EmitExpr(fe.In)} Цикл");
                EmitBlock(sb, fe.Body, indent + 1);
                sb.AppendLine($"{ind}КонецЦикла;");
                break;

            case TryStmtAst t:
                sb.AppendLine($"{ind}Попытка");
                EmitBlock(sb, t.TryBody, indent + 1);
                sb.AppendLine($"{ind}Исключение");
                EmitBlock(sb, t.ExceptBody, indent + 1);
                sb.AppendLine($"{ind}КонецПопытки;");
                break;

            case ContinueStmtAst:
                sb.AppendLine($"{ind}Продолжить;");
                break;

            case BreakStmtAst:
                sb.AppendLine($"{ind}Прервать;");
                break;

            case RaiseStmtAst ra:
                sb.AppendLine(ra.Value is null
                    ? $"{ind}ВызватьИсключение;"
                    : $"{ind}ВызватьИсключение {EmitExpr(ra.Value)};");
                break;

            case ExecuteStmtAst ex:
                sb.AppendLine($"{ind}Выполнить({EmitExpr(ex.Arg)});");
                break;

            case GotoStmtAst g:
                sb.AppendLine($"{ind}Перейти ~{g.Label};");
                break;

            case LabelStmtAst lbl:
                sb.AppendLine($"{ind}~{lbl.Name}:");
                if (lbl.Inner is not null) EmitStmt(sb, lbl.Inner, indent);
                break;

            case AddHandlerStmtAst ah:
                sb.AppendLine($"{ind}ДобавитьОбработчик {EmitExpr(ah.Event)}, {EmitExpr(ah.Handler)};");
                break;

            case RemoveHandlerStmtAst rh:
                sb.AppendLine($"{ind}УдалитьОбработчик {EmitExpr(rh.Event)}, {EmitExpr(rh.Handler)};");
                break;

            case WaitStmtAst ws:
                sb.AppendLine($"{ind}Ждать {EmitExpr(ws.Operand)};");
                break;

            case BlockStmtAst bl:
                EmitBlock(sb, bl, indent);
                break;

            case RegionStmtAst r:
                sb.AppendLine($"{ind}#Область {r.Name}");
                break;

            case EndRegionStmtAst:
                sb.AppendLine($"{ind}#КонецОбласти");
                break;

            case VarDeclStmtAst:
                break;
        }
    }

    // ───────────── expressions ─────────────

    private string EmitExpr(ExprAst expr, Dictionary<string, string>? renames = null)
        => expr switch
        {
            LiteralExprAst lit => EmitLiteral(lit),
            IdentifierExprAst id => renames?.GetValueOrDefault(id.Name) ?? id.Name,
            MemberAccessExprAst m => $"{EmitExpr(m.Target, renames)}.{m.Member}",
            IndexAccessExprAst ix => $"{EmitExpr(ix.Target, renames)}[{EmitExpr(ix.Index, renames)}]",
            CallExprAst c => EmitCall(c, renames),
            BinaryExprAst b => EmitBinary(b, renames),
            UnaryExprAst u => EmitUnary(u, renames),
            TernaryExprAst t => EmitTernary(t, renames),
            NewExprAst n => EmitNew(n, renames),
            WaitExprAst w => $"Ждать {EmitExpr(w.Operand, renames)}",
            LambdaExprAst lam => EmitStrayLambda(lam),
            _ => "Неопределено",
        };

    private string EmitStrayLambda(LambdaExprAst lam)
    {
        Error(lam.Span,
            "[internal] Лямбда дошла до кодогенератора. " +
            "Проход Defunctionalizer должен был устранить все лямбды вне интринсиков.");
        return "/*stray-lambda*/";
    }

    private string EmitCall(CallExprAst c, Dictionary<string, string>? renames)
    {
        if (c.Target is IdentifierExprAst id && IntrinsicRegistry.TryGet(id.Name, out var kind))
            return EmitIntrinsicCall(kind, c, renames);

        var target = EmitExpr(c.Target, renames);
        var args = string.Join(", ", c.Arguments.Select(a => a is null ? "" : EmitExpr(a, renames)));
        return $"{target}({args})";
    }

    private string EmitIntrinsicCall(IntrinsicKind kind, CallExprAst c, Dictionary<string, string>? outerRenames)
    {
        // Runtime-identity — отдельные ветки
        if (kind == IntrinsicKind.EtoTipZnch)
            return EmitEtoTipZnch(c, outerRenames);
        if (kind == IntrinsicKind.ImyaTipa)
            return EmitImyaTipa(c, outerRenames);

        var lambda = c.Arguments.OfType<LambdaExprAst>().FirstOrDefault();

        // Inline-helper умеет работать только с expression-лямбдой.
        // block-лямбда (или её отсутствие — переменная) идёт в runtime-путь.
        if (lambda is null || lambda.IsBlockBody)
            return EmitRuntimeIntrinsicCall(kind, c, outerRenames);

        // Inline-путь — expression-лямбда:
        var helperName = $"__typedbsl_{kind.ToString().ToLowerInvariant()}_{_helperCounter++}";
        var arrArg = EmitExpr(c.Arguments[0]!, outerRenames);

        string? initialArg = null;
        if (kind == IntrinsicKind.Reduce)
        {
            if (c.Arguments.Count < 3 || c.Arguments[2] is null)
            {
                Error(c.Span, "Свернуть требует третий аргумент — начальное значение");
                return "/*reduce-noinit*/";
            }
            initialArg = EmitExpr(c.Arguments[2]!, outerRenames);
        }

        var bodyRenames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var lambdaParamNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (kind == IntrinsicKind.Reduce)
        {
            if (lambda.Params.Count < 2)
            {
                Error(lambda.Span, "Свернуть требует лямбду с двумя параметрами: (acc, x)");
                return "/*reduce-params*/";
            }
            bodyRenames[lambda.Params[0].Name] = "__acc";
            bodyRenames[lambda.Params[1].Name] = "__el";
            lambdaParamNames.Add(lambda.Params[0].Name);
            lambdaParamNames.Add(lambda.Params[1].Name);
        }
        else
        {
            if (lambda.Params.Count < 1)
            {
                Error(lambda.Span, "Лямбда интринсика требует как минимум один параметр");
                return "/*lambda-params*/";
            }
            bodyRenames[lambda.Params[0].Name] = "__el";
            lambdaParamNames.Add(lambda.Params[0].Name);
        }

        var freeVars = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in CollectFreeVariables(lambda.Body, lambdaParamNames))
        {
            if (IntrinsicRegistry.TryGet(name, out _)) continue;
            if (_globalNames.Contains(name)) continue;
            if (seen.Add(name)) freeVars.Add(name);
        }

        var helperCaptureParams = new List<string>(freeVars.Count);
        var captureArgs = new List<string>(freeVars.Count);
        for (int i = 0; i < freeVars.Count; i++)
        {
            var capName = $"__cap_{i}";
            bodyRenames[freeVars[i]] = capName;
            helperCaptureParams.Add(capName);
            captureArgs.Add(outerRenames?.GetValueOrDefault(freeVars[i]) ?? freeVars[i]);
        }

        var bodyStr = EmitExpr(lambda.Body, bodyRenames);
        EmitHelper(kind, helperName, bodyStr, helperCaptureParams);

        var args = kind == IntrinsicKind.Reduce
            ? new[] { arrArg, initialArg! }.Concat(captureArgs)
            : new[] { arrArg }.Concat(captureArgs);
        return $"{helperName}({string.Join(", ", args)})";
    }

    private void EmitHelper(IntrinsicKind kind, string name, string body, IReadOnlyList<string> captureParams)
    {
        var extra = captureParams.Count > 0 ? ", " + string.Join(", ", captureParams) : "";
        var h = new StringBuilder();

        // Директива контекста — тот же, что у функции-хозяина.
        var directive = _emitDirectives ? _currentContext.Directive() : null;
        if (directive is not null) h.AppendLine(directive);

        switch (kind)
        {
            case IntrinsicKind.Map:
                h.AppendLine($"Функция {name}(__arr{extra})");
                h.AppendLine("    __res = Новый Массив;");
                h.AppendLine("    Для Каждого __el Из __arr Цикл");
                h.AppendLine($"        __res.Добавить({body});");
                h.AppendLine("    КонецЦикла;");
                h.AppendLine("    Возврат __res;");
                h.AppendLine("КонецФункции");
                break;

            case IntrinsicKind.Filter:
                h.AppendLine($"Функция {name}(__arr{extra})");
                h.AppendLine("    __res = Новый Массив;");
                h.AppendLine("    Для Каждого __el Из __arr Цикл");
                h.AppendLine($"        Если {body} Тогда");
                h.AppendLine("            __res.Добавить(__el);");
                h.AppendLine("        КонецЕсли;");
                h.AppendLine("    КонецЦикла;");
                h.AppendLine("    Возврат __res;");
                h.AppendLine("КонецФункции");
                break;

            case IntrinsicKind.Reduce:
                h.AppendLine($"Функция {name}(__arr, __acc{extra})");
                h.AppendLine("    Для Каждого __el Из __arr Цикл");
                h.AppendLine($"        __acc = {body};");
                h.AppendLine("    КонецЦикла;");
                h.AppendLine("    Возврат __acc;");
                h.AppendLine("КонецФункции");
                break;

            case IntrinsicKind.ForEach:
                h.AppendLine($"Процедура {name}(__arr{extra})");
                h.AppendLine("    Для Каждого __el Из __arr Цикл");
                h.AppendLine($"        {body};");
                h.AppendLine("    КонецЦикла;");
                h.AppendLine("КонецПроцедуры");
                break;
        }
        _helpers.Add(h.ToString());
    }

    private string EmitRuntimeIntrinsicCall(
        IntrinsicKind kind, CallExprAst c, Dictionary<string, string>? outerRenames)
    {
        if (c.Arguments.Count < 2
            || c.Arguments[0] is not { } arrExpr
            || c.Arguments[1] is not { } fnExpr)
        {
            Error(c.Span, "Интринсик требует как минимум два аргумента");
            return "/*runtime-badargs*/";
        }

        var arrArg = EmitExpr(arrExpr, outerRenames);
        var fnArg = EmitExpr(fnExpr, outerRenames);

        string? initialArg = null;
        if (kind == IntrinsicKind.Reduce)
        {
            if (c.Arguments.Count < 3 || c.Arguments[2] is not { } initExpr)
            {
                Error(c.Span, "Свернуть требует третий аргумент — начальное значение");
                return "/*reduce-noinit*/";
            }
            initialArg = EmitExpr(initExpr, outerRenames);
        }

        var rtHelperName = $"__typedbsl_{kind.ToString().ToLowerInvariant()}_rt_{_rtHelperCounter++}";
        EmitRuntimeHelper(kind, rtHelperName);

        return kind == IntrinsicKind.Reduce
            ? $"{rtHelperName}({arrArg}, {fnArg}, {initialArg})"
            : $"{rtHelperName}({arrArg}, {fnArg})";
    }

    private void EmitRuntimeHelper(IntrinsicKind kind, string name)
    {
        var h = new StringBuilder();
        var directive = _emitDirectives ? _currentContext.Directive() : null;
        if (directive is not null) h.AppendLine(directive);

        var dispatcherName = _dispatcherModuleName is not null
            ? $"{_dispatcherModuleName}.__typedbsl_invoke"
            : _currentContext.DispatcherName();

        switch (kind)
        {
            case IntrinsicKind.Map:
                h.AppendLine($"Функция {name}(__arr, __f)");
                h.AppendLine("    __res = Новый Массив;");
                h.AppendLine("    Для Каждого __el Из __arr Цикл");
                h.AppendLine($"        __res.Добавить({dispatcherName}(__f, __el));");
                h.AppendLine("    КонецЦикла;");
                h.AppendLine("    Возврат __res;");
                h.AppendLine("КонецФункции");
                break;

            case IntrinsicKind.Filter:
                h.AppendLine($"Функция {name}(__arr, __f)");
                h.AppendLine("    __res = Новый Массив;");
                h.AppendLine("    Для Каждого __el Из __arr Цикл");
                h.AppendLine($"        Если {dispatcherName}(__f, __el) Тогда");
                h.AppendLine("            __res.Добавить(__el);");
                h.AppendLine("        КонецЕсли;");
                h.AppendLine("    КонецЦикла;");
                h.AppendLine("    Возврат __res;");
                h.AppendLine("КонецФункции");
                break;

            case IntrinsicKind.Reduce:
                h.AppendLine($"Функция {name}(__arr, __f, __acc)");
                h.AppendLine("    Для Каждого __el Из __arr Цикл");
                h.AppendLine($"        __acc = {dispatcherName}(__f, __acc, __el);");
                h.AppendLine("    КонецЦикла;");
                h.AppendLine("    Возврат __acc;");
                h.AppendLine("КонецФункции");
                break;

            case IntrinsicKind.ForEach:
                h.AppendLine($"Процедура {name}(__arr, __f)");
                h.AppendLine("    Для Каждого __el Из __arr Цикл");
                h.AppendLine($"        {dispatcherName}(__f, __el);");
                h.AppendLine("    КонецЦикла;");
                h.AppendLine("КонецПроцедуры");
                break;
        }
        _helpers.Add(h.ToString());
    }

    private static IEnumerable<string> CollectFreeVariables(ExprAst expr, HashSet<string> bound)
    {
        switch (expr)
        {
            case IdentifierExprAst id:
                if (!bound.Contains(id.Name)) yield return id.Name;
                break;

            case LambdaExprAst inner:
                {
                    var innerBound = new HashSet<string>(bound, StringComparer.OrdinalIgnoreCase);
                    foreach (var p in inner.Params) innerBound.Add(p.Name);
                    foreach (var n in CollectFreeVariables(inner.Body, innerBound)) yield return n;
                    break;
                }

            case MemberAccessExprAst m:
                // Cross-module helper: Модуль.__typedbsl_xxx — Модуль не переменная.
                if (m.Target is IdentifierExprAst
                    && m.Member.StartsWith("__typedbsl_", StringComparison.Ordinal))
                    break;
                foreach (var n in CollectFreeVariables(m.Target, bound)) yield return n;
                break;

            case IndexAccessExprAst ix:
                foreach (var n in CollectFreeVariables(ix.Target, bound)) yield return n;
                foreach (var n in CollectFreeVariables(ix.Index, bound)) yield return n;
                break;

            case CallExprAst c:
                // Target в CallExprAst — имя функции (платформенной или
                // user-defined), не переменная. Не обходим — иначе
                // `Сообщить(x)` попадёт в captures.
                //
                // Ограничение: `Ф(x)` где `Ф` — свободная функциональная
                // переменная не захватывается. Для inline-лямбд интринсиков
                // это не критично: `Ф` не бывает в inline-позиции без capture,
                // а escape-лямбды идут другим путём.
                if (c.Target is not IdentifierExprAst)
                    foreach (var n in CollectFreeVariables(c.Target, bound)) yield return n;
                foreach (var a in c.Arguments)
                    if (a is not null)
                        foreach (var n in CollectFreeVariables(a, bound)) yield return n;
                break;

            case BinaryExprAst b:
                foreach (var n in CollectFreeVariables(b.Left, bound)) yield return n;
                foreach (var n in CollectFreeVariables(b.Right, bound)) yield return n;
                break;

            case UnaryExprAst u:
                foreach (var n in CollectFreeVariables(u.Operand, bound)) yield return n;
                break;

            case TernaryExprAst t:
                foreach (var n in CollectFreeVariables(t.Condition, bound)) yield return n;
                foreach (var n in CollectFreeVariables(t.Then, bound)) yield return n;
                foreach (var n in CollectFreeVariables(t.Else, bound)) yield return n;
                break;

            case NewExprAst nn:
                if (nn.TypeExpr is not null)
                    foreach (var n in CollectFreeVariables(nn.TypeExpr, bound)) yield return n;
                foreach (var a in nn.Arguments)
                    if (a is not null)
                        foreach (var n in CollectFreeVariables(a, bound)) yield return n;
                break;

            case WaitExprAst w:
                foreach (var n in CollectFreeVariables(w.Operand, bound)) yield return n;
                break;
        }
    }

    private void CollectRecordContexts(ModuleAst module)
    {
        foreach (var f in module.Declarations)
        {
            _currentContext = f.Context;
            CollectRecordUsageInStmt(f.Body);
        }
        _currentContext = module.DefaultContext;
        CollectRecordUsageInStmt(module.TopLevelStatements);
    }

    private void CollectRecordUsageInStmt(StmtAst stmt)
    {
        switch (stmt)
        {
            case BlockStmtAst b:
                foreach (var s in b.Statements) CollectRecordUsageInStmt(s);
                break;
            case AssignmentStmtAst a:
                CollectRecordUsageInExpr(a.Target);
                CollectRecordUsageInExpr(a.Value);
                break;
            case CallStmtAst c:
                CollectRecordUsageInExpr(c.Call);
                break;
            case ReturnStmtAst r:
                if (r.Value is not null) CollectRecordUsageInExpr(r.Value);
                break;
            case IfStmtAst i:
                CollectRecordUsageInExpr(i.Condition);
                CollectRecordUsageInStmt(i.ThenBody);
                foreach (var (cond, body) in i.ElseIfs)
                {
                    CollectRecordUsageInExpr(cond);
                    CollectRecordUsageInStmt(body);
                }
                if (i.ElseBody is not null) CollectRecordUsageInStmt(i.ElseBody);
                break;
            case WhileStmtAst w:
                CollectRecordUsageInExpr(w.Condition);
                CollectRecordUsageInStmt(w.Body);
                break;
            case ForStmtAst f:
                CollectRecordUsageInExpr(f.From);
                CollectRecordUsageInExpr(f.To);
                CollectRecordUsageInStmt(f.Body);
                break;
            case ForEachStmtAst fe:
                CollectRecordUsageInExpr(fe.In);
                CollectRecordUsageInStmt(fe.Body);
                break;
            case TryStmtAst t:
                CollectRecordUsageInStmt(t.TryBody);
                CollectRecordUsageInStmt(t.ExceptBody);
                break;
            case RaiseStmtAst ra:
                if (ra.Value is not null) CollectRecordUsageInExpr(ra.Value);
                break;
            case ExecuteStmtAst ex:
                CollectRecordUsageInExpr(ex.Arg);
                break;
            case AddHandlerStmtAst ah:
                CollectRecordUsageInExpr(ah.Event);
                CollectRecordUsageInExpr(ah.Handler);
                break;
            case RemoveHandlerStmtAst rh:
                CollectRecordUsageInExpr(rh.Event);
                CollectRecordUsageInExpr(rh.Handler);
                break;
            case WaitStmtAst ws:
                CollectRecordUsageInExpr(ws.Operand);
                break;
            case LabelStmtAst lbl:
                if (lbl.Inner is not null) CollectRecordUsageInStmt(lbl.Inner);
                break;
        }
    }

    private void CollectRecordUsageInExpr(ExprAst expr)
    {
        switch (expr)
        {
            case LiteralExprAst:
            case IdentifierExprAst:
                return;
            case NewExprAst n when n.TypeName is not null
                                  && _recordNames.Contains(n.TypeName.ToString()):
                {
                    var name = n.TypeName.ToString();
                    if (!_recordUsageContexts.TryGetValue(name, out var set))
                        _recordUsageContexts[name] = set = new HashSet<MethodContext>();
                    set.Add(_currentContext);
                    foreach (var a in n.Arguments)
                        if (a is not null) CollectRecordUsageInExpr(a);
                    break;
                }
            case NewExprAst n:
                if (n.TypeExpr is not null) CollectRecordUsageInExpr(n.TypeExpr);
                foreach (var a in n.Arguments)
                    if (a is not null) CollectRecordUsageInExpr(a);
                break;
            case MemberAccessExprAst m:
                CollectRecordUsageInExpr(m.Target);
                break;
            case IndexAccessExprAst ix:
                CollectRecordUsageInExpr(ix.Target);
                CollectRecordUsageInExpr(ix.Index);
                break;
            case CallExprAst c:
                CollectRecordUsageInExpr(c.Target);
                foreach (var a in c.Arguments)
                    if (a is not null) CollectRecordUsageInExpr(a);
                break;
            case BinaryExprAst b:
                CollectRecordUsageInExpr(b.Left);
                CollectRecordUsageInExpr(b.Right);
                break;
            case UnaryExprAst u:
                CollectRecordUsageInExpr(u.Operand);
                break;
            case TernaryExprAst t:
                CollectRecordUsageInExpr(t.Condition);
                CollectRecordUsageInExpr(t.Then);
                CollectRecordUsageInExpr(t.Else);
                break;
            case WaitExprAst w:
                CollectRecordUsageInExpr(w.Operand);
                break;
            case LambdaExprAst lam:
                CollectRecordUsageInExpr(lam.Body);
                if (lam.BlockBody is not null)
                    CollectRecordUsageInStmt(lam.BlockBody);
                break;
            case ArrayLiteralExprAst arr:
                foreach (var el in arr.Elements) CollectRecordUsageInExpr(el.Value);
                break;
            case StructLiteralExprAst s:
                foreach (var f in s.Fields)
                    switch (f)
                    {
                        case NamedStructFieldAst nf: CollectRecordUsageInExpr(nf.Value); break;
                        case SpreadStructFieldAst sf: CollectRecordUsageInExpr(sf.Value); break;
                    }
                break;
        }
    }

    private string EmitLiteral(LiteralExprAst lit) => lit.Kind switch
    {
        LiteralKind.Number => lit.Value?.ToString() ?? "0",
        LiteralKind.String => lit.Value?.ToString() ?? "\"\"",
        LiteralKind.Boolean => lit.Value is true ? "Истина" : "Ложь",
        LiteralKind.Undefined => "Неопределено",
        LiteralKind.Null => "NULL",
        LiteralKind.Date => lit.Value?.ToString() ?? "''",
        _ => "Неопределено",
    };

    private string EmitBinary(BinaryExprAst b, Dictionary<string, string>? r)
    {
        var op = BinaryOpToText(b.Op);
        var left = EmitBinaryOperand(b.Left, b.Op, isRight: false, r);
        var right = EmitBinaryOperand(b.Right, b.Op, isRight: true, r);
        return $"{left} {op} {right}";
    }

    /// <summary>
    /// Эмитит операнд бинарного выражения, добавляя скобки там, где нужно
    /// сохранить AST-приоритет в BSL-тексте:
    ///   - childPrec &lt; parentPrec — ребёнок ниже по приоритету, скобки нужны;
    ///   - childPrec == parentPrec и isRight — для лево-ассоциативных операторов
    ///     правая часть того же приоритета требует скобок;
    ///   - childPrec &gt; parentPrec — без скобок.
    ///
    /// Без этого шага AST <c>(A + B) * C</c> эмитился бы как <c>A + B * C</c>,
    /// и runtime (или BSL-парсер) вычислил бы неправильно.
    /// </summary>
    private string EmitBinaryOperand(
        ExprAst operand, BinaryOp parentOp, bool isRight,
        Dictionary<string, string>? r)
    {
        var text = EmitExpr(operand, r);
        if (operand is not BinaryExprAst child) return text;

        var parentPrec = BinaryOpPrecedence.Get(parentOp);
        var childPrec = BinaryOpPrecedence.Get(child.Op);

        var needParens = childPrec < parentPrec
            || (childPrec == parentPrec && isRight);

        return needParens ? $"({text})" : text;
    }

    private static string BinaryOpToText(BinaryOp op) => op switch
    {
        BinaryOp.Add => "+",
        BinaryOp.Sub => "-",
        BinaryOp.Mul => "*",
        BinaryOp.Div => "/",
        BinaryOp.Mod => "%",
        BinaryOp.And => "И",
        BinaryOp.Or => "ИЛИ",
        BinaryOp.Eq => "=",
        BinaryOp.Neq => "<>",
        BinaryOp.Lt => "<",
        BinaryOp.Gt => ">",
        BinaryOp.Lte => "<=",
        BinaryOp.Gte => ">=",
        _ => "+",
    };

    private string EmitUnary(UnaryExprAst u, Dictionary<string, string>? r) => u.Op switch
    {
        UnaryOp.Not => $"НЕ {EmitExpr(u.Operand, r)}",
        UnaryOp.Minus => $"-{EmitExpr(u.Operand, r)}",
        UnaryOp.Plus => $"+{EmitExpr(u.Operand, r)}",
        _ => EmitExpr(u.Operand, r),
    };

    private string EmitTernary(TernaryExprAst t, Dictionary<string, string>? r)
        => $"?( {EmitExpr(t.Condition, r)}, {EmitExpr(t.Then, r)}, {EmitExpr(t.Else, r)} )";

    private string EmitNew(NewExprAst n, Dictionary<string, string>? r)
    {
        if (n.TypeName is not null)
        {
            var typeName = n.TypeName.ToString();

            // Local record
            if (_recordNames.Contains(typeName))
            {
                var argList = string.Join(", ", n.Arguments.Select(a => a is null ? "" : EmitExpr(a, r)));
                return $"__typedbsl_record_{typeName}{_currentContext.Suffix()}({argList})";
            }

            // Cross-module record: "A.Point" → A.__typedbsl_record_Point(...)
            var dot = typeName.LastIndexOf('.');
            if (dot > 0)
            {
                var moduleName = typeName[..dot];
                var shortName = typeName[(dot + 1)..];
                var argList = string.Join(", ", n.Arguments.Select(a => a is null ? "" : EmitExpr(a, r)));
                return $"{moduleName}.__typedbsl_record_{shortName}({argList})";
            }

            var argList2 = string.Join(", ", n.Arguments.Select(a => a is null ? "" : EmitExpr(a, r)));
            return n.Arguments.Count == 0
                ? $"Новый {n.TypeName}"
                : $"Новый {n.TypeName}({argList2})";
        }
        var typeArg = n.TypeExpr is not null ? EmitExpr(n.TypeExpr, r) : "";
        var allArgs = new[] { typeArg }
            .Concat(n.Arguments.Select(a => a is null ? "" : EmitExpr(a, r)));
        return $"Новый({string.Join(", ", allArgs)})";
    }

    private void EmitRecordHelperCore(
        StringBuilder sb, RecordDeclAst record, MethodContext ctx, string qualifiedName)
    {
        // Тот же контракт, что в EmitFuncDeclCore: директива эмитится
        // только если _emitDirectives (например, moduleKind=Server/Client).
        // Для ServerCommon/ClientCommon — директив не эмитим, иначе
        // выходной BSL невалиден в общем модуле.
        var directive = _emitDirectives ? ctx.Directive() : null;
        if (directive is not null) sb.AppendLine(directive);

        var helperName = $"__typedbsl_record_{record.Name}{ctx.Suffix()}";
        var exportSuffix = record.IsExport ? " Экспорт" : "";
        var fields = record.Fields.Select(f => f.Name).ToList();

        var allKeys = new List<string> { "__typedbsl_type" };
        allKeys.AddRange(fields);
        var keyList = "\"" + string.Join(", ", allKeys) + "\"";

        var paramList = string.Join(", ", fields);
        var allArgs = new List<string> { "\"" + qualifiedName + "\"" };
        allArgs.AddRange(fields);
        var argList = string.Join(", ", allArgs);

        sb.AppendLine($"Функция {helperName}({paramList}){exportSuffix}");
        sb.AppendLine($"    Возврат Новый Структура({keyList}, {argList});");
        sb.AppendLine("КонецФункции");
    }

    private string EmitEtoTipZnch(CallExprAst c, Dictionary<string, string>? outerRenames)
    {
        if (c.Arguments.Count < 2
            || c.Arguments[0] is not { } objExpr
            || c.Arguments[1] is not { } nameExpr)
        {
            Error(c.Span, "ЭтоТипЗнч требует два аргумента: (объект, имя типа)");
            return "Ложь";
        }

        var objArg = EmitExpr(objExpr, outerRenames);
        var nameArg = nameExpr is IdentifierExprAst id && _recordNames.Contains(id.Name)
            ? "\"" + _recordQualifiedNames[id.Name] + "\""
            : EmitExpr(nameExpr, outerRenames);

        var helperName = GetOrCreateEtoTipZnchHelper(c.Span);
        return $"{helperName}({objArg}, {nameArg})";
    }

    private string EmitImyaTipa(CallExprAst c, Dictionary<string, string>? outerRenames)
    {
        if (c.Arguments.Count < 1 || c.Arguments[0] is not { } objExpr)
        {
            Error(c.Span, "ИмяТипа требует один аргумент");
            return "\"\"";
        }

        var objArg = EmitExpr(objExpr, outerRenames);
        var helperName = GetOrCreateImyaTipaHelper(c.Span);
        return $"{helperName}({objArg})";
    }

    private string GetOrCreateEtoTipZnchHelper(SourceSpan span)
    {
        var key = $"__typedbsl_eto_tip_znch{_currentContext.Suffix()}";
        if (_generatedHelpers.Contains(key)) return key;
        _generatedHelpers.Add(key);

        var h = new StringBuilder();
        var directive = _emitDirectives ? _currentContext.Directive() : null;
        if (directive is not null) h.AppendLine(directive);

        h.AppendLine($"Функция {key}(__obj, __tipName)");
        h.AppendLine("    Если ТипЗнч(__obj) <> Тип(\"Структура\") Тогда");
        h.AppendLine("        Возврат Ложь;");
        h.AppendLine("    КонецЕсли;");
        h.AppendLine("    Если НЕ __obj.Свойство(\"__typedbsl_type\") Тогда");
        h.AppendLine("        Возврат Ложь;");
        h.AppendLine("    КонецЕсли;");
        h.AppendLine("    Возврат __obj.__typedbsl_type = __tipName;");
        h.AppendLine("КонецФункции");
        _helpers.Add(h.ToString());
        return key;
    }

    private string GetOrCreateImyaTipaHelper(SourceSpan span)
    {
        var key = $"__typedbsl_imya_tipa{_currentContext.Suffix()}";
        if (_generatedHelpers.Contains(key)) return key;
        _generatedHelpers.Add(key);

        var h = new StringBuilder();
        var directive = _emitDirectives ? _currentContext.Directive() : null;
        if (directive is not null) h.AppendLine(directive);

        h.AppendLine($"Функция {key}(__obj)");
        h.AppendLine("    Если ТипЗнч(__obj) <> Тип(\"Структура\") Тогда");
        h.AppendLine("        Возврат \"\";");
        h.AppendLine("    КонецЕсли;");
        h.AppendLine("    Если НЕ __obj.Свойство(\"__typedbsl_type\") Тогда");
        h.AppendLine("        Возврат \"\";");
        h.AppendLine("    КонецЕсли;");
        h.AppendLine("    Возврат __obj.__typedbsl_type;");
        h.AppendLine("КонецФункции");
        _helpers.Add(h.ToString());
        return key;
    }

    private void EmitWithComments(
        StringBuilder sb, SourceSpan span, int indent, Action emit)
    {
        var ind = new string(' ', indent * 4);
        var attached = _comments.At(span);

        foreach (var cm in attached)
            if (cm.Placement is CommentPlacement.LeadingDeclaration
                             or CommentPlacement.LeadingStatement)
                sb.AppendLine($"{ind}{cm.Text}");

        emit();

        foreach (var cm in attached)
            if (cm.Placement == CommentPlacement.TrailingStatement)
                sb.AppendLine($"{ind}{cm.Text}");
    }

    private void Error(SourceSpan span, string message)
        => _diagnostics.Add(new Diagnostic(span, message));
}