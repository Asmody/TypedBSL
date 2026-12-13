using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Semantics;

/// <summary>
/// Запись «в этом месте AST был вызов метода record'а». Собирается
/// <see cref="SemanticAnalyzer"/>'ом и передаётся в <c>PassContext</c>;
/// <c>RecordMethodCallDesugarPass</c> по ней переписывает
/// `p.Method(args)` → `__typedbsl_record_<Name>_<Method>(p, args)`.
/// </summary>
public sealed record RecordMethodCallInfo(
    SourceSpan Span,
    string RecordName,
    string MemberName,
    bool IsFieldFunction);
