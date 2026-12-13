using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Ast;

/// <summary>
/// Лямбда-выражение. Две формы:
///
///   Expression body: <c>x => x * 2</c>
///     <see cref="Body"/> = expression, <see cref="BlockBody"/> = null.
///     Классифицируется как Inline или Escape в <c>EscapeAnalysis</c>.
///     Inline-форма встраивается в intrinsics и HoF-специализации.
///
///   Block body: <c>x => { ... Возврат y; }</c>
///     <see cref="BlockBody"/> = блок, <see cref="Body"/> = эффективное
///     возвращаемое выражение (последний <c>Возврат</c>) либо
///     <c>LiteralExprAst(Undefined)</c> для void-лямбды.
///     ВСЕГДА классифицируется как Escape; не инлайнится.
/// </summary>
public sealed record LambdaExprAst(
    SourceSpan Span,
    IReadOnlyList<ParamAst> Params,
    ExprAst Body,
    BlockStmtAst? BlockBody = null) : ExprAst(Span)
{
    public bool IsBlockBody => BlockBody is not null;
}
