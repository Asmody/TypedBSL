using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Codegen;
using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Semantics;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class RecordExportTests
{
    private static CodegenResult RunCode(
        string source, string? moduleName = null, bool strict = true)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        if (moduleName is not null)
            module = module with { ModuleName = moduleName };
        var pipeline = CompilationPipeline.CreateDefault().Run(module, isStrict: strict);
        if (pipeline.HasErrors)
            return new CodegenResult("", pipeline.Diagnostics);
        var cg = new BslCodeGenerator().Generate(pipeline.FinalModule);
        return new CodegenResult(cg.Code,
            pipeline.Diagnostics.Concat(cg.Diagnostics).ToList());
    }

    private static string N(string s) => s.Replace("\r\n", "\n");

    // ───────────── Parsing ─────────────

    [Fact]
    public void Record_Without_Export_Parses()
    {
        var m = new AstBuilder().Build(
            new BslParserService().Parse("Record Point(X: Число);").Tree);
        Assert.False(m.RecordsOrEmpty[0].IsExport);
    }

    [Fact]
    public void Record_With_Export_Parses()
    {
        var m = new AstBuilder().Build(
            new BslParserService().Parse("Record Point(X: Число) Экспорт;").Tree);
        Assert.True(m.RecordsOrEmpty[0].IsExport);
    }

    [Fact]
    public void Record_With_Export_And_Methods_Parses()
    {
        var m = new AstBuilder().Build(
            new BslParserService().Parse("""
            Record Point(X: Число) Экспорт
                Функция Get(): Число
                    Возврат this.X;
                КонецФункции
            КонецРекорда
            """).Tree);
        var rec = m.RecordsOrEmpty[0];
        Assert.True(rec.IsExport);
        Assert.Single(rec.MethodsOrEmpty);
    }

    // ───────────── Codegen: Экспорт ─────────────

    [Fact]
    public void Exported_Record_Helper_Has_Export()
    {
        var r = RunCode("""
        Record Point(X: Число, Y: Число) Экспорт;

        Процедура Тест()
            P = Новый Point(1, 2);
        КонецПроцедуры
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Функция __typedbsl_record_Point(X, Y) Экспорт", r.Code);
    }

    [Fact]
    public void NonExported_Record_Helper_Has_No_Export()
    {
        var r = RunCode("""
        Record Point(X: Число, Y: Число);

        Процедура Тест()
            P = Новый Point(1, 2);
        КонецПроцедуры
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Функция __typedbsl_record_Point(X, Y)", N(r.Code));
        Assert.DoesNotContain("__typedbsl_record_Point(X, Y) Экспорт", r.Code);
    }

    [Fact]
    public void Exported_Record_Methods_Inherit_Export()
    {
        var r = RunCode("""
        Record Point(X: Число, Y: Число) Экспорт
            Функция Sum(): Число
                Возврат this.X + this.Y;
            КонецФункции
        КонецРекорда

        Процедура Тест()
            P = Новый Point(1, 2);
            N = P.Sum();
        КонецПроцедуры
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Функция __typedbsl_record_Point_Sum(__this) Экспорт", r.Code);
    }

    [Fact]
    public void NonExported_Record_Methods_Have_No_Export()
    {
        var r = RunCode("""
        Record Point(X: Число, Y: Число)
            Функция Sum(): Число
                Возврат this.X + this.Y;
            КонецФункции
        КонецРекорда

        Процедура Тест()
            P = Новый Point(1, 2);
            N = P.Sum();
        КонецПроцедуры
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.DoesNotContain("__typedbsl_record_Point_Sum(__this) Экспорт", r.Code);
    }

    // ───────────── Marker: qualified ─────────────

    [Fact]
    public void Marker_Short_When_No_ModuleName()
    {
        var r = RunCode("""
        Record Point(X: Число);
        Процедура Тест()
            P = Новый Point(1);
        КонецПроцедуры
        """, moduleName: null);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("\"__typedbsl_type, X\", \"Point\", X", r.Code);
    }

    [Fact]
    public void Marker_Qualified_When_ModuleName_Set()
    {
        var r = RunCode("""
        Record Point(X: Число);
        Процедура Тест()
            P = Новый Point(1);
        КонецПроцедуры
        """, moduleName: "A");
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("\"__typedbsl_type, X\", \"A.Point\", X", r.Code);
    }

    [Fact]
    public void EtoTipZnch_Identifier_Uses_Qualified_Marker()
    {
        var r = RunCode("""
        Record Point(X: Число);

        &НаСервере
        Функция Тест(): Булево
            P = Новый Point(1);
            Возврат ЭтоТипЗнч(P, Point);
        КонецФункции
        """, moduleName: "A");
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        // Identifier "Point" развернулся в qualified литерал
        Assert.Contains("__typedbsl_eto_tip_znch(P, \"A.Point\")", r.Code);
    }

    // ───────────── Nominal identity per module ─────────────

    [Fact]
    public void Same_Record_In_Different_Modules_Not_Compatible()
    {
        // В одном модуле два record'а с одинаковыми полями уже несовместимы.
        // С qualified именами это правило сохраняется для cross-module.
        // Здесь проверяем только, что два record'а в одном модуле — разные типы.
        var parse = new BslParserService().Parse("""
        Record Point(X: Число);
        Record Coord(X: Число);

        Функция F(P: Point) КонецФункции

        Процедура Тест()
            C = Новый Coord(1);
            F(C);
        КонецПроцедуры
        """);
        Assert.True(parse.Success);
        var module = new AstBuilder().Build(parse.Tree) with { ModuleName = "A" };
        var result = CompilationPipeline.CreateDefault().Run(module, isStrict: true);
        Assert.Contains(result.Diagnostics,
            d => d.Severity == DiagnosticSeverity.Error);
    }

    // ───────────── Regression: single-file ─────────────

    [Fact]
    public void SingleFile_Without_ModuleName_Still_Works()
    {
        var r = RunCode("""
        Record Point(X: Число, Y: Число);

        Функция F(P: Point): Число
            Возврат P.X;
        КонецФункции

        Процедура Тест()
            P = Новый Point(1, 2);
            N: Число = F(P);
        КонецПроцедуры
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("__typedbsl_record_Point(1, 2)", r.Code);
    }
}
