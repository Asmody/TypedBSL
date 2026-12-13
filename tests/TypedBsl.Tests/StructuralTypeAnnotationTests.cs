using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Semantics;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class StructuralTypeAnnotationTests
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
    public void Exact_Struct_Param_Accepts_Exact_Struct_Literal()
    {
        var diags = Analyze("""
        Функция F(X: {Name: Строка}): Строка
            Возврат X.Name;
        КонецФункции
        Р = F({Name: "John"});
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Width_Subtyping_Param_Accepts_Extra_Fields()
    {
        var diags = Analyze("""
        Функция F(X: {Name: Строка}): Строка
            Возврат X.Name;
        КонецФункции
        Р = F({Name: "John", Age: 30});
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Multi_Field_Struct_Param()
    {
        var diags = Analyze("""
        Функция F(X: {A: Число, B: Число}): Число
            Возврат X.A + X.B;
        КонецФункции
        Р = F({A: 1, B: 2});
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Return_Type_Is_Checked()
    {
        var diags = Analyze("""
        Функция F(): {Name: Строка}
            Возврат {Name: "John"};
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Return_With_Extra_Fields_Allowed()
    {
        // {Name, Age} ⊑ {Name} — width
        var diags = Analyze("""
        Функция F(): {Name: Строка}
            Возврат {Name: "John", Age: 30};
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Nested_Struct_Type_Annotation()
    {
        var diags = Analyze("""
        Функция F(X: {P: {Name: Строка}}): Строка
            Возврат X.P.Name;
        КонецФункции
        Р = F({P: {Name: "John"}});
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Empty_Struct_Type_Annotation()
    {
        var diags = Analyze("""
        Функция F(X: {}): {}
            Возврат {};
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Named_Struct_Compatible_With_Structural()
    {
        // NamedType("Структура") ⊑ StructType — permissive, как и раньше
        var diags = Analyze("""
        Функция F(X: {Name: Строка})
        КонецФункции
        Функция G(Y: Структура)
            F(Y);
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Let_With_Struct_Type_Annotation()
    {
        var diags = Analyze("""
        Процедура Тест()
            P: {Name: Строка, Age: Число} = {Name: "John", Age: 30};
        КонецПроцедуры
        """);
        Assert.Empty(diags);
    }

    // ───────────── Negative (strict) ─────────────

    [Fact]
    public void Missing_Field_In_Argument_Is_Error()
    {
        var diags = Analyze("""
        Функция F(X: {Name: Строка}): Строка
            Возврат X.Name;
        КонецФункции
        Р = F({Age: 30});
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Wrong_Field_Type_In_Argument_Is_Error()
    {
        var diags = Analyze("""
        Функция F(X: {Name: Строка}): Строка
            Возврат X.Name;
        КонецФункции
        Р = F({Name: 5});
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Struct_Return_Wrong_Field_Type_Is_Error()
    {
        var diags = Analyze("""
        Функция F(): {Name: Строка}
            Возврат {Name: 5};
        КонецФункции
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Struct_Return_Missing_Field_Is_Error()
    {
        var diags = Analyze("""
        Функция F(): {Name: Строка, Age: Число}
            Возврат {Name: "John"};
        КонецФункции
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    // ───────────── Negative (non-strict) ─────────────

    [Fact]
    public void Missing_Field_In_NonStrict_Is_Warning()
    {
        var diags = Analyze("""
        Функция F(X: {Name: Строка}): Строка
            Возврат X.Name;
        КонецФункции
        Р = F({Age: 30});
        """, strict: false);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Warning);
    }
}
