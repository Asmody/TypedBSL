using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Platform;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class PlatformFunctionRegistryTests
{
    [Fact]
    public void Registry_Loads_Json_Without_Errors()
    {
        // Если JSON не распарсился, статический конструктор упадёт здесь
        Assert.True(PlatformFunctionRegistry.TryGet("СтрДлина", out _));
    }

    [Fact]
    public void Simple_Function_Has_Correct_Signature()
    {
        Assert.True(PlatformFunctionRegistry.TryGet("СтрДлина", out var pf));
        Assert.Single(pf.Type.Parameters);
        Assert.Equal(TypedBsl.Compiler.Semantics.Types.Type.String, pf.Type.Parameters[0]);
        Assert.Equal(TypedBsl.Compiler.Semantics.Types.Type.Number, pf.Type.Return);
        Assert.False(pf.Variadic);
    }

    [Fact]
    public void Zero_Param_Function()
    {
        Assert.True(PlatformFunctionRegistry.TryGet("ТекущаяДата", out var pf));
        Assert.Empty(pf.Type.Parameters);
        Assert.Equal(TypedBsl.Compiler.Semantics.Types.Type.Date, pf.Type.Return);
    }

    [Fact]
    public void Variadic_Function()
    {
        Assert.True(PlatformFunctionRegistry.TryGet("Макс", out var pf));
        Assert.True(pf.Variadic);
        Assert.Single(pf.Type.Parameters);
        Assert.Equal(TypedBsl.Compiler.Semantics.Types.Type.Number, pf.Type.Parameters[0]);
    }

    [Fact]
    public void Unknown_Function_Returns_False()
    {
        Assert.False(PlatformFunctionRegistry.TryGet("НесуществующаяФункция", out _));
    }

    [Fact]
    public void Lookup_Is_Case_Insensitive()
    {
        Assert.True(PlatformFunctionRegistry.TryGet("стрдлина", out _));
        Assert.True(PlatformFunctionRegistry.TryGet("СТРДЛИНА", out _));
    }

    [Fact]
    public void Ljuboe_Maps_To_Unknown()
    {
        Assert.True(PlatformFunctionRegistry.TryGet("Строка", out var pf));
        Assert.Single(pf.Type.Parameters);
        Assert.IsType<UnknownType>(pf.Type.Parameters[0]);
    }
}
