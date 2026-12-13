using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

public sealed record ProjectPipelineResult(
    IReadOnlyList<CompiledModule> Modules,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool HasErrors => Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    public static ProjectPipelineResult Failed(IReadOnlyList<Diagnostic> diagnostics)
        => new(Array.Empty<CompiledModule>(), diagnostics);
}
