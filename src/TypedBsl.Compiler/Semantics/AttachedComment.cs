using TypedBsl.Compiler.Ast;

namespace TypedBsl.Compiler.Semantics;

public enum CommentPlacement
{
    Header,
    LeadingDeclaration,
    LeadingStatement,
    TrailingStatement,
}

public sealed record AttachedComment(
    string Text,
    SourceSpan Span,
    CommentPlacement Placement,
    SourceSpan AnchorSpan);