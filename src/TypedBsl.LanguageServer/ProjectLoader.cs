using TypedBsl.Compiler.Compilation.Project;

namespace TypedBsl.LanguageServer;

/// <summary>
/// Загружает ProjectContext по walk-up от файла до `typedbsl.json`
/// (как `tsconfig.json` в TS / `package.json` в Node).
///
/// Кэш по полному пути manifest'а. `Rebuild(uri)` инвалидирует кэш —
/// вызывается на didSave. На didChange — не пересчитываем (local-only
/// diagnostics работают и на unsaved).
///
/// Ограничение (MVP): свежий unsaved модуль даёт локальные типы в hover,
/// но его экспорты и `#Использовать` не видны из других модулей до didSave.
/// </summary>
public sealed class ProjectLoader
{
    private readonly Dictionary<string, ProjectContext> _cache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    /// <summary>ProjectContext для URI или null, если manifest не найден
    /// (single-file режим).</summary>
    public ProjectContext? GetProject(Uri uri)
    {
        var manifestPath = FindManifest(uri.LocalPath);
        if (manifestPath is null) return null;

        lock (_lock)
        {
            if (_cache.TryGetValue(manifestPath, out var cached))
                return cached;
        }

        var loaded = Load(manifestPath);
        lock (_lock)
        {
            _cache[manifestPath] = loaded;
        }
        return loaded;
    }

    /// <summary>Имя модуля для URI: из manifest (по FilePath) либо
    /// fallback — имя файла без `.tbsl`.</summary>
    public string? GetModuleName(Uri uri)
    {
        var path = uri.LocalPath;
        var ctx = GetProject(uri);
        if (ctx is not null)
        {
            var fullPath = Path.GetFullPath(path);
            foreach (var m in ctx.Modules)
            {
                if (string.Equals(Path.GetFullPath(m.FilePath), fullPath,
                    StringComparison.OrdinalIgnoreCase))
                    return m.Name;
            }
        }
        // Fallback: filename without .tbsl
        var name = Path.GetFileNameWithoutExtension(path);
        return string.IsNullOrEmpty(name) ? null : name;
    }

    /// <summary>Сбросить кэш для проекта, содержащего URI. Вызывается на didSave.</summary>
    public void Rebuild(Uri uri)
    {
        var manifestPath = FindManifest(uri.LocalPath);
        if (manifestPath is null) return;
        lock (_lock)
        {
            _cache.Remove(manifestPath);
        }
    }

    // ───────────── internals ─────────────

    private static string? FindManifest(string filePath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        while (dir is not null)
        {
            var candidate = Path.Combine(dir, "typedbsl.json");
            if (File.Exists(candidate)) return candidate;
            var parent = Path.GetDirectoryName(dir);
            if (parent == dir) break;  // root
            dir = parent;
        }
        return null;
    }

    private static ProjectContext Load(string manifestPath)
    {
        var manifestDir = Path.GetDirectoryName(manifestPath)!;
        var ctx = new ProjectContext(isStrict: false, manifestDir);
        new LoadProjectPass().Run(ctx);
        new BuildProjectSymbolsPass().Run(ctx);
        return ctx;
    }
}