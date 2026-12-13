using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

/// <summary>
/// Строит <see cref="ProjectSymbolTable"/> из AST всех модулей. Работает
/// на исходных AST (до lowering): сигнатуры содержат настоящие типы,
/// включая <c>TypeVarType</c> у generic-функций.
///
/// Для модулей с generic-функциями сигнатуры сохраняют <c>TypeVarType("T")</c>
/// без привязки к модулю-хозяину. Это безопасно: Unify локален для вызова,
/// поэтому одинаковые имена `<T>` в разных модулях не конфликтуют.
/// </summary>
public sealed class BuildProjectSymbolsPass : IProjectPass
{
    public string Name => "Build Project Symbols";

    public ProjectPassResult Run(ProjectContext context)
    {
        context.SetSymbols(ProjectSymbolTable.Build(context));
        return new ProjectPassResult(Array.Empty<Diagnostic>());
    }
}
