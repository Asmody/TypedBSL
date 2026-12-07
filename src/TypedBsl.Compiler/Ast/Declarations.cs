using TypedBsl.Compiler.Ast;

namespace TypedBsl.Compiler.Ast;

public sealed record VarDeclAst(SourceSpan Span, string Name, TypeRef? Type, bool IsExport)
    : AstNode(Span);

public sealed record ParamAst(
    SourceSpan Span,
    string Name,
    TypeRef? Type,
    ExprAst? DefaultValue,
    bool ByVal) : AstNode(Span);

public sealed record FuncDeclAst(
    SourceSpan Span,
    string Name,
    IReadOnlyList<ParamAst> Params,
    IReadOnlyList<VarDeclAst> LocalVars,
    TypeRef? ReturnType,
    BlockStmtAst Body,
    bool IsFunction,
    bool IsExport,
    bool IsAsync,
    IReadOnlyList<string> CompilerDirectives,
    MethodContext Context = MethodContext.Unknown,
    IReadOnlyList<string>? GenericParams = null) : AstNode(Span)
{
    public IReadOnlyList<string> GenericParamsOrEmpty
        => GenericParams ?? Array.Empty<string>();
}

public sealed record ModuleAst(
    SourceSpan Span,
    IReadOnlyList<VarDeclAst> Variables,
    IReadOnlyList<FuncDeclAst> Declarations,
    BlockStmtAst TopLevelStatements,
    MethodContext DefaultContext = MethodContext.Unknown,
    IReadOnlyList<string>? Usings = null,
    string? ModuleName = null,
    IReadOnlyList<RecordDeclAst>? Records = null) : AstNode(Span)
{
    public IReadOnlyList<string> UsingsOrEmpty => Usings ?? Array.Empty<string>();
    public IReadOnlyList<RecordDeclAst> RecordsOrEmpty => Records ?? Array.Empty<RecordDeclAst>();
}