using System.Text;
using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Codegen;
using TypedBsl.Compiler.Compilation;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class RegionTests
{
    private static string Compile(string source)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        var result = CompilationPipeline.CreateDefault()
            .Run(module, isStrict: false, sourceText: source);
        Assert.False(result.HasErrors, string.Join("; ", result.Diagnostics));
        return new BslCodeGenerator().Generate(
            result.FinalModule, comments: result.Comments).Code.Replace("\r\n", "\n");
    }

    [Fact]
    public void Region_RoundTrips()
    {
        var code = Compile("""
        #Область Утилиты

        Функция F(): Число
            Возврат 1;
        КонецФункции

        #КонецОбласти
        """);
        Assert.Contains("#Область Утилиты", code);
        Assert.Contains("#КонецОбласти", code);
    }

    [Fact]
    public void NestedRegions_Work()
    {
        var code = Compile("""
        #Область Внешняя

        #Область Внутренняя
        Функция F(): Число
            Возврат 1;
        КонецФункции
        #КонецОбласти

        #КонецОбласти
        """);
        Assert.Contains("#Область Внешняя", code);
        Assert.Contains("#Область Внутренняя", code);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(code, "#КонецОбласти").Count);
    }

    [Fact]
    public void Region_InFunctionBody_Works()
    {
        var code = Compile("""
        Процедура Тест()
            #Область Инициализация
            X: Число = 5;
            #КонецОбласти
        КонецПроцедуры
        """);
        Assert.Contains("#Область Инициализация", code);
    }

    [Fact]
    public void Region_Survives_Lowering()
    {
        // С лямбдой, чтобы lowering реально что-то делал
        var code = Compile("""
        #Область Обработка

        Процедура Тест()
            Items = [1, 2, 3];
            Items.ДляКаждого(x => Сообщить(x));
        КонецПроцедуры

        #КонецОбласти
        """);
        Assert.Contains("#Область Обработка", code);
        Assert.Contains("#КонецОбласти", code);
        Assert.Contains("__typedbsl_foreach_0", code);
    }
}
