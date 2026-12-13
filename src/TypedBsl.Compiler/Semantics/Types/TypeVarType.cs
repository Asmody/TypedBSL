using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Semantics.Types;

/// <summary>
/// Параметр generic-типа: <c>T</c> в <c>Функция Map&lt;T, R&gt;()</c> или
/// <c>Функция Id&lt;T: Число&gt;()</c>.
///
/// <see cref="Bound"/> — опциональный bound (для <c>T: Число</c> — <c>Type.Number</c>).
/// Bound не влияет на совместимость (<c>IsCompatible(T, X) = false</c> для всех
/// <c>X ≠ T</c>), но разрешает операции внутри тела функции: <c>T + 1 → Число</c>,
/// <c>T.Field</c> для bound-Record'а — это в PR 3.
///
/// Record-равенство по <c>(Name, Bound)</c>: <c>TypeVar("T", Number)</c> ≠
/// <c>TypeVar("T", null)</c>. Это значит, что один и тот же <c>T</c> в
/// объявлении функции и в теле должен иметь один и тот же bound — иначе
/// <c>IsCompatible</c> не сработает.
/// </summary>
public sealed record TypeVarType(string Name, Type? Bound = null) : Type
{
    public override string ToString()
        => Bound is null ? Name : $"{Name}: {Bound}";
}
