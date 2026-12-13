using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Metadata;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation.Project;

/// <summary>
/// Загружает метаданные (реквизиты, значения перечислений) из выгрузки Designer:
/// walk-up от ManifestDirectory до Configuration.xml, потом Catalogs/*.xml,
/// Documents/*.xml, Enums/*.xml.
///
/// Не ошибка, если Configuration.xml нет (single-file / тестовый проект):
/// Metadata = null, обогащение wildcard-PlatformType не выполняется.
/// </summary>
public sealed class LoadMetadataPass : IProjectPass
{
    public string Name => "Load Metadata";

    public ProjectPassResult Run(ProjectContext context)
    {
        var index = MetadataLoader.LoadFromProject(context.ManifestDirectory);
        if (index is not null)
            context.SetMetadata(index);
        return new ProjectPassResult(Array.Empty<Diagnostic>());
    }
}
