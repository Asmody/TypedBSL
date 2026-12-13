using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Passes;

/// <summary>
/// Разрешает <see cref="MethodContext.Unknown"/> в <see cref="PassContext.ModuleDefaultContext"/>.
/// Функции с явной директивой (Context != Unknown) не трогаются.
/// Также записывает <c>DefaultContext</c> в <see cref="ModuleAst"/> —
/// он нужен для top-level statements и как fallback для дальнейших проходов.
/// </summary>
public sealed class ResolveModuleContextPass : IAstPass
{
    public string Name => "Resolve Module Context";

    public PassResult Run(ModuleAst module, PassContext context)
    {
        var defaultCtx = context.ModuleDefaultContext;
        var newDecls = new List<FuncDeclAst>(module.Declarations.Count);
        foreach (var f in module.Declarations)
        {
            newDecls.Add(f.Context == MethodContext.Unknown
                ? f with { Context = defaultCtx }
                : f);
        }

        return new PassResult(module with
        {
            Declarations = newDecls,
            DefaultContext = defaultCtx,
        }, Array.Empty<Diagnostic>());
    }
}
