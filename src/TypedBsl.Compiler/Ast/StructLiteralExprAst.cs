using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Ast;

/// <summary>
/// Литерал структуры: <c>{Name: "John", Age: 30}</c>.
/// Поля — именованные либо spread (<c>...base</c>).
/// </summary>
public sealed record StructLiteralExprAst(SourceSpan Span, IReadOnlyList<StructFieldAst> Fields)
    : ExprAst(Span);

public abstract record StructFieldAst(SourceSpan Span) : AstNode(Span);

public sealed record NamedStructFieldAst(SourceSpan Span, string Key, ExprAst Value)
    : StructFieldAst(Span);

public sealed record SpreadStructFieldAst(SourceSpan Span, ExprAst Value)
    : StructFieldAst(Span);
