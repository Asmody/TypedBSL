using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Semantics;

public sealed class CommentAttachments
{
    public IReadOnlyList<string> Header { get; }
    public IReadOnlyDictionary<SourceSpan, IReadOnlyList<AttachedComment>> ByAnchor { get; }

    public static readonly CommentAttachments Empty = new(
        Array.Empty<string>(),
        new Dictionary<SourceSpan, IReadOnlyList<AttachedComment>>());

    public CommentAttachments(
        IReadOnlyList<string> header,
        IReadOnlyDictionary<SourceSpan, IReadOnlyList<AttachedComment>> byAnchor)
    {
        Header = header;
        ByAnchor = byAnchor;
    }

    public bool IsEmpty => Header.Count == 0 && ByAnchor.Count == 0;

    public IReadOnlyList<AttachedComment> At(SourceSpan anchor)
        => ByAnchor.TryGetValue(anchor, out var list)
            ? list
            : Array.Empty<AttachedComment>();
}
