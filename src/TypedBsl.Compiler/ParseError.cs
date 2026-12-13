using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler;

public sealed record ParseError(int Line, int Column, string Message)
{
    public override string ToString() => $"({Line},{Column}): {Message}";
}

public sealed class ParseException : Exception
{
    public IReadOnlyList<ParseError> Errors { get; }

    public ParseException(IReadOnlyList<ParseError> errors)
        : base($"Parse failed with {errors.Count} error(s): {string.Join("; ", errors)}")
    {
        Errors = errors;
    }
}
