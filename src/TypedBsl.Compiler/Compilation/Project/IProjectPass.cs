using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

public interface IProjectPass
{
    string Name { get; }
    ProjectPassResult Run(ProjectContext context);
}

public sealed record ProjectPassResult(IReadOnlyList<Diagnostic> Diagnostics);
