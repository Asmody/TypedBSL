using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Semantics;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class PlatformTypeSemanticTests
{
    private static IReadOnlyList<Diagnostic> Analyze(string source, bool strict = true)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        return CompilationPipeline.CreateDefault()
            .Run(module, isStrict: strict).Diagnostics;
    }

    // ───────────── Позитив ─────────────

    [Fact]
    public void Query_Execute_Returns_ResultQuery()
    {
        var diags = Analyze("""
        Процедура Тест()
            Запрос = Новый Запрос("ВЫБРАТЬ 1");
            Результат: РезультатЗапроса = Запрос.Выполнить();
        КонецПроцедуры
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Query_Chain_Returns_Boolean()
    {
        var diags = Analyze("""
        Процедура Тест()
            Запрос = Новый Запрос("ВЫБРАТЬ 1");
            Выборка = Запрос.Выполнить().Выбрать();
            Если Выборка.Следующий() Тогда
                Сообщить("есть");
            КонецЕсли;
        КонецПроцедуры
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Array_Count_Returns_Number()
    {
        var diags = Analyze("""
        Процедура Тест()
            Массив = Новый Массив;
            N: Число = Массив.Количество();
        КонецПроцедуры
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Literal_Count_Returns_Number()
    {
        // {X: 1} → StructType → нормализуется в "Структура" → реестр
        var diags = Analyze("""
        Процедура Тест()
            S = {X: 1};
            N: Число = S.Количество();
        КонецПроцедуры
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Query_Text_Property_Returns_String()
    {
        var diags = Analyze("""
        Процедура Тест()
            Запрос = Новый Запрос("ВЫБРАТЬ 1");
            S: Строка = Запрос.Текст;
        КонецПроцедуры
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void ResultQuery_Empty_Property_Returns_Boolean()
    {
        var diags = Analyze("""
        Процедура Тест()
            Запрос = Новый Запрос("ВЫБРАТЬ 1");
            Результат = Запрос.Выполнить();
            B: Булево = Результат.Пустой;
        КонецПроцедуры
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Table_Add_Returns_Row()
    {
        var diags = Analyze("""
        Процедура Тест()
            ТЗ = Новый ТаблицаЗначений;
            Стр: СтрокаТаблицыЗначений = ТЗ.Добавить();
        КонецПроцедуры
        """);
        Assert.Empty(diags);
    }

    // ───────────── Негатив ─────────────

    [Fact]
    public void Array_Insert_Wrong_Arg_Type_Is_Error()
    {
        // Массив.Вставить(Число, Любое) — передаём Строку первым
        var diags = Analyze("""
        Процедура Тест()
            Массив = Новый Массив;
            Массив.Вставить("x", 5);
        КонецПроцедуры
        """);
        Assert.Contains(diags, d =>
            d.Severity == DiagnosticSeverity.Error &&
            d.Message.Contains("Argument 1"));
    }

    [Fact]
    public void Array_Count_Assigned_To_String_Is_Error()
    {
        var diags = Analyze("""
        Процедура Тест()
            Массив = Новый Массив;
            S: Строка = Массив.Количество();
        КонецПроцедуры
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    // ───────────── Регрессия: StructType без реестра ─────────────

    [Fact]
    public void Struct_Unknown_Field_Still_Errors()
    {
        // {X: 1}.Y — Y нет в реестре, нет в полях, HasUnknownFields = false → Error
        var diags = Analyze("""
        Процедура Тест()
            S = {X: 1};
            N = S.Y;
        КонецПроцедуры
        """);
        Assert.Contains(diags, d => d.Message.Contains("не имеет поля 'Y'"));
    }
}
