using TypedBsl.Compiler.Compilation;

namespace TypedBsl.Cli;

/// <summary>
/// Результат разбора CLI-аргументов. Чистый record — без I/O, легко тестируется.
/// </summary>
public sealed record ParsedArgs(
    string? SourcePath,
    string? OutputPath,
    string? ProjectPath,
    string? OutputDir,
    bool ShowTree,
    bool ShowTokens,
    bool DiagnosticsOnly,
    bool Force,
    bool Strict,
    bool NoDirectives,
    ModuleKind ModuleKind,
    bool ShowVersion,
    bool ShowHelp,
    IReadOnlyList<string> Warnings,
    string? Error);