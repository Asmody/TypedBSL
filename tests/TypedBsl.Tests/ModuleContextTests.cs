using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class ModuleContextTests
{
    private static (ModuleAst Module, PipelineResult Result) Run(
        string source,
        ModuleKind moduleKind = ModuleKind.Server)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        var result = CompilationPipeline.CreateDefault().Run(
            module, isStrict: true, moduleKind: moduleKind);
        return (result.FinalModule, result);
    }

    private static FuncDeclAst Func(ModuleAst m, string name)
        => m.Declarations.Single(f => f.Name == name);

    // ───────────── Парсинг директив ─────────────

    [Fact]
    public void Undecorated_Function_Gets_ModuleDefault_Server()
    {
        var (m, _) = Run("Процедура Тест() КонецПроцедуры");
        Assert.Equal(MethodContext.Server, Func(m, "Тест").Context);
    }

    [Fact]
    public void Undecorated_Function_Gets_ModuleDefault_Client()
    {
        var (m, _) = Run("Процедура Тест() КонецПроцедуры",
            moduleKind: ModuleKind.Client);
        Assert.Equal(MethodContext.Client, Func(m, "Тест").Context);
    }

    [Fact]
    public void AtClient_Directive_Is_Parsed()
    {
        var (m, _) = Run("&НаКлиенте\nПроцедура Тест() КонецПроцедуры");
        Assert.Equal(MethodContext.Client, Func(m, "Тест").Context);
    }

    [Fact]
    public void AtServer_Directive_Is_Parsed()
    {
        var (m, _) = Run("&НаСервере\nПроцедура Тест() КонецПроцедуры");
        Assert.Equal(MethodContext.Server, Func(m, "Тест").Context);
    }

    [Fact]
    public void AtServerNoContext_Directive_Is_Parsed()
    {
        var (m, _) = Run("&НаСервереБезКонтекста\nПроцедура Тест() КонецПроцедуры");
        Assert.Equal(MethodContext.ServerNoContext, Func(m, "Тест").Context);
    }

    [Fact]
    public void AtClientAtServerNoContext_Directive_Is_Parsed()
    {
        var (m, _) = Run("&НаКлиентеНаСервереБезКонтекста\nПроцедура Тест() КонецПроцедуры");
        Assert.Equal(MethodContext.ClientOnServerNoContext, Func(m, "Тест").Context);
    }

    [Fact]
    public void Explicit_Directive_Overrides_ModuleDefault()
    {
        var (m, _) = Run("&НаКлиенте\nПроцедура Тест() КонецПроцедуры",
            moduleKind: ModuleKind.Server);
        Assert.Equal(MethodContext.Client, Func(m, "Тест").Context);
    }

    [Fact]
    public void English_Directive_Is_Parsed()
    {
        var (m, _) = Run("&AtClient\nПроцедура Тест() КонецПроцедуры");
        Assert.Equal(MethodContext.Client, Func(m, "Тест").Context);
    }

    [Fact]
    public void Module_DefaultContext_Is_Set()
    {
        var (m, _) = Run("Процедура Тест() КонецПроцедуры",
            moduleKind: ModuleKind.Client);
        Assert.Equal(MethodContext.Client, m.DefaultContext);
    }

    // ───────────── Смешанный модуль ─────────────

    [Fact]
    public void Mixed_Module_Parses_All_Contexts()
    {
        var (m, _) = Run("""
        &НаКлиенте
        Процедура Клиентская() КонецПроцедуры

        &НаСервере
        Процедура Серверная() КонецПроцедуры

        &НаСервереБезКонтекста
        Процедура БезКонтекста() КонецПроцедуры

        Процедура БезДирективы() КонецПроцедуры
        """, moduleKind: ModuleKind.Server);

        Assert.Equal(MethodContext.Client, Func(m, "Клиентская").Context);
        Assert.Equal(MethodContext.Server, Func(m, "Серверная").Context);
        Assert.Equal(MethodContext.ServerNoContext, Func(m, "БезКонтекста").Context);
        Assert.Equal(MethodContext.Server, Func(m, "БезДирективы").Context);
    }
}
