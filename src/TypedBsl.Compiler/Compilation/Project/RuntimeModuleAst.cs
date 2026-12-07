using TypedBsl.Compiler.Ast;

namespace TypedBsl.Compiler.Compilation.Project;

/// <summary>AST-контейнер для сгенерированного runtime-модуля.</summary>
public sealed record RuntimeModuleAst(string Name, ModuleKind Kind, ModuleAst Ast);