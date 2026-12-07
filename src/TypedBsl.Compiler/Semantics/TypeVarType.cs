namespace TypedBsl.Compiler.Semantics;

/// <summary>
/// Параметр generic-типа: <c>T</c> в <c>Функция Map&lt;T, R&gt;()</c>.
/// Существует только в <c>SemanticAnalyzer</c>; в кодогенерации стирается
/// (erasure-модель, как в TypeScript).
/// <c>TypeVarType("T") == TypeVarType("T")</c> — record-равенство по имени.
/// </summary>
public sealed record TypeVarType(string Name) : Type
{
    public override string ToString() => Name;
}