using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Ast;

/// <summary>
/// Тип-структура в аннотации: <c>{Name: Строка, Age: Число}</c>.
/// Ключи хранятся без кавычек (нормализованы <c>AstBuilder</c>'ом).
/// </summary>
public sealed record StructTypeRef(
    SourceSpan Span,
    IReadOnlyDictionary<string, TypeRef> Fields) : TypeRef(Span);
