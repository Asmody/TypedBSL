using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class FreeVarCollectorTests
{
    private static LambdaExprAst ParseLambda(string source)
    {
        // Парсим как `Ф = <lambda>;` внутри функции — чтобы лямбда
        // была в AST в том же виде, что и у пользователя.
        var full = "Функция Т()\n    Ф = " + source + ";\nКонецФункции";
        var parse = new BslParserService().Parse(full);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var m = new AstBuilder().Build(parse.Tree);
        var f = m.Declarations.Single();
        var assign = (AssignmentStmtAst)f.Body.Statements[0];
        return (LambdaExprAst)assign.Value;
    }

    private static IReadOnlyList<string> Collect(
        string source, IReadOnlySet<string>? globals = null)
        => FreeVarCollector.Collect(ParseLambda(source), globals);

    [Fact]
    public void Simple_Capture()
    {
        var vars = Collect("x => x * K");
        Assert.Equal(new[] { "K" }, vars);
    }

    [Fact]
    public void No_Capture()
    {
        Assert.Empty(Collect("x => x * 2"));
    }

    [Fact]
    public void Function_Name_Not_Captured()
    {
        // Сообщить — имя функции, не переменная
        Assert.Empty(Collect("x => Сообщить(x)"));
    }

    [Fact]
    public void Cross_Module_Helper_Not_Captured()
    {
        // Модели.__typedbsl_record_Employee_IsAdult — Модели это модуль
        Assert.Empty(Collect("x => Модели.__typedbsl_record_Employee_IsAdult(x)"));
    }

    [Fact]
    public void Nested_Lambda_No_Capture()
    {
        // Outer: x => y => x + y
        // x bound by outer, y bound by inner. No free vars in outer scope.
        Assert.Empty(Collect("x => y => x + y"));
    }

    [Fact]
    public void Nested_Lambda_Captures_Outer_Scope()
    {
        // Outer: x => y => x + y + K
        // K — свободная (не param ни outer, ни inner)
        Assert.Equal(new[] { "K" }, Collect("x => y => x + y + K"));
    }

    [Fact]
    public void Block_Let_Not_Captured()
    {
        var vars = Collect("x => { K: Число = 5; Возврат x * K; }");
        // K — block-local, не захват
        Assert.Empty(vars);
    }

    [Fact]
    public void Block_ForEach_Var_Not_Captured()
    {
        var vars = Collect("x => { Для Каждого Y Из Arr Цикл Сообщить(Y); КонецЦикла; }");
        // Arr — захват, Y — переменная цикла
        Assert.Equal(new[] { "Arr" }, vars);
    }

    [Fact]
    public void Block_For_Var_Not_Captured()
    {
        var vars = Collect("x => { Для I = 1 По N Цикл Сообщить(I); КонецЦикла; }");
        // N — захват, I — переменная цикла
        Assert.Equal(new[] { "N" }, vars);
    }

    [Fact]
    public void Globals_Are_Skipped()
    {
        var globals = new HashSet<string>(new[] { "K" }, StringComparer.OrdinalIgnoreCase);
        var vars = Collect("x => x * K", globals);
        Assert.Empty(vars);
    }

    [Fact]
    public void Member_Access_Captures_Target()
    {
        var vars = Collect("x => U.Name");
        Assert.Equal(new[] { "U" }, vars);
    }

    [Fact]
    public void Block_Let_Inside_If_Used_After()
    {
        // Y объявлен в if, используется после — function-scoped в лямбде,
        // не должен быть free var.
        var vars = Collect("""
    x => {
        Если x > 0 Тогда
            Y: Число = x * 2;
        КонецЕсли;
        Возврат Y;
    }
    """);
        Assert.Empty(vars);
    }

    [Fact]
    public void Block_AutoDecl_Inside_If_Used_After()
    {
        // То же с auto-decl: X = value (без let)
        var vars = Collect("""
    x => {
        Если x > 0 Тогда
            X = x * 2;
        КонецЕсли;
        Возврат X;
    }
    """);
        Assert.Empty(vars);
    }
}
