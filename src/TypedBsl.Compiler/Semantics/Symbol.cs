namespace TypedBsl.Compiler.Semantics;

public enum SymbolKind {
    Variable,
    Parameter,
    Function,
    Record,
}

public sealed record Symbol(string Name, Type Type, SymbolKind Kind);

public sealed class Scope
{
    private readonly Dictionary<string, Symbol> _symbols = new(StringComparer.OrdinalIgnoreCase);
    public Scope? Parent { get; }

    public Scope(Scope? parent = null) { Parent = parent; }

    public bool TryDeclare(string name, Type type, SymbolKind kind)
        => _symbols.TryAdd(name, new Symbol(name, type, kind));

    public Symbol? Lookup(string name)
        => _symbols.TryGetValue(name, out var s) ? s : Parent?.Lookup(name);
}