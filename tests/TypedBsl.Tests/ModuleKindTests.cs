using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Codegen;
using TypedBsl.Compiler.Compilation;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class ModuleKindTests
{
    private static CodegenResult RunCode(
        string source,
        ModuleKind moduleKind,
        bool strict = true)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        var pipeline = CompilationPipeline.CreateDefault()
            .Run(module, isStrict: strict, moduleKind: moduleKind);
        if (pipeline.HasErrors)
            return new CodegenResult("", pipeline.Diagnostics);
        var cg = new BslCodeGenerator().Generate(
            pipeline.FinalModule, emitDirectives: moduleKind.EmitsDirectives());
        return new CodegenResult(cg.Code, pipeline.Diagnostics.Concat(cg.Diagnostics).ToList());
    }

    private static string N(string s) => s.Replace("\r\n", "\n");

    [Fact]
    public void ServerCommon_NoDirectives()
    {
        var r = RunCode("""
        Функция Тест(): Массив
            Возврат [1, 2, 3];
        КонецФункции
        """, ModuleKind.ServerCommon);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.DoesNotContain("&НаСервере", r.Code);
        Assert.DoesNotContain("&НаКлиенте", r.Code);
        Assert.Contains("Функция Тест()", r.Code);
    }

    [Fact]
    public void ServerCommon_Forbids_Client_Context()
    {
        var diags = CompilationPipeline.CreateDefault()
            .Run(
                new AstBuilder().Build(
                    new BslParserService().Parse("""
                    &НаКлиенте
                    Процедура Клиент() КонецПроцедуры
                    """).Tree),
                isStrict: true, moduleKind: ModuleKind.ServerCommon)
            .Diagnostics;

        Assert.Contains(diags, d =>
            d.Message.Contains("недопустим в серверном общем модуле"));
    }

    [Fact]
    public void ClientCommon_NoDirectives()
    {
        var r = RunCode("""
        Функция Тест(): Массив
            Возврат [1, 2, 3];
        КонецФункции
        """, ModuleKind.ClientCommon);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.DoesNotContain("&НаКлиенте", r.Code);
        Assert.DoesNotContain("&НаСервере", r.Code);
    }

    [Fact]
    public void ClientCommon_Forbids_Server_Context()
    {
        var diags = CompilationPipeline.CreateDefault()
            .Run(
                new AstBuilder().Build(
                    new BslParserService().Parse("""
                    &НаСервере
                    Процедура Сервер() КонецПроцедуры
                    """).Tree),
                isStrict: true, moduleKind: ModuleKind.ClientCommon)
            .Diagnostics;

        Assert.Contains(diags, d =>
            d.Message.Contains("недопустим в клиентском общем модуле"));
    }

    [Fact]
    public void ClientCommon_Allows_Client_Context()
    {
        var r = RunCode("""
        &НаКлиенте
        Функция Тест(): Число
            Возврат 42;
        КонецФункции
        """, ModuleKind.ClientCommon);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        // Директива не эмитится, но функция остаётся
        Assert.Contains("Функция Тест()", r.Code);
        Assert.DoesNotContain("&НаКлиенте", r.Code);
    }

    [Fact]
    public void ServerCommon_Intrinsic_Helper_No_Directive()
    {
        var r = RunCode("""
        Функция Тест(): Массив
            Возврат Преобразовать([1, 2, 3], x => x * 2);
        КонецФункции
        """, ModuleKind.ServerCommon);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Функция __typedbsl_map_0", r.Code);
        Assert.DoesNotContain("&НаСервере\nФункция __typedbsl_map_0", N(r.Code));
        Assert.DoesNotContain("&НаКлиенте", r.Code);
    }

    [Fact]
    public void NonContext_Directives_Still_Emitted_In_ServerCommon()
    {
        // &Перед — аннотация, не директива контекста. Она валидна и должна
        // эмититься даже в общем модуле.
        var r = RunCode("""
        &Перед("Метод")
        Процедура Тест() КонецПроцедуры
        """, ModuleKind.ServerCommon);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("&Перед(\"Метод\")", r.Code);
        Assert.DoesNotContain("&НаСервере", r.Code);
    }
}
