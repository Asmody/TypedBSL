using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class UsingParsingTests
{
    private static ModuleAst Parse(string source)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        return new AstBuilder().Build(parse.Tree);
    }

    [Fact]
    public void Single_Using_Is_Captured()
    {
        var m = Parse("""
        #Использовать "Коллекции"

        Функция Тест()
        КонецФункции
        """);
        Assert.Equal(new[] { "Коллекции" }, m.UsingsOrEmpty);
    }

    [Fact]
    public void Multiple_Usings_Preserve_Order()
    {
        var m = Parse("""
        #Использовать "Коллекции"
        #Использовать "Сотрудники"

        Функция Тест()
        КонецФункции
        """);
        Assert.Equal(new[] { "Коллекции", "Сотрудники" }, m.UsingsOrEmpty);
    }

    [Fact]
    public void No_Using_Means_Empty_List()
    {
        var m = Parse("Функция Тест() КонецФункции");
        Assert.Empty(m.UsingsOrEmpty);
    }
}
