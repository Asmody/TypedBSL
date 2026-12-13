using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Ast;

public readonly record struct SourceSpan(int Line, int Column, int EndLine, int EndColumn)
{
    public static readonly SourceSpan None = new(0, 0, 0, 0);
}
