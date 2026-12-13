using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Semantics.Types;

/// <summary>
/// Контейнер-таблица: табличная часть объекта (<c>ДокументОбъект.X.Товары</c>,
/// <c>СправочникОбъект.X.Товары</c>). Отдельно от <see cref="RecordType"/>:
/// Record — user-конструкт (сахар над Соответствием), TS — платформенный тип
/// с фиксированной семантикой (RowType, итерация, стандартные методы).
///
/// Создаётся только через <see cref="Metadata.MetadataIndex.Enrich"/> (из XML).
/// Пользователь не пишет <c>X: ТабличнаяЧасть.X.Y</c> в аннотации — TS живёт
/// только внутри объекта.
///
/// <see cref="RowType"/> — тип строки: <c>PlatformType("СтрокаТаблицы.X.Y", ...)</c>
/// с полями <c>НомерСтроки</c>, <c>Ссылка</c> + колонки.
/// <see cref="Columns"/> — колонки для hover/completion на самой TS
/// (<c>D.Товары.Цена</c> — редко, но валидно в 1С).
/// <see cref="Methods"/> — стандартные: <c>Добавить</c>, <c>Количество</c>,
/// <c>Очистить</c>, <c>Выгрузить</c>, <c>Найти</c>, <c>НайтиСтроки</c>.
/// </summary>
public sealed record TableType(
    string Name,
    IReadOnlyList<RecordField> Columns,
    IReadOnlyDictionary<string, FunctionType> Methods,
    Type RowType) : Type
{
    public override string ToString() => Name;
}
