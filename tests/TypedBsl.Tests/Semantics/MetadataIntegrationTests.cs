using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation.Project;
using TypedBsl.Compiler.Semantics;
using Xunit;

namespace TypedBsl.Tests.Semantics;

public class MetadataIntegrationTests
{
    private const string ConfigXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <MetaDataObject xmlns="http://v8.1c.ru/8.3/MDClasses" version="2.18">
            <Configuration uuid="00000000-0000-0000-0000-000000000000">
                <Properties><Name>Test</Name></Properties>
                <ChildObjects/>
            </Configuration>
        </MetaDataObject>
        """;

    private const string CatalogNomenclatureXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <MetaDataObject xmlns="http://v8.1c.ru/8.3/MDClasses"
                        xmlns:v8="http://v8.1c.ru/8.1/data/core" version="2.18">
            <Catalog uuid="11111111-1111-1111-1111-111111111111">
                <Properties><Name>Номенклатура</Name></Properties>
                <ChildObjects>
                    <Attribute uuid="22222222-2222-2222-2222-222222222222">
                        <Properties>
                            <Name>Артикул</Name>
                            <Type><v8:Type>xs:string</v8:Type></Type>
                        </Properties>
                    </Attribute>
                    <Attribute uuid="33333333-3333-3333-3333-333333333333">
                        <Properties>
                            <Name>Цена</Name>
                            <Type><v8:Type>xs:decimal</v8:Type></Type>
                        </Properties>
                    </Attribute>
                </ChildObjects>
            </Catalog>
        </MetaDataObject>
        """;

    private const string CatalogPartnersXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <MetaDataObject xmlns="http://v8.1c.ru/8.3/MDClasses"
                        xmlns:v8="http://v8.1c.ru/8.1/data/core" version="2.18">
            <Catalog uuid="44444444-4444-4444-4444-444444444444">
                <Properties><Name>Партнеры</Name></Properties>
                <ChildObjects>
                    <Attribute uuid="55555555-5555-5555-5555-555555555555">
                        <Properties>
                            <Name>ИНН</Name>
                            <Type><v8:Type>xs:string</v8:Type></Type>
                        </Properties>
                    </Attribute>
                </ChildObjects>
            </Catalog>
        </MetaDataObject>
        """;

    private const string DocumentOrderXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <MetaDataObject xmlns="http://v8.1c.ru/8.3/MDClasses"
                        xmlns:v8="http://v8.1c.ru/8.1/data/core" version="2.18">
            <Document uuid="66666666-6666-6666-6666-666666666666">
                <Properties><Name>ЗаказКлиента</Name></Properties>
                <ChildObjects>
                    <Attribute uuid="77777777-7777-7777-7777-777777777777">
                        <Properties>
                            <Name>Партнер</Name>
                            <Type><v8:Type>cfg:CatalogRef.Партнеры</v8:Type></Type>
                        </Properties>
                    </Attribute>
                    <Attribute uuid="88888888-8888-8888-8888-888888888888">
                        <Properties>
                            <Name>Сумма</Name>
                            <Type><v8:Type>xs:decimal</v8:Type></Type>
                        </Properties>
                    </Attribute>
                </ChildObjects>
            </Document>
        </MetaDataObject>
        """;

    private const string EnumStatusesXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <MetaDataObject xmlns="http://v8.1c.ru/8.3/MDClasses" version="2.18">
            <Enum uuid="99999999-9999-9999-9999-999999999999">
                <Properties><Name>СтатусыЗаказовКлиентов</Name></Properties>
                <ChildObjects>
                    <EnumValue uuid="aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa">
                        <Properties><Name>Активен</Name></Properties>
                    </EnumValue>
                    <EnumValue uuid="bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb">
                        <Properties><Name>Закрыт</Name></Properties>
                    </EnumValue>
                </ChildObjects>
            </Enum>
        </MetaDataObject>
        """;

    private static string CreateProject(bool withMetadata)
    {
        var dir = Path.Combine(Path.GetTempPath(), "mdtest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        if (withMetadata)
        {
            File.WriteAllText(Path.Combine(dir, "Configuration.xml"), ConfigXml);
            WriteFile(dir, "Catalogs/Номенклатура.xml", CatalogNomenclatureXml);
            WriteFile(dir, "Catalogs/Партнеры.xml", CatalogPartnersXml);
            WriteFile(dir, "Documents/ЗаказКлиента.xml", DocumentOrderXml);
            WriteFile(dir, "Enums/СтатусыЗаказовКлиентов.xml", EnumStatusesXml);
        }
        return dir;
    }

    private static void WriteFile(string root, string relPath, string content)
    {
        var full = Path.Combine(root, relPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }

    private static IReadOnlyList<Diagnostic> AnalyzeWithMetadata(
        string source, bool withMetadata)
    {
        var dir = CreateProject(withMetadata);
        try
        {
            var parse = new BslParserService().Parse(source);
            Assert.True(parse.Success, string.Join("; ", parse.Errors));
            var module = new AstBuilder().Build(parse.Tree);

            var ctx = new ProjectContext(isStrict: true, dir);
            new LoadMetadataPass().Run(ctx);

            var analyzer = new SemanticAnalyzer(strict: true, projectContext: ctx);
            return analyzer.Analyze(module);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    // ───────────── С metadata ─────────────

    [Fact]
    public void CatalogRef_CustomAttribute_Available()
    {
        var diags = AnalyzeWithMetadata("""
        Функция F(X: СправочникСсылка.Номенклатура): Строка
            Возврат X.Артикул;
        КонецФункции
        """, withMetadata: true);
        Assert.Empty(diags);
    }

    [Fact]
    public void CatalogRef_StandardAndCustom_BothWork()
    {
        var diags = AnalyzeWithMetadata("""
        Функция F(X: СправочникСсылка.Номенклатура): Строка
            Y = X.Наименование;
            Z = X.Артикул;
            Возврат Y + Z;
        КонецФункции
        """, withMetadata: true);
        Assert.Empty(diags);
    }

    [Fact]
    public void CatalogRef_CustomAttribute_TypeChecked()
    {
        // Цена: Число, Артикул: Строка. Присваивание Артикул в Number — Error.
        var diags = AnalyzeWithMetadata("""
        Функция F(X: СправочникСсылка.Номенклатура): Число
            Возврат X.Артикул;
        КонецФункции
        """, withMetadata: true);
        Assert.Contains(diags, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void CatalogRef_Typo_IsError()
    {
        // HasUnknownFields = false после обогащения → нет такого поля = Error.
        var diags = AnalyzeWithMetadata("""
        Функция F(X: СправочникСсылка.Номенклатура): Строка
            Возврат X.НетуТакого;
        КонецФункции
        """, withMetadata: true);
        Assert.Contains(diags, d =>
            d.Severity == DiagnosticSeverity.Error &&
            d.Message.Contains("НетуТакого"));
    }

    [Fact]
    public void DocumentRef_CustomAttribute_WithRefType()
    {
        // Партнер: СправочникСсылка.Партнеры. Поле через цепочку.
        var diags = AnalyzeWithMetadata("""
        Функция F(D: ДокументСсылка.ЗаказКлиента): Строка
            Возврат D.Партнер.ИНН;
        КонецФункции
        """, withMetadata: true);
        Assert.Empty(diags);
    }

    [Fact]
    public void Enum_ValueAvailable()
    {
        // Перечисления.СтатусыЗаказовКлиентов.Активен → ПеречислениеСсылка.X
        var diags = AnalyzeWithMetadata("""
        Функция F(S: ПеречислениеСсылка.СтатусыЗаказовКлиентов): Булево
            Возврат S = Перечисления.СтатусыЗаказовКлиентов.Активен;
        КонецФункции
        """, withMetadata: true);
        Assert.Empty(diags);
    }

    [Fact]
    public void Enum_UnknownValue_IsError()
    {
        var diags = AnalyzeWithMetadata("""
        Функция F(): ПеречислениеСсылка.СтатусыЗаказовКлиентов
            Возврат Перечисления.СтатусыЗаказовКлиентов.НетуТакого;
        КонецФункции
        """, withMetadata: true);
        Assert.Contains(diags, d =>
            d.Severity == DiagnosticSeverity.Error &&
            d.Message.Contains("НетуТакого"));
    }

    // ───────────── Без metadata (wildcard) ─────────────

    [Fact]
    public void Without_Metadata_CustomAttribute_IsUnknown()
    {
        // HasUnknownFields = true → любое поле OK.
        var diags = AnalyzeWithMetadata("""
        Функция F(X: СправочникСсылка.Номенклатура): Строка
            Возврат X.Артикул;
        КонецФункции
        """, withMetadata: false);
        Assert.Empty(diags);
    }

    [Fact]
    public void Without_Metadata_Typo_NoError()
    {
        var diags = AnalyzeWithMetadata("""
        Функция F(X: СправочникСсылка.Номенклатура): Строка
            Возврат X.Что-Угодно;
        КонецФункции
        """, withMetadata: false);
        Assert.Empty(diags);
    }

    [Fact]
    public void Without_Metadata_StandardFields_StillWork()
    {
        var diags = AnalyzeWithMetadata("""
        Функция F(X: СправочникСсылка.Номенклатура): Строка
            Возврат X.Наименование;
        КонецФункции
        """, withMetadata: false);
        Assert.Empty(diags);
    }
}