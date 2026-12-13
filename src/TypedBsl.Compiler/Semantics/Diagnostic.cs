using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Semantics;

public enum DiagnosticSeverity { Info, Warning, Error }

public sealed record Diagnostic(
    SourceSpan Span,
    string Message,
    DiagnosticSeverity Severity = DiagnosticSeverity.Error,
    string? Code = null);
