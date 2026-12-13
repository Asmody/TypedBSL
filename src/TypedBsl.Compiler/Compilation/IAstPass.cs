using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation;

/// <summary>
/// Один шаг компиляции, преобразующий AST. Проходы независимы и не должны
/// знать друг о друге; коммуникация — через <see cref="PassContext"/>.
/// </summary>
public interface IAstPass
{
    /// <summary>Человекочитаемое имя для диагностик и логов.</summary>
    string Name { get; }

    PassResult Run(ModuleAst module, PassContext context);
}

public sealed record PassResult(ModuleAst Module, IReadOnlyList<Diagnostic> Diagnostics);

public sealed record PipelineResult(
    ModuleAst FinalModule,
    IReadOnlyList<Diagnostic> Diagnostics,
    ModuleKind ModuleKind,
    CommentAttachments Comments)
{
    public bool HasErrors => Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}
