using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Semantics.Platform;

/// <summary>
/// Метод платформенного типа (<c>Массив.Добавить</c>). <see cref="Type"/> — для
/// <c>CheckFunctionCallArgs</c>. <see cref="Params"/>/<see cref="ReturnType"/>/<see cref="Signature"/>
/// — для LSP (completion detail, hover, signature help).
/// </summary>
public sealed record PlatformMethod(
    string Name,
    string? NameEn,
    FunctionType Type,
    IReadOnlyList<PlatformParameter> Params,
    string ReturnTypeName,
    Type ReturnType,
    string Signature);
