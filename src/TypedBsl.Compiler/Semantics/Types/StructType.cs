using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Semantics.Types;

/// <summary>
/// Тип структуры с известными полями. Возникает при выводе из литерала
/// <c>{a: 1, b: "x"}</c>. Пользователь не может написать его в аннотации;
/// аннотация <c>Структура</c> соответствует <c>NamedType("Структура")</c>
/// и совместима с <see cref="StructType"/> в обе стороны.
///
/// <see cref="HasUnknownFields"/> = true означает: литерал содержал spread
/// от динамического источника (<c>NamedType("Структура")</c> или <c>Unknown</c>),
/// поэтому могут быть ещё поля, которых мы не знаем. Правила доступа:
///   - поле в <see cref="Fields"/> — проверяется по типу;
///   - поля нет и <see cref="HasUnknownFields"/> = true — Unknown без ошибки;
///   - поля нет и <see cref="HasUnknownFields"/> = false — ошибка (strict) / warning.
/// </summary>
public sealed record StructType(
    IReadOnlyDictionary<string, Type> Fields,
    bool HasUnknownFields = false) : Type
{
    public override string ToString()
    {
        var fields = string.Join(", ", Fields.Select(kv => $"{kv.Key}: {kv.Value}"));
        if (HasUnknownFields)
            return fields.Length == 0 ? "Структура{...}" : $"Структура{{{fields}, ...}}";
        return $"Структура{{{fields}}}";
    }
}
