using System.Text.Json;
using System.Text.Json.Serialization;

namespace TypedBsl.Compiler.Semantics;

/// <summary>
/// Информация о платформенном типе 1С: методы и свойства. Загружается из
/// embedded-ресурса <c>Semantics/platform-types.json</c>.
///
/// В MVP покрыты 8 базовых типов (Запрос, РезультатЗапроса, Выборка,
/// ТаблицаЗначений, СтрокаТаблицыЗначений, Массив, Структура, Соответствие).
/// Реквизиты конфигурации (Справочники.Номенклатура и т.п.) — не покрыты,
/// требуют выгрузки конфигурации (P3).
/// </summary>
public sealed record PlatformType(
    string Name,
    IReadOnlyDictionary<string, FunctionType> Methods,
    IReadOnlyDictionary<string, Type> Properties);

public static class PlatformTypeRegistry
{
    private static readonly Dictionary<string, PlatformType> _types = Load();

    public static bool TryGet(string name, out PlatformType type)
    {
        if (_types.TryGetValue(name, out var t))
        {
            type = t;
            return true;
        }
        type = null!;
        return false;
    }

    // ───────────── loading ─────────────

    private static Dictionary<string, PlatformType> Load()
    {
        var assembly = typeof(PlatformTypeRegistry).Assembly;
        using var stream = OpenResource(assembly)
            ?? throw new InvalidOperationException(
                "Embedded resource 'platform-types.json' not found. " +
                $"Available: {string.Join(", ", assembly.GetManifestResourceNames())}");

        var data = JsonSerializer.Deserialize<RegistryData>(stream)
            ?? throw new InvalidOperationException(
                "Failed to parse platform-types.json.");

        var result = new Dictionary<string, PlatformType>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in data.Types)
        {
            var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in entry.Methods)
            {
                var paramTypes = m.Params.Select(TypeConversion.FromName).ToArray();
                var returnType = TypeConversion.FromName(m.Return);
                methods[m.Name] = new FunctionType(paramTypes, returnType);
            }

            var props = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in entry.Properties)
                props[kv.Key] = TypeConversion.FromName(kv.Value);

            result[entry.Name] = new PlatformType(entry.Name, methods, props);
        }
        return result;
    }

    private static Stream? OpenResource(System.Reflection.Assembly assembly)
    {
        const string Expected = "TypedBsl.Compiler.Semantics.platform-types.json";
        var s = assembly.GetManifestResourceStream(Expected);
        if (s is not null) return s;

        var match = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(
                "platform-types.json", StringComparison.OrdinalIgnoreCase));
        return match is null ? null : assembly.GetManifestResourceStream(match);
    }

    // ───────────── JSON model ─────────────

    private sealed class RegistryData
    {
        [JsonPropertyName("version")]
        public int Version { get; set; }

        [JsonPropertyName("types")]
        public List<TypeEntry> Types { get; set; } = new();
    }

    private sealed class TypeEntry
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("methods")]
        public List<MethodEntry> Methods { get; set; } = new();

        [JsonPropertyName("properties")]
        public Dictionary<string, string> Properties { get; set; } = new();
    }

    private sealed class MethodEntry
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("params")]
        public List<string> Params { get; set; } = new();

        [JsonPropertyName("return")]
        public string Return { get; set; } = "";
    }
}