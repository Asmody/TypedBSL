using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class BoundsGenericsParsingTests
{
    private static ModuleAst Parse(string source)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        return new AstBuilder().Build(parse.Tree);
    }

    [Fact]
    public void Generic_Param_With_Simple_Bound_Parses()
    {
        var m = Parse("""
        Функция Id<T: Число>(X: T): T
            Возврат X;
        КонецФункции
        """);
        var f = m.Declarations.Single(x => x.Name == "Id");
        Assert.Equal(new[] { "T" }, f.GenericParamsOrEmpty);
        Assert.Single(f.GenericParamBoundsOrEmpty);
        Assert.True(f.GenericParamBoundsOrEmpty.ContainsKey("T"));
        var bound = Assert.IsType<NamedTypeRef>(f.GenericParamBoundsOrEmpty["T"]);
        Assert.Equal("Число", bound.Name.ToString());
    }

    [Fact]
    public void Mixed_Bounds_Parse_Correctly()
    {
        // T без bound, R: Строка — в bounds только R
        var m = Parse("""
        Функция F<T, R: Строка>(X: T, Y: R): T
            Возврат X;
        КонецФункции
        """);
        var f = m.Declarations.Single(x => x.Name == "F");
        Assert.Equal(new[] { "T", "R" }, f.GenericParamsOrEmpty);
        Assert.Single(f.GenericParamBoundsOrEmpty);
        Assert.True(f.GenericParamBoundsOrEmpty.ContainsKey("R"));
        Assert.False(f.GenericParamBoundsOrEmpty.ContainsKey("T"));
    }

    [Fact]
    public void Generic_Without_Bounds_Parses_As_Before()
    {
        // Регрессия: <T> без bound — GenericParamBounds пустой
        var m = Parse("""
        Функция Id<T>(X: T): T
            Возврат X;
        КонецФункции
        """);
        var f = m.Declarations.Single(x => x.Name == "Id");
        Assert.Equal(new[] { "T" }, f.GenericParamsOrEmpty);
        Assert.Empty(f.GenericParamBoundsOrEmpty);
    }

    [Fact]
    public void Bound_On_Complex_Type_Parses()
    {
        // <T: Массив<Число>> — вложенные <>, ANTLR разбирает два GREATER-токена
        var m = Parse("""
        Функция SumArr<T: Массив<Число>>(Arr: T): Число
            Возврат 0;
        КонецФункции
        """);
        var f = m.Declarations.Single(x => x.Name == "SumArr");
        Assert.True(f.GenericParamBoundsOrEmpty.ContainsKey("T"));
        var bound = Assert.IsType<NamedTypeRef>(f.GenericParamBoundsOrEmpty["T"]);
        Assert.Equal("Массив", bound.Name.ToString());
        Assert.Single(bound.TypeArgsOrEmpty);
    }
}
