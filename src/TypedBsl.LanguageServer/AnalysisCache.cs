using System.Collections.Concurrent;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Query;

namespace TypedBsl.LanguageServer;

/// <summary>Кэш <see cref="TypeInfoProvider"/> по (uri, version). При didChange
/// version меняется — старый entry инвалидируется (lazy пересоздание).</summary>
public sealed class AnalysisCache
{
    public sealed record Entry(int Version, TypeInfoProvider Provider);

    private readonly ConcurrentDictionary<Uri, Entry> _cache = new();

    public TypeInfoProvider? GetOrCreate(Uri uri, DocumentStore.Entry doc)
    {
        if (_cache.TryGetValue(uri, out var existing) && existing.Version == doc.Version)
            return existing.Provider;

        if (doc.Ast is null) return null;  // parse error — нет AST

        var provider = new TypeInfoProvider(doc.Ast);
        _cache[uri] = new Entry(doc.Version, provider);
        return provider;
    }

    public void Invalidate(Uri uri) => _cache.TryRemove(uri, out _);
}