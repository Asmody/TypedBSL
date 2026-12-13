using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Semantics.Platform;

/// <summary>
/// Параметр платформенного метода/функции из JSON.
/// <see cref="TypeName"/> — оригинальная строка из JSON (<c>"Строка"</c>,
/// <c>"СправочникСсылка.X | Неопределено"</c>) для hover/signature help.
/// <see cref="Type"/> — распарсенный <see cref="Semantics.Type"/> для checker.
/// </summary>
public sealed record PlatformParameter(
    string Name,
    string TypeName,
    Type Type,
    bool IsOptional,
    string? Default,
    bool IsVariadic);
