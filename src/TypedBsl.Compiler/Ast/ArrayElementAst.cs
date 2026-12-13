using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Ast;

/// <summary>
/// Один элемент литерала массива: обычное выражение или spread (<c>...expr</c>).
/// Живёт только между <c>AstBuilder</c> и <c>InlineArrayDesugarPass</c>;
/// downstream видит либо <c>__typedbsl_array_N(...)</c>, либо temp-переменную с prologue.
/// </summary>
public sealed record ArrayElementAst(SourceSpan Span, ExprAst Value, bool IsSpread)
    : AstNode(Span);
