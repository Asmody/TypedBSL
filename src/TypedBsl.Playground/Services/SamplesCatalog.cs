using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Playground.Services;

public sealed record ExampleInfo(string Id, string Title, string Description);

/// <summary>
/// Каталог примеров. Идентификаторы соответствуют файлам в wwwroot/examples/{id}.tbsl.
/// </summary>
public static class SamplesCatalog
{
    public static readonly IReadOnlyList<ExampleInfo> All = new[]
    {
        new ExampleInfo("records",
            "Records и методы",
            "Nominal-типы, this, ЭтоТипЗнч, методы Record'ов"),
        new ExampleInfo("lambdas",
            "Лямбды и block-лямбды",
            "Inline, escape, ДляКаждого, цепочки"),
        new ExampleInfo("generics",
            "Generics и bounds",
            "Id<T>, Id<T: Число>, обобщённые утилиты"),
        new ExampleInfo("sales",
            "Продажи: запрос + Record + лямбды",
            "Домен → запрос → агрегация → отчёт"),
        new ExampleInfo("ufcs",
            "UFCS и inline-литералы",
            "arr.Преобразовать(x => ...), [1, 2, 3], {Name: \"x\"}"),
        new ExampleInfo("errors",
            "Ошибки компилятора",
            "Что ловит TypedBSL, но пропускает обычный BSL"),
    };

    public const string DefaultId = "records";

    public static ExampleInfo ById(string id)
        => All.FirstOrDefault(e => e.Id == id) ?? All[0];
}
