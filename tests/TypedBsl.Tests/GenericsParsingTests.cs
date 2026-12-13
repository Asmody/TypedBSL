using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Semantics;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class GenericsTests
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
    public void Identity_Generic_Function_Infers_Call_Type()
    {
        var diags = Analyze("""
        Функция Id<T>(X: T): T
            Возврат X;
        КонецФункции

        R: Число = Id(5);
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Const_With_Two_Generic_Params()
    {
        var diags = Analyze("""
        Функция Const<T, R>(X: T, Y: R): R
            Возврат Y;
        КонецФункции

        R: Строка = Const(5, "hi");
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Generic_Function_String_Return_Compatible()
    {
        var diags = Analyze("""
        Функция Id<T>(X: T): T
            Возврат X;
        КонецФункции

        R: Строка = Id("hello");
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Generic_Function_With_Array_Param()
    {
        var diags = Analyze("""
        Функция First<T>(Arr: Массив<T>): T
            Возврат Arr[0];
        КонецФункции

        R: Число = First([1, 2, 3]);
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Generic_Function_With_Function_Param()
    {
        var diags = Analyze("""
        Функция ApplyFn<T, R>(X: T, F: (T) => R): R
            Возврат F(X);
        КонецФункции

        R: Строка = ApplyFn(5, x => "val: " + x);
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Generic_Array_Param_Annotation_Still_Works()
    {
        var diags = Analyze("""
        Функция Sum(A: Массив<Число>): Число
            Возврат A.Свернуть((acc, x) => acc + x, 0);
        КонецФункции

        R: Число = Sum([1, 2, 3]);
        """);
        Assert.Empty(diags);
    }

    // ───────────── Negative ─────────────

    [Fact]
    public void Generic_Param_Used_With_Number_Op_Is_Error()
    {
        var diags = Analyze("""
        Функция Bad<T>(X: T): T
            Возврат X + 1;
        КонецФункции
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Return_Concrete_Value_When_Return_Is_TypeVar_Is_Error()
    {
        var diags = Analyze("""
        Функция Bad<T>(): T
            Возврат 5;
        КонецФункции
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Conflicting_T_Unification_Is_Error()
    {
        var diags = Analyze("""
        Функция F<T>(A: T, B: T): T
            Возврат A;
        КонецФункции

        F(1, "hi");
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Generic_Call_With_Incompatible_Assignment_Is_Error()
    {
        var diags = Analyze("""
        Функция Id<T>(X: T): T
            Возврат X;
        КонецФункции

        R: Строка = Id(5);
        """);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Generic_Call_In_NonStrict_Still_Warns()
    {
        var diags = Analyze("""
        Функция Id<T>(X: T): T
            Возврат X;
        КонецФункции

        R: Строка = Id(5);
        """, strict: false);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Array_Of_Array_Generics()
    {
        var diags = Analyze("""
        Функция Flatten<T>(A: Массив<Массив<T>>): Массив<T>
            Перем R: Массив;
            R = Новый Массив;
            Возврат R;
        КонецФункции

        Res: Массив = Flatten([[1, 2], [3, 4]]);
        """);
        Assert.Empty(diags);
    }
}
