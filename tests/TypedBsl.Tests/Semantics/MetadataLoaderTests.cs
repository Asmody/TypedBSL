using System.Xml.Linq;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Metadata;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class Semantic_MetadataLoaderTests
{
    [Fact]
    public void MapTypeElement_String()
    {
        var xml = XDocument.Parse("""
            <Type xmlns:v8="http://v8.1c.ru/8.1/data/core">
                <v8:Type>xs:string</v8:Type>
            </Type>
            """);
        var t = MetadataTypeMapper.MapTypeElement(xml.Root);
        Assert.Equal("String", t.ToString());
    }

    [Fact]
    public void MapTypeElement_CatalogRef()
    {
        var xml = XDocument.Parse("""
            <Type xmlns:v8="http://v8.1c.ru/8.1/data/core">
                <v8:Type>cfg:CatalogRef.Партнеры</v8:Type>
            </Type>
            """);
        var t = MetadataTypeMapper.MapTypeElement(xml.Root);
        Assert.IsType<NamedType>(t);
        Assert.Equal("СправочникСсылка.Партнеры", ((NamedType)t).QualifiedName);
    }

    [Fact]
    public void MapTypeElement_Multiple_ReturnsUnion()
    {
        var xml = XDocument.Parse("""
            <Type xmlns:v8="http://v8.1c.ru/8.1/data/core">
                <v8:Type>xs:string</v8:Type>
                <v8:Type>xs:decimal</v8:Type>
            </Type>
            """);
        var t = MetadataTypeMapper.MapTypeElement(xml.Root);
        Assert.IsType<UnionType>(t);
    }

    [Fact]
    public void Enrich_CatalogRef_AddsCustomAttributes()
    {
        var index = new MetadataIndex();
        index.Add(new MetadataEntity("Catalog", "Номенклатура",
            new[] { new MetadataAttribute("Артикул", TypedBsl.Compiler.Semantics.Types.Type.String) },
            Array.Empty<string>()));

        var wildcard = new PlatformType("СправочникСсылка.Номенклатура",
            new[] { new RecordField("Наименование", TypedBsl.Compiler.Semantics.Types.Type.String) },
            new Dictionary<string, FunctionType>(),
            HasUnknownFields: true);

        var enriched = index.Enrich("СправочникСсылка.Номенклатура", wildcard);
        Assert.NotNull(enriched);
        Assert.False(enriched!.HasUnknownFields);
        Assert.Contains(enriched.Fields, f => f.Name == "Наименование");  // wildcard
        Assert.Contains(enriched.Fields, f => f.Name == "Артикул");       // custom
    }

    [Fact]
    public void Enrich_Enum_AddsValuesAsFields()
    {
        var index = new MetadataIndex();
        index.Add(new MetadataEntity("Enum", "Статусы",
            Array.Empty<MetadataAttribute>(),
            new[] { "Активен", "Закрыт" }));

        var wildcard = new PlatformType("ПеречислениеМенеджер.Статусы",
            Array.Empty<RecordField>(),
            new Dictionary<string, FunctionType>(),
            HasUnknownFields: true);

        var enriched = index.Enrich("ПеречислениеМенеджер.Статусы", wildcard);
        Assert.NotNull(enriched);
        Assert.False(enriched!.HasUnknownFields);
        Assert.Contains(enriched.Fields, f => f.Name == "Активен");
        Assert.Contains(enriched.Fields, f => f.Name == "Закрыт");
    }
}
