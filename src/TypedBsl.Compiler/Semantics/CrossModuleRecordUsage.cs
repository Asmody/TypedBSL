using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Semantics;

/// <summary>
/// Что семантика нашла при cross-module использовании Records:
///   - <see cref="NewExprQualifiedNames"/>: NewExprAst.Span → "A.Point" (переписать TypeName)
///   - <see cref="EtoTipZnchIdentifiers"/>: IdentifierExprAst.Span → "A.Point" (переписать в литерал)
///
/// Заполняется <see cref="SemanticAnalyzer"/>, применяется
/// <c>RecordResolvePass</c>.
/// </summary>
public sealed class CrossModuleRecordUsage
{
    public Dictionary<SourceSpan, string> NewExprQualifiedNames { get; } = new();
    public Dictionary<SourceSpan, string> EtoTipZnchIdentifiers { get; } = new();

    public bool IsEmpty
        => NewExprQualifiedNames.Count == 0 && EtoTipZnchIdentifiers.Count == 0;
}
