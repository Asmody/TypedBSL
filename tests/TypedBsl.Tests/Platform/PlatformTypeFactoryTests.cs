using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Platform;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class PlatformTypeFactoryTests
{
    // ───────────── IsManagerRoot ─────────────

    [Theory]
    [InlineData("Справочники", true)]
    [InlineData("справочники", true)]
    [InlineData("Документы", true)]
    [InlineData("Перечисления", true)]
    [InlineData("РегистрыСведений", true)]
    [InlineData("РегистрыНакопления", true)]
    [InlineData("ПланыСчетов", true)]
    [InlineData("БизнесПроцессы", true)]
    [InlineData("Задачи", true)]
    [InlineData("Массив", false)]
    [InlineData("Структура", false)]
    [InlineData("X", false)]
    public void IsManagerRoot(string name, bool expected)
        => Assert.Equal(expected, PlatformTypeFactory.IsManagerRoot(name));

    // ───────────── ResolveManager ─────────────

    [Fact]
    public void ResolveManager_Справочники_ReturnsCatalogManager()
    {
        var rt = PlatformTypeFactory.ResolveManager("Справочники", "Номенклатура");
        Assert.NotNull(rt);
        Assert.Equal("СправочникМенеджер.Номенклатура", rt!.Name);
        Assert.NotNull(rt.GetMethod("НайтиПоКоду"));
        Assert.NotNull(rt.GetMethod("СоздатьЭлемент"));
        Assert.NotNull(rt.GetMethod("Выбрать"));
        Assert.True(rt.HasUnknownFields);
    }

    [Fact]
    public void ResolveManager_Документы_ReturnsDocumentManager()
    {
        var rt = PlatformTypeFactory.ResolveManager("Документы", "Заказ");
        Assert.NotNull(rt);
        Assert.Equal("ДокументМенеджер.Заказ", rt!.Name);
        Assert.NotNull(rt.GetMethod("НайтиПоНомеру"));
        Assert.NotNull(rt.GetMethod("СоздатьДокумент"));
    }

    [Fact]
    public void ResolveManager_Перечисления_ReturnsEmptyPlatform()
    {
        var rt = PlatformTypeFactory.ResolveManager("Перечисления", "Статусы");
        Assert.NotNull(rt);
        Assert.Equal("ПеречислениеМенеджер.Статусы", rt!.Name);
        Assert.True(rt.HasUnknownFields);
        // Значения перечисления (Перечисления.Статусы.Активен) — из metadata (P2-12).
    }

    [Fact]
    public void ResolveManager_Caches_SameInstance()
    {
        var a = PlatformTypeFactory.ResolveManager("Справочники", "Номенклатура");
        var b = PlatformTypeFactory.ResolveManager("Справочники", "Номенклатура");
        Assert.Same(a, b);
    }

    [Fact]
    public void ResolveManager_DifferentNames_DifferentInstances()
    {
        var a = PlatformTypeFactory.ResolveManager("Справочники", "Номенклатура");
        var b = PlatformTypeFactory.ResolveManager("Справочники", "Сотрудники");
        Assert.NotSame(a, b);
    }

    // ───────────── ResolvePlatformType ─────────────

    [Fact]
    public void ResolvePlatformType_СправочникСсылка_ReturnsRecordWithStandardFields()
    {
        var rt = PlatformTypeFactory.ResolvePlatformType("СправочникСсылка.Номенклатура");
        Assert.NotNull(rt);
        Assert.Equal("СправочникСсылка.Номенклатура", rt!.Name);
        Assert.NotNull(rt.GetField("Наименование"));
        Assert.NotNull(rt.GetField("Код"));
        Assert.NotNull(rt.GetField("Родитель"));
        Assert.NotNull(rt.GetField("ЭтоГруппа"));
        Assert.Equal(TypedBsl.Compiler.Semantics.Types.Type.String, rt.GetField("Наименование")!.Type);
        Assert.True(rt.HasUnknownFields);
    }

    [Fact]
    public void ResolvePlatformType_ДокументСсылка_ReturnsRecord()
    {
        var rt = PlatformTypeFactory.ResolvePlatformType("ДокументСсылка.Заказ");
        Assert.NotNull(rt);
        Assert.Equal("ДокументСсылка.Заказ", rt!.Name);
        Assert.NotNull(rt.GetField("Дата"));
        Assert.NotNull(rt.GetField("Номер"));
        Assert.NotNull(rt.GetField("Проведен"));
    }

    [Fact]
    public void ResolvePlatformType_НеизвестныйPrefix_ReturnsNull()
    {
        Assert.Null(PlatformTypeFactory.ResolvePlatformType("Массив.Число"));
        Assert.Null(PlatformTypeFactory.ResolvePlatformType("НеизвестныйТип.X"));
        Assert.Null(PlatformTypeFactory.ResolvePlatformType("БезТочки"));
    }

    [Fact]
    public void ResolvePlatformType_Caches()
    {
        var a = PlatformTypeFactory.ResolvePlatformType("СправочникСсылка.Номенклатура");
        var b = PlatformTypeFactory.ResolvePlatformType("СправочникСсылка.Номенклатура");
        Assert.Same(a, b);
    }

    // ───────────── ElementTypeOfManager ─────────────

    [Fact]
    public void ElementTypeOfManager_Справочник_ReturnsСправочникСсылка()
    {
        var t = PlatformTypeFactory.ElementTypeOfManager("СправочникМенеджер.Номенклатура");
        Assert.NotNull(t);
        var rt = Assert.IsType<PlatformType>(t);
        Assert.Equal("СправочникСсылка.Номенклатура", rt.Name);
    }

    [Fact]
    public void ElementTypeOfManager_Документ_ReturnsДокументСсылка()
    {
        var t = PlatformTypeFactory.ElementTypeOfManager("ДокументМенеджер.Заказ");
        Assert.NotNull(t);
        var rt = Assert.IsType<PlatformType>(t);
        Assert.Equal("ДокументСсылка.Заказ", rt.Name);
    }

    [Fact]
    public void ElementTypeOfManager_NonManager_ReturnsNull()
    {
        Assert.Null(PlatformTypeFactory.ElementTypeOfManager("СправочникСсылка.Номенклатура"));
        Assert.Null(PlatformTypeFactory.ElementTypeOfManager("ПростоеИмя"));
    }
}
