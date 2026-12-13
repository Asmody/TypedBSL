using System.Text.Json;
using System.Text.Json.Serialization;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.Compiler.Semantics.Platform;

/// <summary>
/// Справочник стандартных методов и полей табличной части
/// (<c>ДокументТабличнаяЧасть.X.TS</c>, <c>СправочникТабличнаяЧасть.X.TS</c>).
///
/// Данные лежат в <c>platform-overrides.json</c> (секция <c>tabularSections</c>) —
/// ручной слой поверх генерируемого <c>platform-types.json</c>, где этих типов нет.
///
/// Динамический тип строки подставляется кодом через плейсхолдеры <c>$RowType</c>
/// (строка ТЧ) и <c>$RowArray</c> (массив строк) — они зависят от конкретного
/// объекта и табличной части, поэтому не могут быть статическими строками в JSON.
/// </summary>
public static class TabularSectionSpec
{
    private static readonly SpecData _data = Load();

    /// <summary>Стандартные поля строки ТЧ: <c>НомерСтроки</c> (+ колонки из метаданных).</summary>
    public static IReadOnlyList<RecordField> GetRowStandardFields()
    {
        var fields = new List<RecordField>(_data.RowFields.Count);
        foreach (var f in _data.RowFields)
            fields.Add(new RecordField(f.Name, Resolve(f.Type)));
        return fields;
    }

    /// <summary>Стандартные методы ТЧ: <c>Добавить</c>, <c>Количество</c>, ...</summary>
    public static IReadOnlyDictionary<string, FunctionType> GetMethods(Type rowType)
    {
        var result = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in _data.Methods)
        {
            var ps = m.Params
                .Select(p => Resolve(p.Type, rowType))
                .ToArray();
            result[m.Name] = new FunctionType(ps, Resolve(m.Return, rowType));
        }
        return result;
    }

    // ───────────── placeholders ─────────────

    private static Type Resolve(string typeName, Type? rowType = null)
        => typeName switch
        {
            "$RowType" => rowType ?? Type.Unknown,
            "$RowArray" => new ArrayType(rowType ?? Type.Unknown),
            _ => TypeConversion.FromName(typeName),
        };

    // ───────────── loading ─────────────

    private static SpecData Load()
    {
        var assembly = typeof(TabularSectionSpec).Assembly;
        using var stream = assembly.GetManifestResourceStream(
            "TypedBsl.Compiler.Semantics.Platform.platform-overrides.json");
        if (stream is null) return new SpecData();

        var root = JsonSerializer.Deserialize<OverridesRoot>(stream);
        return root?.TabularSections ?? new SpecData();
    }

    private sealed class OverridesRoot
    {
        [JsonPropertyName("tabularSections")]
        public SpecData? TabularSections { get; set; }
    }

    private sealed class SpecData
    {
        [JsonPropertyName("rowFields")]
        public List<FieldEntry> RowFields { get; set; } = new();

        [JsonPropertyName("methods")]
        public List<MethodEntry> Methods { get; set; } = new();
    }

    private sealed class FieldEntry
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "";
    }

    private sealed class MethodEntry
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("params")]
        public List<ParamEntry> Params { get; set; } = new();

        [JsonPropertyName("return")]
        public string Return { get; set; } = "";
    }

    private sealed class ParamEntry
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "";
    }
}
