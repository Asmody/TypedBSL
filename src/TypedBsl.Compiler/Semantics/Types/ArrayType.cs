using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Semantics.Types;

/// <summary>
/// Тип массива с известным (или выводимым) типом элемента.
/// Возникает только при выводе — пользователь не может написать
/// <c>Массив&lt;Число&gt;</c> в аннотации (такого синтаксиса нет).
/// Аннотация <c>Массив</c> соответствует <c>NamedType("Массив")</c>.
/// </summary>
public sealed record ArrayType(Type Element) : Type
{
    public override string ToString() => $"Массив<{Element}>";
}
