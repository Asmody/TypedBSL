using TypedBsl.Compiler.Semantics;

namespace TypedBsl.Compiler.Compilation.Project;

public interface IProjectPass
{
    string Name { get; }
    ProjectPassResult Run(ProjectContext context);
}

public sealed record ProjectPassResult(IReadOnlyList<Diagnostic> Diagnostics);