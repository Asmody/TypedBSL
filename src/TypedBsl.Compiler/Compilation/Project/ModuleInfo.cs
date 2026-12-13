using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

/// <summary>
/// Описание одного модуля проекта: имя (config), путь, тип, AST, зависимость
/// по <c>#Использовать</c>. Строится <see cref="LoadProjectPass"/>.
/// </summary>
public sealed record ModuleInfo(
    string Name,
    string FilePath,
    ModuleKind Kind,
    ModuleAst Ast,
    IReadOnlyList<string> Usings,
    string? ConfigPath = null,
    string? SourceText = null,
    bool External = false,
    string? Target = null);
