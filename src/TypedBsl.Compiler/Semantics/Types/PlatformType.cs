using TypedBsl.Compiler.Semantics.Analysis;
using TypedBsl.Compiler.Semantics.Platform;
namespace TypedBsl.Compiler.Semantics.Types;

/// <summary>
/// Тип экземпляра платформенного объекта 1С: <c>СправочникСсылка.X</c>,
/// <c>ДокументОбъект.X</c>, <c>ПеречислениеСсылка.X</c>, <c>РегистрСведенийНаборЗаписей.X</c>
/// и т.п.
///
/// Принципиально отделён от <see cref="RecordType"/>: Record — user-конструкт
/// (синтаксический сахар над «Соответствием» с собственным синтаксисом описания
/// методов), а <see cref="PlatformType"/> — встроенный тип платформы с
/// фиксированным набором стандартных полей/методов, к которым добавляются
/// пользовательские реквизиты из метаданных.
///
/// <see cref="HasUnknownFields"/> = <c>true</c>, когда метаданные ещё не
/// подгружены (любое поле — потенциальный реквизит, typos не ловятся). После
/// обогащения через <see cref="Metadata.MetadataIndex.Enrich"/> становится
/// <c>false</c> — неизвестное поле даёт ошибку.
/// </summary>
public sealed record PlatformType(
    string Name,
    IReadOnlyList<RecordField> Fields,
    IReadOnlyDictionary<string, FunctionType> Methods,
    bool HasUnknownFields = true,
    IReadOnlyDictionary<string, PlatformMethod>? MethodInfo = null) : Type
{
    private static readonly IReadOnlyDictionary<string, FunctionType> EmptyMethods
        = new Dictionary<string, FunctionType>();

    public override string ToString() => Name;

    public RecordField? GetField(string name)
    {
        foreach (var f in Fields)
            if (f.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return f;
        return null;
    }

    public FunctionType? GetMethod(string name)
        => Methods.TryGetValue(name, out var m) ? m : null;

    /// <summary>
    /// Метаданные метода (имена параметров + русские имена типов) для LSP.
    /// <c>null</c>, если метод синтетический и имён не имеет (fallback на
    /// <see cref="GetMethod"/> + позиционные имена <c>a{i}</c>).
    /// </summary>
    public PlatformMethod? GetMethodInfo(string name)
        => MethodInfo is not null && MethodInfo.TryGetValue(name, out var m) ? m : null;
}
