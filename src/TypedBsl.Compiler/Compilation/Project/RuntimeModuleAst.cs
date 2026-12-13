using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

/// <summary>AST-контейнер для сгенерированного runtime-модуля.</summary>
public sealed record RuntimeModuleAst(string Name, ModuleKind Kind, ModuleAst Ast);
