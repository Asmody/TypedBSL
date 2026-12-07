using System.Text.Json;
using System.Text.Json.Serialization;

namespace TypedBsl.Compiler.Semantics;

/// <summary>
/// Встроенная таблица сигнатур платформенных функций 1С. Загружается из
/// embedded-ресурса <c>Semantics/platform-functions.json</c> при первом обращении.
///
/// Назначение: заменить <c>Unknown</c> на реальные возвращаемые типы для
/// стандартных функций (<c>СтрДлина</c>, <c>Год</c>, <c>СтрШаблон</c>, ...).
/// Без этой таблицы любой вызов платформенной функции обнуляет тип, и
/// type inference в реальном проекте почти не работает.
///
/// Правила:
///   - Имя чувствительно к регистру в JSON (используем PascalCase), поиск —
///     case-insensitive.
///   - Отсутствующие аргументы не проверяются (для функций с optional-параметрами).
///   - Лишние аргументы для <c>variadic=true</c> проверяются против последнего
///     параметра; для остальных — игнорируются.
///   - Неизвестные имена → <c>false</c>; SemanticAnalyzer уходит в fallback
///     (Unknown), сохраняя совместимость.
/// </summary>
public static class PlatformFunctionRegistry
{
    private static readonly Dictionary<string, PlatformFunction> _functions = Load();

    public static bool TryGet(string name, out PlatformFunction function)
    {
        if (_functions.TryGetValue(name, out var f))
        {
            function = f;
            return true;
        }
        function = null!;
        return false;
    }

    // ───────────── loading ─────────────

    private static Dictionary<string, PlatformFunction> Load()
    {
        var assembly = typeof(PlatformFunctionRegistry).Assembly;
        using var stream = OpenResource(assembly)
            ?? throw new InvalidOperationException(
                "Embedded resource 'platform-functions.json' not found. " +
                $"Available: {string.Join(", ", assembly.GetManifestResourceNames())}");

        var data = JsonSerializer.Deserialize<RegistryData>(stream)
            ?? throw new InvalidOperationException(
                "Failed to parse platform-functions.json.");

        var result = new Dictionary<string, PlatformFunction>(StringComparer.OrdinalIgnoreCase);
        foreach (var fn in data.Functions)
        {
            var paramTypes = fn.Params
                .Select(TypeConversion.FromName)
                .ToArray();
            var returnType = TypeConversion.FromName(fn.Return);
            result[fn.Name] = new PlatformFunction(
                new FunctionType(paramTypes, returnType),
                fn.Variadic);
        }
        return result;
    }

    private static Stream? OpenResource(System.Reflection.Assembly assembly)
    {
        const string Expected = "TypedBsl.Compiler.Semantics.platform-functions.json";
        var s = assembly.GetManifestResourceStream(Expected);
        if (s is not null) return s;

        // Fallback: ищем по суффиксу (на случай нестандартного RootNamespace)
        var match = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(
                "platform-functions.json", StringComparison.OrdinalIgnoreCase));
        return match is null ? null : assembly.GetManifestResourceStream(match);
    }

    private sealed class RegistryData
    {
        [JsonPropertyName("version")]
        public int Version { get; set; }

        [JsonPropertyName("functions")]
        public List<FunctionEntry> Functions { get; set; } = new();
    }

    private sealed class FunctionEntry
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("params")]
        public List<string> Params { get; set; } = new();

        [JsonPropertyName("return")]
        public string Return { get; set; } = "";

        [JsonPropertyName("variadic")]
        public bool Variadic { get; set; }
    }
}

/// <summary>
/// Запись в таблице платформенных функций: сигнатура + флаг variadic.
/// <see cref="Variadic"/> = true значит: лишние аргументы сверх <c>Parameters</c>
/// проверяются против последнего параметра (например, <c>Макс(Число, Число, ...)</c>).
/// </summary>
public sealed record PlatformFunction(FunctionType Type, bool Variadic);