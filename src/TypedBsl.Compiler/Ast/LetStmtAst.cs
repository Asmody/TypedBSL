using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Ast;

/// <summary>
/// Объявление с инициализацией: <c>X: Число = 5;</c>.
/// Существует только между <c>AstBuilder</c> и <c>LetDesugarPass</c>;
/// дальше превращается в <c>Перем X;</c> + <c>X = 5;</c>.
/// </summary>
public sealed record LetStmtAst(
    SourceSpan Span,
    string Name,
    TypeRef Type,
    ExprAst Initializer) : StmtAst(Span);
