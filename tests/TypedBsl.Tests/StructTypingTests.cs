using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Semantics;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class StructTypingTests
{
    private static IReadOnlyList<Diagnostic> Analyze(string source, bool strict = true)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        return CompilationPipeline.CreateDefault()
            .Run(module, isStrict: strict).Diagnostics;
    }

    // ───────────── Positive ─────────────

    [Fact]
    public void Struct_Field_Has_Inferred_Type()
    {
        var diags = Analyze("""
        Перем Y: Число;
        X = {Name: "John", Age: 30};
        Y = X.Age;
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Field_Access_Via_Chained_Assignment()
    {
        var diags = Analyze("""
        Перем Y: Строка;
        Y = {Name: "John"}.Name;
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Field_Assignment_Of_Compatible_Type()
    {
        var diags = Analyze("""
        X = {Age: 0};
        X.Age = 30;
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Spread_Preserves_Field_Types()
    {
        var diags = Analyze("""
        Перем Y: Число;
        Перем Z: Строка;
        Base = {Name: "John"};
        X = {...Base, Age: 30};
        Y = X.Age;
        Z = X.Name;
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Field_Function_Call_Works()
    {
        // Лямбда без return type annotation — грамматика её не поддерживает.
        var diags = Analyze("""
        Перем Y: Число;
        X = {Double: (n: Число) => n * 2};
        Y = X.Double(5);
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Dynamic_Struct_Allows_Any_Field_Access()
    {
        var diags = Analyze("""
        Перем X: Структура;
        Перем Y;
        Y = X.AnyField;
        X.AlsoAny = 42;
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Spread_Over_Dynamic_Keeps_Known_Field_Types()
    {
        var diags = Analyze("""
        Функция F(Данные: Структура)
            Обогащённые = {...Данные, Count: 0};
            Обогащённые.Count = "много";
        КонецФункции
        """);
        Assert.Contains(diags, d =>
            d.Severity == DiagnosticSeverity.Error && d.Message.Contains("поле 'Count'"));
    }

    [Fact]
    public void Struct_Spread_Over_Dynamic_Allows_Unknown_Field_Assignment()
    {
        var diags = Analyze("""
        Функция F(Данные: Структура)
            Обогащённые = {...Данные, Count: 0};
            Обогащённые.ДругойField = 5;
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    // ───────────── Negative (strict) ─────────────

    [Fact]
    public void Field_Wrong_Assign_Type_Is_Error()
    {
        var diags = Analyze("""
        Перем Y: Число;
        X = {Name: "John"};
        Y = X.Name;
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Unknown_Field_Read_Is_Error()
    {
        var diags = Analyze("""
        Перем Y;
        X = {Name: "John"};
        Y = X.Age;
        """);
        Assert.Contains(diags, d => d.Message.Contains("не имеет поля 'Age'"));
    }

    [Fact]
    public void Unknown_Field_Assignment_Is_Error()
    {
        var diags = Analyze("""
        X = {Name: "John"};
        X.Age = 30;
        """);
        Assert.Contains(diags, d => d.Message.Contains("не имеет поля 'Age'"));
    }

    [Fact]
    public void Field_Assign_Wrong_Type_Is_Error()
    {
        var diags = Analyze("""
        X = {Name: "John"};
        X.Name = 5;
        """);
        Assert.Contains(diags, d =>
            d.Message.Contains("Нельзя присвоить") && d.Message.Contains("'Name'"));
    }

    // ───────────── Negative (non-strict) ─────────────

    [Fact]
    public void Unknown_Field_In_NonStrict_Is_Warning()
    {
        var diags = Analyze("""
        Перем Y;
        X = {Name: "John"};
        Y = X.Age;
        """, strict: false);
        var d = diags.First(x => x.Message.Contains("не имеет поля 'Age'"));
        Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
    }

    // ───────────── Compatibility ─────────────

    [Fact]
    public void Struct_Is_Compatible_With_Named_Massiv_Param()
    {
        var diags = Analyze("""
        Функция F(X: Структура)
        КонецФункции
        F({a: 1});
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Width_Subtyping_Assign_To_Narrower_Param()
    {
        // {a: 1, b: 2} ⊑ {a: Число} — OK (width)
        var diags = Analyze("""
        Перем X: Структура;
        Перем Y: Структура;
        X = {a: 1, b: 2};
        Y = X;
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Array_Of_Different_Structs_Falls_Back_To_Dynamic()
    {
        var diags = Analyze("X = [{a: 1}, {b: 2}];");
        Assert.Empty(diags);
    }

    [Fact]
    public void Array_Of_Struct_And_Number_Is_Error()
    {
        var diags = Analyze("X = [{a: 1}, 2];");
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }
}
