using TypedBsl.Compiler.Semantics;
using Xunit;

public class PlatformTypeRegistryTests
{
    [Fact]
    public void Registry_Loads_Json_Without_Errors()
    {
        Assert.True(PlatformTypeRegistry.TryGet("Массив", out _));
    }

    [Fact]
    public void Array_Has_Add_And_Count_Methods()
    {
        Assert.True(PlatformTypeRegistry.TryGet("Массив", out var array));
        Assert.True(array.Methods.ContainsKey("Добавить"));
        Assert.True(array.Methods.ContainsKey("Количество"));

        var count = array.Methods["Количество"];
        Assert.Empty(count.Parameters);
        Assert.Equal(TypedBsl.Compiler.Semantics.Type.Number, count.Return);

        var add = array.Methods["Добавить"];
        Assert.Single(add.Parameters);
        Assert.IsType<UnknownType>(add.Parameters[0]);   // "Любое" → Unknown
        Assert.Equal(TypedBsl.Compiler.Semantics.Type.Undefined, add.Return);        // "Неопределено" → Type.Undefined
    }

    [Fact]
    public void Query_Execute_Returns_ResultQuery()
    {
        Assert.True(PlatformTypeRegistry.TryGet("Запрос", out var query));
        Assert.True(query.Methods.ContainsKey("Выполнить"));

        var exec = query.Methods["Выполнить"];
        Assert.Empty(exec.Parameters);
        var rt = Assert.IsType<NamedType>(exec.Return);
        Assert.Equal("РезультатЗапроса", rt.QualifiedName);
    }

    [Fact]
    public void ResultQuery_Has_Empty_Property_As_Boolean()
    {
        Assert.True(PlatformTypeRegistry.TryGet("РезультатЗапроса", out var result));
        Assert.True(result.Properties.ContainsKey("Пустой"));
        Assert.Equal(TypedBsl.Compiler.Semantics.Type.Boolean, result.Properties["Пустой"]);
    }

    [Fact]
    public void Unknown_Type_Returns_False()
    {
        Assert.False(PlatformTypeRegistry.TryGet("НесуществующийТип", out _));
    }
}