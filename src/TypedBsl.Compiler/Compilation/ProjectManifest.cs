using System.Text.Json;
using System.Text.Json.Serialization;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Compilation;

/// <summary>
/// Модель манифеста проекта: <c>typedbsl.json</c> в корне.
/// Парсится, но пока не используется в pipeline — пойдёт в слое B.
/// </summary>
public sealed class ProjectManifest
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("modules")]
    public List<ModuleEntry> Modules { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static ProjectManifest Parse(string json)
        => JsonSerializer.Deserialize<ProjectManifest>(json, Options)
           ?? throw new InvalidOperationException("Manifest is empty.");

    public static ProjectManifest Load(string path)
        => Parse(File.ReadAllText(path));

    public string Serialize() => JsonSerializer.Serialize(this, Options);
}

public sealed class ModuleEntry
{
    /// <summary>Путь к .tbsl относительно manifest-файла.</summary>
    [JsonPropertyName("file")]
    public string File { get; set; } = "";

    /// <summary>
    /// server | client | server-common | client-common | form.
    /// Если пусто — берётся из control comment или CLI.
    /// </summary>
    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    /// <summary>
    /// Имя модуля в 1С (config object name).
    /// Если пусто — берётся из control comment или из имени файла.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>
    /// Config path для форм: <c>Документ.Заказ.Форма</c>.
    /// Используется только при kind=form для будущей генерации.
    /// </summary>
    [JsonPropertyName("config-path")]
    public string? ConfigPath { get; set; }

    /// <summary>
    /// Внешний модуль-декларация (<c>.d.tbsl</c>): только для анализа, не для
    /// кодогенерации и не для инъекции в конфигурацию (1С их не грузит).
    /// </summary>
    [JsonPropertyName("external")]
    public bool External { get; set; }

    /// <summary>Объект конфигурации, которому соответствует декларация (MVP: <c>CommonModule.&lt;Name&gt;</c>).</summary>
    [JsonPropertyName("target")]
    public string? Target { get; set; }
}
