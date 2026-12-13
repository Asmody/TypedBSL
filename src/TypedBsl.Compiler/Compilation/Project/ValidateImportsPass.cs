using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

/// <summary>
/// Проверяет: все <c>#Использовать X</c> ссылаются на существующие модули;
/// в графе нет циклов. Цикл — ошибка с полным путём (A → B → C → A).
/// </summary>
public sealed class ValidateImportsPass : IProjectPass
{
    public string Name => "Validate Imports";

    public ProjectPassResult Run(ProjectContext context)
    {
        var diagnostics = new List<Diagnostic>();

        // Reserved runtime module names — валидируются ValidateRuntimePass
        // (там warning, а не error), поэтому здесь пропускаем.
        static bool IsReservedRuntime(string name)
            => name.Equals(GeneratedNames.ServerRuntimeModuleName, StringComparison.OrdinalIgnoreCase)
            || name.Equals(GeneratedNames.ClientRuntimeModuleName, StringComparison.OrdinalIgnoreCase);

        foreach (var m in context.Modules)
        {
            foreach (var used in m.Usings)
            {
                if (IsReservedRuntime(used)) continue;   // ← новая строка

                if (!context.ByName.ContainsKey(used))
                {
                    diagnostics.Add(new Diagnostic(
                        SourceSpan.None,
                        $"Module '{m.Name}' uses '{used}', but it is not in the project.",
                        DiagnosticSeverity.Error));
                }
            }
        }

        foreach (var cycle in FindCycles(context))
        {
            diagnostics.Add(new Diagnostic(
                SourceSpan.None,
                $"Circular dependency: {string.Join(" → ", cycle)}",
                DiagnosticSeverity.Error));
        }

        return new ProjectPassResult(diagnostics);
    }

    private static IEnumerable<IReadOnlyList<string>> FindCycles(ProjectContext context)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var path = new List<string>();

        foreach (var m in context.Modules)
            if (!visited.Contains(m.Name))
                foreach (var cycle in Dfs(m.Name, context, visiting, visited, path))
                    yield return cycle;
    }

    private static IEnumerable<IReadOnlyList<string>> Dfs(
        string name, ProjectContext context,
        HashSet<string> visiting, HashSet<string> visited, List<string> path)
    {
        if (visiting.Contains(name))
        {
            var start = path.IndexOf(name);
            yield return path.Skip(start).Append(name).ToList();
            yield break;
        }
        if (visited.Contains(name)) yield break;

        visiting.Add(name);
        path.Add(name);

        if (context.ByName.TryGetValue(name, out var module))
        {
            foreach (var used in module.Usings)
            {
                if (!context.ByName.ContainsKey(used)) continue;
                foreach (var cycle in Dfs(used, context, visiting, visited, path))
                    yield return cycle;
            }
        }

        path.RemoveAt(path.Count - 1);
        visiting.Remove(name);
        visited.Add(name);
    }
}
