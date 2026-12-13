using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Compilation.Project;
using TypedBsl.Compiler.Semantics;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class ProjectLoadTests
{
    // Временная директория, чистится после теста
    private sealed class TempProject : IDisposable
    {
        public string Root { get; }
        public TempProject()
        {
            Root = Path.Combine(Path.GetTempPath(), "typedbsl-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }
        public string Write(string relativePath, string content)
        {
            var full = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
            return full;
        }
        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); } catch { }
        }
    }

    private static ProjectContext Load(TempProject p, bool strict = false)
    {
        var ctx = new ProjectContext(strict, p.Root);
        var result = new LoadProjectPass().Run(ctx);
        return ctx;
    }

    [Fact]
    public void Loads_Single_Module()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "kind": "server-common", "name": "A" }
        ] }
        """);
        p.Write("A.tbsl", """
        Функция Test(): Число Экспорт
            Возврат 42;
        КонецФункции
        """);

        var ctx = Load(p);
        Assert.Single(ctx.Modules);
        Assert.Equal("A", ctx.Modules[0].Name);
        Assert.Equal(ModuleKind.ServerCommon, ctx.Modules[0].Kind);
    }

    [Fact]
    public void Missing_File_Is_Error()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "Nope.tbsl", "name": "Nope" }
        ] }
        """);

        var ctx = new ProjectContext(false, p.Root);
        var result = new LoadProjectPass().Run(ctx);
        Assert.Contains(result.Diagnostics, d =>
            d.Severity == DiagnosticSeverity.Error && d.Message.Contains("not found"));
        Assert.Empty(ctx.Modules);
    }

    [Fact]
    public void Missing_Name_Is_Error()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl" }
        ] }
        """);
        p.Write("A.tbsl", "Функция T() КонецФункции");

        var ctx = new ProjectContext(false, p.Root);
        var result = new LoadProjectPass().Run(ctx);
        Assert.Contains(result.Diagnostics, d =>
            d.Message.Contains("Module name not defined"));
    }

    [Fact]
    public void Control_Comment_Provides_Name_And_Kind()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl" }
        ] }
        """);
        p.Write("A.tbsl", """
        // typedbsl --module-type=client-common --module-name=Клиент
        Функция T(): Число Экспорт
            Возврат 1;
        КонецФункции
        """);

        var ctx = Load(p);
        Assert.Single(ctx.Modules);
        Assert.Equal("Клиент", ctx.Modules[0].Name);
        Assert.Equal(ModuleKind.ClientCommon, ctx.Modules[0].Kind);
    }

    [Fact]
    public void Duplicate_Module_Name_Is_Error()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "X" },
            { "file": "B.tbsl", "name": "X" }
        ] }
        """);
        p.Write("A.tbsl", "Функция T() КонецФункции");
        p.Write("B.tbsl", "Функция U() КонецФункции");

        var ctx = new ProjectContext(false, p.Root);
        var result = new LoadProjectPass().Run(ctx);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("Duplicate module name"));
        Assert.Single(ctx.Modules);  // только первый прошёл
    }

    [Fact]
    public void Usings_Captured_From_Parser()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "A" },
            { "file": "B.tbsl", "name": "B" }
        ] }
        """);
        p.Write("A.tbsl", "Функция T() КонецФункции");
        p.Write("B.tbsl", """
        #Использовать "A"
        Функция U() КонецФункции
        """);

        var ctx = Load(p);
        var b = ctx.ByName["B"];
        Assert.Equal(new[] { "A" }, b.Usings);
    }

    // ───────────── ValidateImportsPass ─────────────

    [Fact]
    public void Missing_Using_Is_Error()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "A" }
        ] }
        """);
        p.Write("A.tbsl", """
        #Использовать "Nope"
        Функция T() КонецФункции
        """);

        var ctx = Load(p);
        var result = new ValidateImportsPass().Run(ctx);
        Assert.Contains(result.Diagnostics, d =>
            d.Message.Contains("uses 'Nope'"));
    }

    [Fact]
    public void Circular_Dependency_Is_Error()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "A" },
            { "file": "B.tbsl", "name": "B" }
        ] }
        """);
        p.Write("A.tbsl", """
        #Использовать "B"
        Функция T() КонецФункции
        """);
        p.Write("B.tbsl", """
        #Использовать "A"
        Функция U() КонецФункции
        """);

        var ctx = Load(p);
        var result = new ValidateImportsPass().Run(ctx);
        Assert.Contains(result.Diagnostics, d =>
            d.Severity == DiagnosticSeverity.Error &&
            d.Message.Contains("Circular dependency"));
    }

    // ───────────── ProjectSymbolTable ─────────────

    [Fact]
    public void Symbols_Contain_Only_Exported_Functions()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "A" }
        ] }
        """);
        p.Write("A.tbsl", """
        Функция Публичная(X: Число): Число Экспорт
            Возврат X * 2;
        КонецФункции

        Функция Внутренняя(X: Число): Число
            Возврат X + 1;
        КонецФункции
        """);

        var ctx = Load(p);
        new BuildProjectSymbolsPass().Run(ctx);

        Assert.NotNull(ctx.Symbols);
        Assert.NotNull(ctx.Symbols!.ResolveQualified("A", "Публичная"));
        Assert.Null(ctx.Symbols.ResolveQualified("A", "Внутренняя"));
    }

    [Fact]
    public void Symbols_Have_Correct_FunctionType()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "A" }
        ] }
        """);
        p.Write("A.tbsl", """
        Функция Удвоить(X: Число): Число Экспорт
            Возврат X * 2;
        КонецФункции
        """);

        var ctx = Load(p);
        new BuildProjectSymbolsPass().Run(ctx);

        var t = ctx.Symbols!.ResolveQualified("A", "Удвоить");
        var ft = Assert.IsType<TypedBsl.Compiler.Semantics.Types.FunctionType>(t);
        Assert.Single(ft.Parameters);
        Assert.Equal(TypedBsl.Compiler.Semantics.Types.Type.Number, ft.Parameters[0]);
        Assert.Equal(TypedBsl.Compiler.Semantics.Types.Type.Number, ft.Return);
    }

    [Fact]
    public void ResolveUnqualified_Uses_Imports()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "A" },
            { "file": "B.tbsl", "name": "B" }
        ] }
        """);
        p.Write("A.tbsl", """
        Функция F(): Число Экспорт
            Возврат 1;
        КонецФункции
        """);
        p.Write("B.tbsl", """
        #Использовать "A"
        Функция G(): Число Экспорт
            Возврат 2;
        КонецФункции
        """);

        var ctx = Load(p);
        new BuildProjectSymbolsPass().Run(ctx);

        var r = ctx.Symbols!.ResolveUnqualified("B", new[] { "A" }, "F");
        Assert.IsType<NameResolution.Resolved>(r);
        Assert.Equal("A", ((NameResolution.Resolved)r).Module);
    }

    [Fact]
    public void ResolveUnqualified_Local_Wins_Over_Import()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "A" },
            { "file": "B.tbsl", "name": "B" }
        ] }
        """);
        p.Write("A.tbsl", """
        Функция F(): Число Экспорт
            Возврат 1;
        КонецФункции
        """);
        p.Write("B.tbsl", """
        #Использовать "A"
        Функция F(): Число Экспорт
            Возврат 99;
        КонецФункции
        """);

        var ctx = Load(p);
        new BuildProjectSymbolsPass().Run(ctx);

        var r = ctx.Symbols!.ResolveUnqualified("B", new[] { "A" }, "F");
        var resolved = Assert.IsType<NameResolution.Resolved>(r);
        Assert.Equal("B", resolved.Module);
    }

    [Fact]
    public void Ambiguous_Import_Is_Detected()
    {
        using var p = new TempProject();
        p.Write("typedbsl.json", """
        { "version": 1, "modules": [
            { "file": "A.tbsl", "name": "A" },
            { "file": "B.tbsl", "name": "B" },
            { "file": "C.tbsl", "name": "C" }
        ] }
        """);
        p.Write("A.tbsl", "Функция F(): Число Экспорт Возврат 1; КонецФункции");
        p.Write("B.tbsl", "Функция F(): Число Экспорт Возврат 2; КонецФункции");
        p.Write("C.tbsl", """
        #Использовать "A"
        #Использовать "B"
        Функция G() КонецФункции
        """);

        var ctx = Load(p);
        new BuildProjectSymbolsPass().Run(ctx);

        var r = ctx.Symbols!.ResolveUnqualified("C", new[] { "A", "B" }, "F");
        Assert.IsType<NameResolution.Ambiguous>(r);
    }
}
