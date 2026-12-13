using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

/// <summary>
/// Собирает AST для <c>__typedbsl_runtime_server</c> и <c>__typedbsl_runtime_client</c>
/// из финальных AST модулей проекта.
///
/// Сканирует все <c>Экспорт</c>-функции с префиксом <c>__typedbsl_lambda_&lt;Module&gt;__</c>
/// в модулях <see cref="ModuleKind.ServerCommon"/> / <see cref="ModuleKind.ClientCommon"/>.
/// Модули формы и legacy <see cref="ModuleKind.Server"/> / <see cref="ModuleKind.Client"/>
/// не попадают в runtime — их лямбды и диспетчер локальные.
///
/// Один диспетчер на модуль-хост:
///   Функция __typedbsl_invoke(__lambda, __a_0..__a_4)
///       __mod = __lambda.Module;
///       Если __mod = "A" Тогда ... ИначеЕсли __mod = "B" Тогда ... КонецЕсли;
///       ВызватьИсключение СтрШаблон("Неизвестная лямбда: %1.%2", __mod, __lambda.Name);
///   КонецФункции
///
/// Генерируется только если есть хоть одна лямбда соответствующего контекста.
/// </summary>
public static class RuntimeModuleGenerator
{
    public static IReadOnlyList<RuntimeModuleAst> Generate(
        IReadOnlyList<ModuleInfo> modules,
        IReadOnlyDictionary<string, ModuleAst> finalAsts)
    {
        var serverLambdas = new List<LambdaSig>();
        var clientLambdas = new List<LambdaSig>();

        foreach (var m in modules)
        {
            if (m.Kind != ModuleKind.ServerCommon && m.Kind != ModuleKind.ClientCommon)
                continue;
            if (!finalAsts.TryGetValue(m.Name, out var ast))
                continue;

            var target = m.Kind == ModuleKind.ServerCommon ? serverLambdas : clientLambdas;
            target.AddRange(ExtractLambdas(m.Name, ast));
        }

        var result = new List<RuntimeModuleAst>();
        if (serverLambdas.Count > 0)
        {
            var ast = BuildDispatcherAst(GeneratedNames.ServerRuntimeModuleName, MethodContext.Server, serverLambdas);
            result.Add(new RuntimeModuleAst(GeneratedNames.ServerRuntimeModuleName, ModuleKind.ServerCommon, ast));
        }
        if (clientLambdas.Count > 0)
        {
            var ast = BuildDispatcherAst(GeneratedNames.ClientRuntimeModuleName, MethodContext.Client, clientLambdas);
            result.Add(new RuntimeModuleAst(GeneratedNames.ClientRuntimeModuleName, ModuleKind.ClientCommon, ast));
        }
        return result;
    }

    // ───────────── signature extraction ─────────────

    private sealed record LambdaSig(
        string ModuleName,
        string BodyFuncName,
        int CaptureCount,
        int ArgCount);

    private static IEnumerable<LambdaSig> ExtractLambdas(string moduleName, ModuleAst ast)
    {
        var prefix = GeneratedNames.LambdaModulePrefix(moduleName);
        foreach (var f in ast.Declarations)
        {
            if (!f.IsFunction) continue;
            if (!f.IsExport) continue;
            if (!f.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;

            int captures = 0, args = 0;
            foreach (var p in f.Params)
            {
                if (p.Name.StartsWith(GeneratedNames.CaptureParamPrefix, StringComparison.Ordinal)) captures++;
                else if (p.Name.StartsWith(GeneratedNames.ArgParamPrefix, StringComparison.Ordinal)) args++;
            }

            yield return new LambdaSig(moduleName, f.Name, captures, args);
        }
    }

    // ───────────── dispatcher AST construction ─────────────

    private static ModuleAst BuildDispatcherAst(
        string moduleName, MethodContext ctx, IReadOnlyList<LambdaSig> lambdas)
    {
        var span = SourceSpan.None;
        var lambdaVar = new IdentifierExprAst(span, GeneratedNames.LambdaVariable);
        var modVar = new IdentifierExprAst(span, "__mod");

        var groups = lambdas
            .GroupBy(l => l.ModuleName, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();

        var bodyStmts = new List<StmtAst>
        {
            new AssignmentStmtAst(span, modVar,
                new MemberAccessExprAst(span, lambdaVar, "Module")),
        };

        var moduleBranches = BuildModuleBranches(span, lambdaVar, modVar, groups);
        if (moduleBranches is not null) bodyStmts.Add(moduleBranches);

        var errorMessage = new CallExprAst(span,
            new IdentifierExprAst(span, "СтрШаблон"),
            new List<ExprAst?>
            {
                StringLit(span, "Неизвестная лямбда: %1.%2"),
                modVar,
                new MemberAccessExprAst(span, lambdaVar, "Name"),
            });
        bodyStmts.Add(new RaiseStmtAst(span, errorMessage));

        var dispatcherParams = new List<ParamAst>
        {
            new(span, GeneratedNames.LambdaVariable, null, null, ByVal: false),
        };
        for (int i = 0; i < 5; i++)
            dispatcherParams.Add(new ParamAst(span, $"{GeneratedNames.ArgParamPrefix}{i}", null,
                new LiteralExprAst(span, null, LiteralKind.Undefined), ByVal: false));

        var dispatcher = new FuncDeclAst(
            span,
            GeneratedNames.Invoke,
            dispatcherParams,
            Array.Empty<VarDeclAst>(),
            ReturnType: null,
            Body: new BlockStmtAst(span, bodyStmts),
            IsFunction: true,
            IsExport: true,
            IsAsync: false,
            CompilerDirectives: Array.Empty<string>(),
            Context: ctx);

        return new ModuleAst(
            span,
            Array.Empty<VarDeclAst>(),
            new[] { dispatcher },
            new BlockStmtAst(span, Array.Empty<StmtAst>()),
            DefaultContext: ctx,
            ModuleName: moduleName);
    }

    private static IfStmtAst? BuildModuleBranches(
        SourceSpan span,
        IdentifierExprAst lambdaVar,
        IdentifierExprAst modVar,
        IReadOnlyList<IGrouping<string, LambdaSig>> groups)
    {
        if (groups.Count == 0) return null;

        var first = groups[0];
        var firstCheck = BuildModuleCheck(span, modVar, first.Key);
        var firstBody = BuildInnerBranches(span, lambdaVar, first);

        var elseIfs = new List<(ExprAst Condition, BlockStmtAst Body)>();
        for (int i = 1; i < groups.Count; i++)
        {
            var g = groups[i];
            elseIfs.Add((BuildModuleCheck(span, modVar, g.Key),
                         new BlockStmtAst(span, new[] { (StmtAst)BuildInnerBranches(span, lambdaVar, g) })));
        }

        return new IfStmtAst(
            span, firstCheck,
            new BlockStmtAst(span, new[] { (StmtAst)firstBody }),
            elseIfs,
            ElseBody: null);
    }

    private static BinaryExprAst BuildModuleCheck(
        SourceSpan span, IdentifierExprAst modVar, string moduleName)
        => new(span, modVar, BinaryOp.Eq, StringLit(span, moduleName));

    private static IfStmtAst BuildInnerBranches(
        SourceSpan span, IdentifierExprAst lambdaVar, IEnumerable<LambdaSig> lambdas)
    {
        var list = lambdas.OrderBy(l => l.BodyFuncName, StringComparer.Ordinal).ToList();
        var moduleName = list[0].ModuleName;

        var first = list[0];
        var firstCheck = BuildLambdaCheck(span, lambdaVar, first.BodyFuncName);
        var firstBody = BuildLambdaReturn(span, lambdaVar, moduleName, first);

        var elseIfs = new List<(ExprAst Condition, BlockStmtAst Body)>();
        for (int i = 1; i < list.Count; i++)
        {
            var lam = list[i];
            elseIfs.Add((BuildLambdaCheck(span, lambdaVar, lam.BodyFuncName),
                         new BlockStmtAst(span, new[] { (StmtAst)BuildLambdaReturn(span, lambdaVar, moduleName, lam) })));
        }

        return new IfStmtAst(
            span, firstCheck,
            new BlockStmtAst(span, new[] { (StmtAst)firstBody }),
            elseIfs,
            ElseBody: null);
    }

    private static BinaryExprAst BuildLambdaCheck(
        SourceSpan span, IdentifierExprAst lambdaVar, string bodyFuncName)
        => new(span,
            new MemberAccessExprAst(span, lambdaVar, "Name"),
            BinaryOp.Eq,
            StringLit(span, bodyFuncName));

    private static ReturnStmtAst BuildLambdaReturn(
        SourceSpan span, IdentifierExprAst lambdaVar, string moduleName, LambdaSig sig)
    {
        var callArgs = new List<ExprAst?>();
        for (int i = 0; i < sig.CaptureCount; i++)
            callArgs.Add(new MemberAccessExprAst(span, lambdaVar, $"Cap{i}"));
        for (int i = 0; i < sig.ArgCount; i++)
            callArgs.Add(new IdentifierExprAst(span, $"{GeneratedNames.ArgParamPrefix}{i}"));

        var call = new CallExprAst(span,
            new MemberAccessExprAst(span,
                new IdentifierExprAst(span, moduleName),
                sig.BodyFuncName),
            callArgs);
        return new ReturnStmtAst(span, call);
    }

    private static LiteralExprAst StringLit(SourceSpan span, string value)
        => new(span, "\"" + value + "\"", LiteralKind.String);
}
