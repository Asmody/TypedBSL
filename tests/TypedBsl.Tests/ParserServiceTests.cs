using TypedBsl.Compiler;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class ParserServiceTests
{
    [Fact]
    public void Parses_Valid_Procedure()
    {
        var source = "Процедура Тест() КонецПроцедуры";
        var result = new BslParserService().Parse(source);

        Assert.True(result.Success);
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Tree);
    }

    [Fact]
    public void Reports_Error_For_Garbage_Input()
    {
        var source = "Процедура (((";
        var result = new BslParserService().Parse(source);

        Assert.False(result.Success);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Parses_Lambda_With_Typed_Params()
    {
        var source = "Ф = (x: Число, y: Число) => x + y;";
        var result = new BslParserService().Parse(source);
        Assert.True(result.Success, string.Join("; ", result.Errors));
    }

    [Fact]
    public void Parses_Lambda_With_No_Params()
    {
        var source = "Ф = () => Истина;";
        var result = new BslParserService().Parse(source);
        Assert.True(result.Success, string.Join("; ", result.Errors));
    }

    [Fact]
    public void Parses_Single_Param_Lambda_Without_Parens()
    {
        var source = "Ф = x => x * 2;";
        var result = new BslParserService().Parse(source);
        Assert.True(result.Success, string.Join("; ", result.Errors));
    }

    [Fact]
    public void Parses_Function_Return_Type()
    {
        var source = "Функция F(A: Число): Число Возврат A; КонецФункции";
        var result = new BslParserService().Parse(source);
        Assert.True(result.Success, string.Join("; ", result.Errors));
    }

    [Fact]
    public void Parses_Var_With_Type()
    {
        var source = "Перем X: Число;";
        var result = new BslParserService().Parse(source);
        Assert.True(result.Success, string.Join("; ", result.Errors));
    }

    [Fact]
    public void Parses_Function_Type_As_Var_Type()
    {
        var source = "Перем F: (Число, Число) => Число;";
        var result = new BslParserService().Parse(source);
        Assert.True(result.Success, string.Join("; ", result.Errors));
    }
}
