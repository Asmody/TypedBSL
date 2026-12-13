using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Playground.Services;

/// <summary>
/// Готовые примеры .tbsl-кода для playground. Хранятся в обычном C#-классе,
/// а не в .razor-файле, чтобы избежать ограничений Razor-парсера на raw strings.
/// </summary>
public static class Samples
{
    public const string Smoke = "Функция Удвоить(X: Число): Число\n" +
                                "    Возврат X * 2;\n" +
                                "КонецФункции";
}
