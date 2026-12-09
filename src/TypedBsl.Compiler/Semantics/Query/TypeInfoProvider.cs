using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Compilation.Passes;
using TypedBsl.Compiler.Compilation.Project;
using TypedBsl.Compiler.Lowering;

namespace TypedBsl.Compiler.Semantics.Query;

/// <summary>
/// Фасад для LSP: тип выражения в точке.
///
/// Прогоняет **мини-pipeline** (`LetDesugar` + `UfcsDesugar` + `MatchDesugar`)
/// перед семантикой — без desugar hover на 50% узлов даёт Unknown:
///   • LetStmtAst — Y не в LocalVars до LetDesugar
///   • UFCS X.M(args) — не развёрнут в M(X, args), intrinsics не сработают
///   • Match — не If-цепочка, pattern'ы не развёрнуты
///
/// Не прогоняет Defunctionalize/Materialize — они для codegen, не для типов.
///
/// Ограничение (P5-11): hover на type-аннотации (`Число` в `Y: Число`) — null,
/// после LetDesugar аннотация исчезает.
/// </summary>
public sealed class TypeInfoProvider
{
    private static readonly IAstPass[] QueryPipeline = new IAstPass[]
    {
        new LetDesugarPass(),
        new UfcsDesugarPass(),
        new MatchDesugarPass(),
    };

    private readonly SemanticAnalyzer _analyzer;
    private readonly ModuleAst _module;

    /// <summary>Диагностики: desugar + семантика на lowered AST.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public TypeInfoProvider(
        ModuleAst module,
        bool strict = false,
        ProjectContext? project = null,
        string? dispatcherModuleName = null)
    {
        var passCtx = new PassContext(
            strict, ModuleKind.Server, sourceText: null, project, dispatcherModuleName);
        var diags = new List<Diagnostic>();
        var current = module;
        foreach (var pass in QueryPipeline)
        {
            var r = pass.Run(current, passCtx);
            diags.AddRange(r.Diagnostics);
            current = r.Module;
            if (diags.Any(d => d.Severity == DiagnosticSeverity.Error)) break;
        }
        _module = current;

        _analyzer = new SemanticAnalyzer(strict, project, dispatcherModuleName);
        diags.AddRange(_analyzer.Analyze(_module));
        Diagnostics = diags;
    }

    /// <summary>Тип выражения в (line, col) — 1-based line, 0-based col.
    /// <c>null</c> — позиция не в expression или тип не резолвится.</summary>
    public Type? GetTypeAtPosition(int line, int col)
    {
        // Читаем из таблицы типов (заполнена во время Analyze с правильным
        // expected-контекстом). Раньше вызывали TypeOf с null expected —
        // для лямбд давало (?) => ? вместо (Employee) => Boolean.
        var node = AstQuery.NodeAtPosition(_module, line, col)
                ?? AstQuery.NodeAtPosition(_module, line, col - 1);
        if (node is null) return null;
        return _analyzer.TryGetType(node.Span);
    }

    /// <summary>
    /// Completion после <c>.</c>: <c>R.|X</c> или <c>R.X|</c> (cursor внутри
    /// member-access span).
    ///
    /// Использует <see cref="AstQuery.NodeAtPosition"/> (smallest-wins): для
    /// <c>P.X</c> с cursor между <c>.</c> и <c>X</c> возвращается
    /// <see cref="MemberAccessExprAst"/> (span <c>.X</c> — меньше, чем widened
    /// span <c>P.X</c> у base <c>P</c>, см. P4-18). Из него берём
    /// <c>.Target</c> — базовый identifier.
    ///
    /// <b>Не поддерживается</b> (MVP): cursor после <c>P.</c> без member
    /// (buffer не парсится — `P.` невалидный синтаксис). Error recovery — P4-21.
    /// </summary>
    public IReadOnlyList<MemberInfo> GetMemberCompletionsAtPosition(int line, int col)
    {
        var node = AstQuery.NodeAtPosition(_module, line, col)
                ?? AstQuery.NodeAtPosition(_module, line, col - 1);

        ExprAst? baseExpr = node switch
        {
            MemberAccessExprAst ma => ma.Target,
            CallExprAst { Arguments.Count: 0 } call => call.Target,
            CallStmtAst { Call: CallExprAst { Arguments.Count: 0 } c } => c.Target,
            _ => null,
        };
        if (baseExpr is null) return Array.Empty<MemberInfo>();

        var scope = _analyzer.GetScopeAtPosition(_module, line, Math.Max(0, col - 1))
                 ?? _analyzer.GetScopeAtPosition(_module, line, col);
        if (scope is null) return Array.Empty<MemberInfo>();

        var baseType = _analyzer.TypeOf(baseExpr, scope);
        return TypeMembers.MembersOf(baseType).ToList();
    }

    /// <summary>
    /// Completion в expression-позиции: locals (params, let, for-each),
    /// module vars, module functions, Records.
    /// <paramref name="line"/>, <paramref name="col"/> — позиция cursor.
    /// </summary>
    public IReadOnlyList<MemberInfo> GetExpressionCompletionsAtPosition(int line, int col)
    {
        var scope = _analyzer.GetScopeAtPosition(_module, line, col);
        if (scope is null) return Array.Empty<MemberInfo>();

        var result = new List<MemberInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var current = scope;
        while (current is not null)
        {
            foreach (var sym in current.AllSymbols())
            {
                if (!seen.Add(sym.Name)) continue;
                result.Add(new MemberInfo(sym.Name, sym.Type, sym.Kind switch
                {
                    SymbolKind.Function => MemberKind.Method,
                    SymbolKind.Record => MemberKind.Field,
                    _ => MemberKind.Field,
                }));
            }
            current = current.Parent;
        }
        return result;
    }
}