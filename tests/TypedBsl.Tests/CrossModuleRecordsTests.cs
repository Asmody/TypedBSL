using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Codegen;
using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Compilation.Project;
using TypedBsl.Compiler.Semantics;
using Xunit;

public class CrossModuleRecordsTests
{
    private static ProjectContext MakeProject(
        (string Name, string Source, string[] Usings)[] modules,
        ModuleKind kind = ModuleKind.ServerCommon)
    {
        var ctx = new ProjectContext(isStrict: true, "/tmp/irrelevant");
        foreach (var m in modules)
        {
            var parse = new BslParserService().Parse(m.Source);
            Assert.True(parse.Success, string.Join("; ", parse.Errors));
            var ast = new AstBuilder().Build(parse.Tree) with { ModuleName = m.Name };
            ctx.AddModule(new ModuleInfo(m.Name, "/tmp/" + m.Name, kind, ast, m.Usings));
        }
        ctx.SetSymbols(ProjectSymbolTable.Build(ctx));
        return ctx;
    }

    private static IReadOnlyList<Diagnostic> AnalyzeModule(
        ProjectContext ctx, string moduleName, string dispatcher = null!)
    {
        var module = ctx.ByName[moduleName].Ast;
        var pipeline = CompilationPipeline.CreateDefault().Run(
            module, isStrict: true, project: ctx,
            dispatcherModuleName: dispatcher);
        return pipeline.Diagnostics;
    }

    private static string RunCode(
        ProjectContext ctx, string moduleName, string dispatcher = null!)
    {
        var module = ctx.ByName[moduleName].Ast;
        var pipeline = CompilationPipeline.CreateDefault().Run(
            module, isStrict: true, project: ctx,
            dispatcherModuleName: dispatcher);
        Assert.False(pipeline.HasErrors, string.Join("; ", pipeline.Diagnostics));
        return new BslCodeGenerator().Generate(
            pipeline.FinalModule,
            emitDirectives: false,
            dispatcherModuleName: dispatcher).Code;
    }

    // ───────────── Type checking ─────────────

    [Fact]
    public void NewExpr_CrossModuleRecord_Resolves()
    {
        var ctx = MakeProject(new[]
        {
            ("A", "Record Point(X: Число, Y: Число) Экспорт;", Array.Empty<string>()),
            ("B", """
            #Использовать "A"
            Процедура Тест()
                P = Новый Point(1, 2);
                N: Число = P.X + P.Y;
            КонецПроцедуры
            """, new[] { "A" }),
        });

        Assert.Empty(AnalyzeModule(ctx, "B"));
    }

    [Fact]
    public void NewExpr_CrossModuleRecord_Wrong_Field_Type_Is_Error()
    {
        var ctx = MakeProject(new[]
        {
            ("A", "Record Point(X: Число, Y: Число) Экспорт;", Array.Empty<string>()),
            ("B", """
            #Использовать "A"
            Процедура Тест()
                P = Новый Point(1, "два");
            КонецПроцедуры
            """, new[] { "A" }),
        });

        Assert.Contains(AnalyzeModule(ctx, "B"), d =>
            d.Severity == DiagnosticSeverity.Error && d.Message.Contains("Argument 2"));
    }

    [Fact]
    public void Var_Annotation_CrossModuleRecord()
    {
        var ctx = MakeProject(new[]
        {
            ("A", "Record Point(X: Число, Y: Число) Экспорт;", Array.Empty<string>()),
            ("B", """
            #Использовать "A"
            Процедура Тест()
                P: Point = Новый Point(1, 2);
                N: Число = P.X;
            КонецПроцедуры
            """, new[] { "A" }),
        });

        Assert.Empty(AnalyzeModule(ctx, "B"));
    }

    [Fact]
    public void NonExported_Record_Not_Visible()
    {
        var ctx = MakeProject(new[]
        {
            ("A", "Record Point(X: Число);", Array.Empty<string>()),  // без Экспорт
            ("B", """
            #Использовать "A"
            Процедура Тест()
                P = Новый Point(1);
            КонецПроцедуры
            """, new[] { "A" }),
        });

        // Не виден → Не Новый → NamedType("Point"), runtime fallback
        // Type checker не знает про record, ошибки нет
        Assert.DoesNotContain(AnalyzeModule(ctx, "B"),
            d => d.Message.Contains("Argument"));
    }

    [Fact]
    public void Without_Using_Record_Not_Resolved()
    {
        var ctx = MakeProject(new[]
        {
            ("A", "Record Point(X: Число) Экспорт;", Array.Empty<string>()),
            ("B", """
            Процедура Тест()
                P = Новый Point(1);
            КонецПроцедуры
            """, Array.Empty<string>()),
        });

        // Без #Использовать — Point не Record, NamedType("Point"), код эмитится как Новый Point(...)
        var diags = AnalyzeModule(ctx, "B");
        // Проверки аргументов нет, но и ошибки нет
        Assert.DoesNotContain(diags, d => d.Message.Contains("Argument"));
    }

    [Fact]
    public void MethodCall_CrossModuleRecord_CheckedAndGeneratesQualifiedCall()
    {
        var ctx = MakeProject(new[]
        {
            ("A", """
            Record Point(X: Число, Y: Число) Экспорт {
                Функция Sum(): Число
                    Возврат this.X + this.Y;
                КонецФункции
            }
            """, Array.Empty<string>()),
            ("B", """
            #Использовать "A"
            Функция Тест(): Число
                P = Новый Point(1, 2);
                Возврат P.Sum();
            КонецФункции
            """, new[] { "A" }),
        });

        Assert.Empty(AnalyzeModule(ctx, "B"));
        var code = RunCode(ctx, "B");
        // Cross-module вызов метода — через A.__typedbsl_record_Point_Sum
        Assert.Contains("A.__typedbsl_record_Point(1, 2)", code);
        Assert.Contains("A.__typedbsl_record_Point_Sum(P)", code);
    }

    [Fact]
    public void EtoTipZnch_CrossModuleIdentifier_Resolves_To_Qualified_Literal()
    {
        var ctx = MakeProject(new[]
        {
            ("A", "Record Point(X: Число) Экспорт;", Array.Empty<string>()),
            ("B", """
            #Использовать "A"
            Функция Тест(): Булево
                P = Новый Point(1);
                Возврат ЭтоТипЗнч(P, Point);
            КонецФункции
            """, new[] { "A" }),
        });

        Assert.Empty(AnalyzeModule(ctx, "B"));
        var code = RunCode(ctx, "B");
        Assert.Contains("__typedbsl_eto_tip_znch(P, \"A.Point\")", code);
    }

    [Fact]
    public void LocalRecord_InB_Still_ShortName()
    {
        var ctx = MakeProject(new[]
        {
            ("B", """
            Record Point(X: Число) Экспорт;

            Процедура Тест()
                P = Новый Point(1);
                N: Число = P.X;
            КонецПроцедуры
            """, Array.Empty<string>()),
        });

        Assert.Empty(AnalyzeModule(ctx, "B"));
        var code = RunCode(ctx, "B");
        Assert.Contains("__typedbsl_record_Point(1)", code);
        Assert.DoesNotContain("B.__typedbsl_record_Point", code);
    }
}