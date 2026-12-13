using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Ast;

public sealed record ArrayLiteralExprAst(SourceSpan Span, IReadOnlyList<ArrayElementAst> Elements)
    : ExprAst(Span);
