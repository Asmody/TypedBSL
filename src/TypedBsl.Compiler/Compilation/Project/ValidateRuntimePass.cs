using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

/// <summary>
/// Две проверки, связанные с runtime-модулями:
///
/// 1. Пользователь не должен объявлять модуль с именем
///    <c>__typedbsl_runtime_server</c> / <c>__typedbsl_runtime_client</c>.
///    Компилятор использует эти имена для собственных нужд.
///
/// 2. Пользователь не должен писать <c>#Использовать "__typedbsl_runtime_server"</c>.
///    Runtime-модуль подключается компилятором автоматически; в исходнике
///    `#Использовать` на него не нужен и создаёт цикл: runtime знает все
///    модули, модуль импортирует runtime — компилятор обрывает цикл
///    исключением этих имён из графа, но лучше предупредить.
/// </summary>
public sealed class ValidateRuntimePass : IProjectPass
{
    public string Name => "Validate Runtime";

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        GeneratedNames.ServerRuntimeModuleName,
        GeneratedNames.ClientRuntimeModuleName,
    };

    public ProjectPassResult Run(ProjectContext context)
    {
        var diagnostics = new List<Diagnostic>();

        foreach (var m in context.Modules)
        {
            if (ReservedNames.Contains(m.Name))
            {
                diagnostics.Add(new Diagnostic(
                    SourceSpan.None,
                    $"Module name '{m.Name}' is reserved for the runtime. " +
                    "Rename your module in typedbsl.json.",
                    DiagnosticSeverity.Error));
            }

            foreach (var used in m.Usings)
            {
                if (ReservedNames.Contains(used))
                {
                    diagnostics.Add(new Diagnostic(
                        SourceSpan.None,
                        $"Module '{m.Name}' uses '{used}', but runtime modules are " +
                        "attached automatically; no `#Использовать` needed. " +
                        "Remove this line.",
                        DiagnosticSeverity.Warning));
                }
            }
        }

        return new ProjectPassResult(diagnostics);
    }
}
