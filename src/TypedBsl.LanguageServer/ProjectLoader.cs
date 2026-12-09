using TypedBsl.Compiler.Compilation.Project;

namespace TypedBsl.LanguageServer;

/// <summary>
/// Загрузка проекта для LSP. MVP: single-file режим (ProjectContext = null).
/// Полная multi-module загрузка (manifest + ad-hoc scan) — D.5.
/// </summary>
public sealed class ProjectLoader
{
    private readonly string? _workspaceRoot;

    public ProjectLoader(string? workspaceRoot)
    {
        _workspaceRoot = workspaceRoot;
    }

    /// <summary>
    /// ProjectContext для URI. MVP — <c>null</c> (single-file).
    /// В D.5: поиск `typedbsl.json` в workspace root, fallback на ad-hoc scan.
    /// </summary>
    public ProjectContext? GetProject(Uri uri) => null;
}