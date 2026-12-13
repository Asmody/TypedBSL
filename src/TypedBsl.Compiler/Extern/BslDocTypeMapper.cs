using TypedBsl.Compiler.Semantics.Platform;

namespace TypedBsl.Compiler.Extern;

/// <summary>
/// Маппинг bsldoc-типа (строка из <c>//Параметры:</c> / <c>//Возвращаемое значение:</c>)
/// в имя типа TypedBSL (<c>.d.tbsl</c>).
///
/// Правила (issue «.d.tbsl»):
///   • <c>Булево/Число/Строка/Дата/Неопределено/Null</c> → тот же тип;
///   • <c>Произвольный/Любое</c> → аннотация не ставится;
///   • <c>A | B</c> и <c>A, B</c> → union;
///   • <c>Массив из X</c> → <c>Массив&lt;X&gt;</c>;
///   • <c>СправочникСсылка.Номенклатура</c> → тот же тип (metadata-тип только с суффиксом);
///   • прочее (проза) → аннотация не ставится, имя — в отчёт (unknown).
/// </summary>
public static class BslDocTypeMapper
{
    private static readonly Dictionary<string, string?> SimpleTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Булево"] = "Булево",
            ["Число"] = "Число",
            ["Строка"] = "Строка",
            ["Дата"] = "Дата",
            ["Неопределено"] = "Неопределено",
            ["Null"] = "Null",
            ["Массив"] = "Массив",
            ["Соответствие"] = "Соответствие",
            ["Структура"] = "Структура",
            ["ТаблицаЗначений"] = "ТаблицаЗначений",
            ["СписокЗначений"] = "СписокЗначений",
            ["ДеревоЗначений"] = "ДеревоЗначений",
        };

    /// <summary>
    /// Маппит bsldoc-тип в имя .tbsl. <c>null</c> — аннотация не ставится.
    /// <paramref name="unknown"/> = <c>true</c>, если тип не распознан (для отчёта);
    /// «Любое/Произвольный» unknown не выставляют (это осознанный пропуск).
    /// </summary>
    public static string? Map(string bsldocType, out bool unknown)
    {
        unknown = false;
        var t = Normalize(bsldocType);
        if (string.IsNullOrEmpty(t)) return null;

        // Любое/Произвольный — намеренно без аннотации.
        if (t.Equals("Любое", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Произвольный", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Any", StringComparison.OrdinalIgnoreCase))
            return null;

        if (SimpleTypes.TryGetValue(t, out var mapped)) return mapped;

        // Массив из X → Массив<X>
        if (t.StartsWith("Массив из ", StringComparison.OrdinalIgnoreCase))
        {
            var inner = Map(t["Массив из ".Length..].Trim(), out var innerUnknown);
            unknown = innerUnknown;
            return inner is null ? "Массив" : $"Массив<{inner}>";
        }

        // Union через | или ,
        if (t.Contains('|') || t.Contains(','))
        {
            var mappedParts = new List<string>();
            var hasUnknown = false;
            foreach (var part in t.Split('|', ','))
            {
                var p = part.Trim();
                if (p.Length == 0) continue;
                var m = Map(p, out var u);
                if (u) hasUnknown = true;
                if (m is not null) mappedParts.Add(m);
            }
            unknown = hasUnknown;
            var distinct = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in mappedParts)
                if (seen.Add(m)) distinct.Add(m);
            return distinct.Count > 0 ? string.Join(" | ", distinct) : null;
        }

        // Metadata-тип с суффиксом: СправочникСсылка.X, ДокументОбъект.X и т.п.
        if (PlatformTypeFactory.IsPlatformRefType(t))
            return t;

        // Неизвестно.
        unknown = true;
        return null;
    }

    private static string Normalize(string t)
    {
        var s = t.Trim();
        // <Булево> → Булево
        if (s.Length >= 2 && s[0] == '<' && s[^1] == '>')
            s = s[1..^1].Trim();
        // "Дата (момент времени)" → Дата
        var paren = s.IndexOf('(');
        if (paren > 0)
            s = s[..paren].TrimEnd();
        return s;
    }
}
