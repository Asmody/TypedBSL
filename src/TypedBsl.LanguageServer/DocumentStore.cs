using System.Collections.Concurrent;
using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;

namespace TypedBsl.LanguageServer;

/// <summary>Versioned-хранилище открытых документов. Uri → source + AST.
/// Парсинг — на didOpen/didChange (full sync). На ошибку парсинга AST = null.</summary>
public sealed class DocumentStore
{
    public sealed record Entry(int Version, string Source, ModuleAst? Ast);

    private readonly ConcurrentDictionary<Uri, Entry> _docs = new();

    public Entry? Get(Uri uri) => _docs.TryGetValue(uri, out var e) ? e : null;

    public Entry Set(Uri uri, int version, string source, string? moduleName)
    {
        ModuleAst? ast = null;
        if (new BslParserService().Parse(source) is { Success: true, Tree: { } tree })
        {
            ast = new AstBuilder().Build(tree);
            if (!string.IsNullOrEmpty(moduleName))
                ast = ast with { ModuleName = moduleName };
        }
        var entry = new Entry(version, source, ast);
        _docs[uri] = entry;
        return entry;
    }

    /// <summary>Все открытые URI (для ScheduleAll на didSave).</summary>
    public IReadOnlyCollection<Uri> AllUris() => _docs.Keys.ToList();

    public void Remove(Uri uri) => _docs.TryRemove(uri, out _);
}