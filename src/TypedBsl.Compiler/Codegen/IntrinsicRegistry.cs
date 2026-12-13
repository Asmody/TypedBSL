using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Codegen;

public enum IntrinsicKind {
    Map,
    Filter,
    Reduce,
    ForEach,
    EtoTipZnch,
    ImyaTipa,
}

public static class IntrinsicRegistry
{
    private static readonly Dictionary<string, IntrinsicKind> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Преобразовать"] = IntrinsicKind.Map,
        ["Фильтр"] = IntrinsicKind.Filter,
        ["Свернуть"] = IntrinsicKind.Reduce,
        ["ДляКаждого"] = IntrinsicKind.ForEach,
        ["ЭтоТипЗнч"] = IntrinsicKind.EtoTipZnch,
        ["ИмяТипа"] = IntrinsicKind.ImyaTipa,
    };

    public static bool TryGet(string name, out IntrinsicKind kind)
        => Map.TryGetValue(name, out kind);

    public static IEnumerable<string> Names => Map.Keys;
}
