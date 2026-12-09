namespace TypedBsl.Compiler.Semantics;

/// <summary>
/// Тип Record'а с полями и методами. Nominal — два Record'а с одинаковыми
/// полями несовместимы, если у них разные имена.
///
/// <see cref="Fields"/> — упорядочены (детерминированный порядок аргументов
/// конструктора). <see cref="Methods"/> — словарь по имени (метод lookup
/// по имени, порядок не важен).
///
/// В `IsCompatible` методы НЕ участвуют: два `Point` с одинаковыми полями
/// но разными наборами методов считаются совместимыми, если у target все
/// методы, которые он ожидает, есть в value. См. `TypeCompat`.
/// </summary>
public sealed record RecordType(
    string Name,
    IReadOnlyList<RecordField> Fields,
    IReadOnlyDictionary<string, FunctionType>? Methods,
    /// <summary>
    /// <c>true</c> для платформенных типов (<c>СправочникСсылка.X</c> и т.п.):
    /// у них есть пользовательские реквизиты, известные только из метаданных.
    /// Неизвестные поля/методы → <c>Unknown</c> без диагностики (P2-11).
    /// User Records — <c>false</c> (неизвестное поле = error).
    /// </summary>
    bool HasUnknownFields = false) : Type
{
    public IReadOnlyDictionary<string, FunctionType> MethodsOrEmpty =>
        Methods ?? EmptyMethods;

    private static readonly IReadOnlyDictionary<string, FunctionType> EmptyMethods
        = new Dictionary<string, FunctionType>();

    public override string ToString()
        => $"{Name}{{{string.Join(", ", Fields.Select(f => $"{f.Name}: {f.Type}"))}}}";

    public RecordField? GetField(string name)
    {
        foreach (var f in Fields)
            if (f.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return f;
        return null;
    }

    public FunctionType? GetMethod(string name)
        => MethodsOrEmpty.TryGetValue(name, out var m) ? m : null;
}

public sealed record RecordField(string Name, Type Type);