using System.Collections.Concurrent;

namespace TypedBsl.Compiler.Semantics.Platform;

/// <summary>
/// Кэш платформенных типов 1С: <c>СправочникМенеджер.X</c>, <c>СправочникСсылка.X</c>,
/// <c>СправочникОбъект.X</c>, <c>СправочникВыборка.X</c>, <c>ДокументМенеджер.X</c>,
/// <c>ПеречислениеМенеджер.X</c> и др.
///
/// Строится **без метаданных** по конвенции 1С: <c>Справочники.X.НайтиПоКоду()</c>
/// → <c>СправочникСсылка.X | Неопределено</c>, <c>СправочникСсылка.X.Наименование</c>
/// → <c>Строка</c>. Пользовательские реквизиты и табличные части не известны —
/// это metadata-задача (P2-12).
///
/// Кэш — <see cref="ConcurrentDictionary{TKey,TValue}"/>. Для одного X
/// возвращается **один и тот же instance** <see cref="RecordType"/> — это
/// критично для record-equality в <c>IsCompatible</c> (RecordType использует
/// ref-equality на словарях полей/методов). Все cross-references внутри
/// платформенных типов — <c>NamedType</c> (без рекурсии в кэше),
/// разрешаются при member access через <c>SemanticAnalyzer</c>.
/// </summary>
public static class PlatformTypeFactory
{
    private static readonly HashSet<string> _managerRoots = new(StringComparer.OrdinalIgnoreCase)
    {
        "Справочники", "Документы", "Перечисления",
        "ПланыСчетов", "ПланыВидовХарактеристик",
        "РегистрыСведений", "РегистрыНакопления",
        "БизнесПроцессы", "Задачи",
    };

    private static readonly string[] _refTypePrefixes =
    {
        "СправочникСсылка", "СправочникОбъект", "СправочникМенеджер", "СправочникВыборка",
        "ДокументСсылка", "ДокументОбъект", "ДокументМенеджер", "ДокументВыборка",
        "ПеречислениеСсылка", "ПеречислениеМенеджер",
        "ПланСчетовСсылка", "ПланСчетовОбъект", "ПланСчетовМенеджер",
        "ПланВидовХарактеристикСсылка", "ПланВидовХарактеристикОбъект", "ПланВидовХарактеристикМенеджер",
        "РегистрСведенийМенеджер", "РегистрСведенийНаборЗаписей", "РегистрСведенийКлючЗаписи",
        "РегистрНакопленияМенеджер", "РегистрНакопленияНаборЗаписей", "РегистрНакопленияКлючЗаписи",
        "БизнесПроцессСсылка", "БизнесПроцессОбъект", "БизнесПроцессМенеджер",
        "ЗадачаСсылка", "ЗадачаОбъект", "ЗадачаМенеджер",
    };

    private static readonly ConcurrentDictionary<string, RecordType> _cache =
        new(StringComparer.OrdinalIgnoreCase);

    public static bool IsManagerRoot(string name) => _managerRoots.Contains(name);

    public static string? ManagerRootCategory(string name) => name.ToLowerInvariant() switch
    {
        "справочники" => "Справочник",
        "документы" => "Документ",
        "перечисления" => "Перечисление",
        "планысчетов" => "ПланСчетов",
        "планывидовхарактеристик" => "ПланВидовХарактеристик",
        "регистрысведений" => "РегистрСведений",
        "регистрынакопления" => "РегистрНакопления",
        "бизнеспроцессы" => "БизнесПроцесс",
        "задачи" => "Задача",
        _ => null,
    };

    /// <summary><c>Справочники.X</c> → <c>RecordType("СправочникМенеджер.X", methods)</c>.</summary>
    public static RecordType? ResolveManager(string rootName, string entityName)
    {
        var category = ManagerRootCategory(rootName);
        if (category is null) return null;
        if (string.IsNullOrEmpty(entityName)) return null;
        if (!char.IsLetter(entityName[0]) && entityName[0] != '_') return null;

        var managerName = $"{category}Менеджер.{entityName}";
        return _cache.GetOrAdd(managerName, _ => BuildManager(category, entityName));
    }

    /// <summary>
    /// <c>"СправочникСсылка.X"</c> → <c>RecordType</c>. <c>null</c> — не
    /// <c>&lt;Prefix&gt;.X</c> или prefix не из списка.
    /// </summary>
    public static RecordType? ResolvePlatformType(string qualifiedName)
    {
        var dot = qualifiedName.IndexOf('.');
        if (dot <= 0 || dot == qualifiedName.Length - 1) return null;

        var prefix = qualifiedName[..dot];
        var rest = qualifiedName[(dot + 1)..];
        if (string.IsNullOrEmpty(rest)) return null;
        if (!IsPlatformPrefix(prefix)) return null;

        // ТЧ: "ДокументТабличнаяЧасть.X.Y" — 2 точки, последний сегмент Y.
        if (prefix is "ДокументТабличнаяЧасть" or "СправочникТабличнаяЧасть")
        {
            var lastDot = rest.LastIndexOf('.');
            if (lastDot <= 0) return null;
            // rest = "X.Y" → entityName = "X", tsName = "Y"
            return _cache.GetOrAdd(qualifiedName, _ =>
                BuildTabularSection(prefix, rest[..lastDot], rest[(lastDot + 1)..]));
        }

        // Обычный: "СправочникСсылка.X" — 1 точка.
        return _cache.GetOrAdd(qualifiedName, _ => BuildPlatformType(prefix, rest));
    }

    public static bool IsPlatformRefType(string name)
    {
        var dot = name.IndexOf('.');
        return dot > 0 && IsPlatformPrefix(name[..dot]);
    }

    /// <summary><c>СправочникМенеджер.X</c> iterable → <c>СправочникСсылка.X</c>.</summary>
    public static Type? ElementTypeOfManager(string managerName)
    {
        var dot = managerName.IndexOf('.');
        if (dot <= 0) return null;
        var refPrefix = managerName[..dot] switch
        {
            "СправочникМенеджер" => "СправочникСсылка",
            "ДокументМенеджер" => "ДокументСсылка",
            "ПеречислениеМенеджер" => "ПеречислениеСсылка",
            _ => null,
        };
        if (refPrefix is null) return null;
        return ResolvePlatformType($"{refPrefix}.{managerName[(dot + 1)..]}");
    }

    private static bool IsPlatformPrefix(string prefix)
        => _refTypePrefixes.Any(p => string.Equals(p, prefix, StringComparison.OrdinalIgnoreCase));

    // ───────────── builders ─────────────

    private static RecordType BuildManager(string category, string entityName) => category switch
    {
        "Справочник" => BuildCatalogManager(entityName),
        "Документ" => BuildDocumentManager(entityName),
        "Перечисление" => BuildEnumManager(entityName),
        _ => EmptyPlatform($"{category}Менеджер.{entityName}"),
    };

    private static RecordType BuildPlatformType(string prefix, string entityName)
        => prefix.ToLowerInvariant() switch
        {
            "справочникссылка" => BuildCatalogRef(entityName),
            "справочникобъект" => BuildCatalogObject(entityName),
            "справочниквыборка" => BuildCatalogSelection(entityName),
            "документссылка" => BuildDocumentRef(entityName),
            "документобъект" => BuildDocumentObject(entityName),
            "документвыборка" => BuildDocumentSelection(entityName),
            "перечислениессылка" => BuildEnumRef(entityName),
            "регистрсведенийменеджер" => EmptyPlatform($"{prefix}.{entityName}"),
            "регистрнакопленияменеджер" => EmptyPlatform($"{prefix}.{entityName}"),
            _ => EmptyPlatform($"{prefix}.{entityName}"),
        };

    private static RecordType EmptyPlatform(string name)
        => new(name, Array.Empty<RecordField>(),
            new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase),
            HasUnknownFields: true);

    // ───────────── Справочник ─────────────

    private static RecordType BuildCatalogManager(string entityName)
    {
        var refSelf = new NamedType($"СправочникСсылка.{entityName}");
        var objSelf = new NamedType($"СправочникОбъект.{entityName}");
        var selSelf = new NamedType($"СправочникВыборка.{entityName}");
        var refOrUndef = Union2(refSelf, Type.Undefined);

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["НайтиПоКоду"] = Fn(new[] { Type.String }, refOrUndef),
            ["НайтиПоНаименованию"] = Fn(new[] { Type.String, Type.Boolean }, refOrUndef),
            ["НайтиПоРеквизиту"] = Fn(new Type[] { Type.String, Type.Unknown }, refOrUndef),
            ["СоздатьЭлемент"] = Fn(Array.Empty<Type>(), objSelf),
            ["СоздатьГруппу"] = Fn(Array.Empty<Type>(), objSelf),
            ["Выбрать"] = Fn(Array.Empty<Type>(), selSelf),
            ["ПустаяСсылка"] = Fn(Array.Empty<Type>(), refSelf),
            ["ПолучитьСсылку"] = Fn(new[] { Type.Unknown }, refSelf),
        };

        return new RecordType($"СправочникМенеджер.{entityName}",
            Array.Empty<RecordField>(), methods, HasUnknownFields: true);
    }

    private static RecordType BuildCatalogRef(string entityName)
    {
        var refSelf = new NamedType($"СправочникСсылка.{entityName}");
        var objSelf = new NamedType($"СправочникОбъект.{entityName}");

        var fields = new[]
        {
            new RecordField("Наименование", Type.String),
            new RecordField("Код", Type.String),
            new RecordField("Родитель", Union2(refSelf, Type.Undefined)),
            new RecordField("Владелец", Union2(Type.Unknown, Type.Undefined)),
            new RecordField("ЭтоГруппа", Type.Boolean),
            new RecordField("ПометкаУдаления", Type.Boolean),
            new RecordField("Ссылка", refSelf),
            new RecordField("Представление", Type.String),
            new RecordField("УникальныйИдентификатор", Type.String),
        };

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["ПолучитьОбъект"] = Fn(Array.Empty<Type>(),
                Union2(objSelf, Type.Undefined)),
            ["Пустая"] = Fn(Array.Empty<Type>(), Type.Boolean),
        };

        return new RecordType($"СправочникСсылка.{entityName}",
            fields, methods, HasUnknownFields: true);
    }

    private static RecordType BuildCatalogObject(string entityName)
    {
        var refSelf = new NamedType($"СправочникСсылка.{entityName}");
        var objSelf = new NamedType($"СправочникОбъект.{entityName}");

        var fields = new[]
        {
            new RecordField("Наименование", Type.String),
            new RecordField("Код", Type.String),
            new RecordField("Родитель", Union2(refSelf, Type.Undefined)),
            new RecordField("ЭтоГруппа", Type.Boolean),
            new RecordField("ПометкаУдаления", Type.Boolean),
            new RecordField("Ссылка", refSelf),
        };

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["Записать"] = Fn(new[] { Type.Unknown }, Type.Boolean),
            ["Удалить"] = Fn(Array.Empty<Type>(), Type.Boolean),
            ["Прочитать"] = Fn(Array.Empty<Type>(), Type.Boolean),
            ["Скопировать"] = Fn(Array.Empty<Type>(), objSelf),
        };

        return new RecordType($"СправочникОбъект.{entityName}",
            fields, methods, HasUnknownFields: true);
    }

    private static RecordType BuildCatalogSelection(string entityName)
    {
        var refSelf = new NamedType($"СправочникСсылка.{entityName}");

        var fields = new[]
        {
            new RecordField("Наименование", Type.String),
            new RecordField("Код", Type.String),
            new RecordField("Родитель", Union2(refSelf, Type.Undefined)),
            new RecordField("ЭтоГруппа", Type.Boolean),
            new RecordField("ПометкаУдаления", Type.Boolean),
            new RecordField("Ссылка", refSelf),
        };

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["Следующий"] = Fn(Array.Empty<Type>(), Type.Boolean),
        };

        return new RecordType($"СправочникВыборка.{entityName}",
            fields, methods, HasUnknownFields: true);
    }

    // ───────────── Документ ─────────────

    private static RecordType BuildDocumentManager(string entityName)
    {
        var refSelf = new NamedType($"ДокументСсылка.{entityName}");
        var objSelf = new NamedType($"ДокументОбъект.{entityName}");
        var selSelf = new NamedType($"ДокументВыборка.{entityName}");
        var refOrUndef = Union2(refSelf, Type.Undefined);

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["НайтиПоНомеру"] = Fn(new[] { Type.String, Type.Date }, refOrUndef),
            ["СоздатьДокумент"] = Fn(Array.Empty<Type>(), objSelf),
            ["Выбрать"] = Fn(new Type[] { Type.Date, Type.Date, Type.Unknown }, selSelf),
            ["ПустаяСсылка"] = Fn(Array.Empty<Type>(), refSelf),
        };

        return new RecordType($"ДокументМенеджер.{entityName}",
            Array.Empty<RecordField>(), methods, HasUnknownFields: true);
    }

    private static RecordType BuildDocumentRef(string entityName)
    {
        var refSelf = new NamedType($"ДокументСсылка.{entityName}");
        var objSelf = new NamedType($"ДокументОбъект.{entityName}");

        var fields = new[]
        {
            new RecordField("Дата", Type.Date),
            new RecordField("Номер", Type.String),
            new RecordField("Проведен", Type.Boolean),
            new RecordField("ПометкаУдаления", Type.Boolean),
            new RecordField("Ссылка", refSelf),
            new RecordField("Представление", Type.String),
        };

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["ПолучитьОбъект"] = Fn(Array.Empty<Type>(),
                Union2(objSelf, Type.Undefined)),
        };

        return new RecordType($"ДокументСсылка.{entityName}",
            fields, methods, HasUnknownFields: true);
    }

    private static RecordType BuildDocumentObject(string entityName)
    {
        var refSelf = new NamedType($"ДокументСсылка.{entityName}");

        var fields = new[]
        {
            new RecordField("Дата", Type.Date),
            new RecordField("Номер", Type.String),
            new RecordField("Проведен", Type.Boolean),
            new RecordField("ПометкаУдаления", Type.Boolean),
            new RecordField("Ссылка", refSelf),
        };

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["Записать"] = Fn(new[] { Type.Unknown }, Type.Boolean),
            ["Провести"] = Fn(Array.Empty<Type>(), Type.Boolean),
            ["Распровести"] = Fn(Array.Empty<Type>(), Type.Unknown),
            ["Удалить"] = Fn(Array.Empty<Type>(), Type.Boolean),
        };

        return new RecordType($"ДокументОбъект.{entityName}",
            fields, methods, HasUnknownFields: true);
    }

    private static RecordType BuildDocumentSelection(string entityName)
    {
        var refSelf = new NamedType($"ДокументСсылка.{entityName}");

        var fields = new[]
        {
            new RecordField("Дата", Type.Date),
            new RecordField("Номер", Type.String),
            new RecordField("Проведен", Type.Boolean),
            new RecordField("ПометкаУдаления", Type.Boolean),
            new RecordField("Ссылка", refSelf),
        };

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["Следующий"] = Fn(Array.Empty<Type>(), Type.Boolean),
        };

        return new RecordType($"ДокументВыборка.{entityName}",
            fields, methods, HasUnknownFields: true);
    }

    // ───────────── Перечисление ─────────────

    private static RecordType BuildEnumManager(string entityName)
    {
        var refSelf = new NamedType($"ПеречислениеСсылка.{entityName}");

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["ПустаяСсылка"] = Fn(Array.Empty<Type>(), refSelf),
        };

        // Значения (Перечисления.X.Значение1) — metadata, P2-12.
        // ПустаяСсылка — стандартный метод, работает без metadata.
        return new RecordType($"ПеречислениеМенеджер.{entityName}",
            Array.Empty<RecordField>(), methods, HasUnknownFields: true);
    }

    private static RecordType BuildEnumRef(string entityName)
    {
        var refSelf = new NamedType($"ПеречислениеСсылка.{entityName}");

        var fields = new[]
        {
            new RecordField("Ссылка", refSelf),
            new RecordField("Представление", Type.String),
        };

        return new RecordType($"ПеречислениеСсылка.{entityName}",
            fields, new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase),
            HasUnknownFields: true);
    }

    // ───────────── helpers ─────────────

    private static RecordType BuildTabularSection(
    string prefix, string entityName, string tsName)
    {
        // Стандартные методы табличной части. Колонки (Fields) — из metadata
        // (P2-12b, MetadataIndex.Enrich); без metadata — wildcard.
        var entityKind = prefix == "ДокументТабличнаяЧасть" ? "Документ" : "Справочник";
        var rowType = new NamedType($"{entityKind}ТабличнаяЧастьСтрока.{entityName}.{tsName}");
        var self = new NamedType($"{prefix}.{entityName}.{tsName}");

        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["Добавить"] = Fn(Array.Empty<Type>(), rowType),
            ["Очистить"] = Fn(Array.Empty<Type>(), Type.Undefined),
            ["Количество"] = Fn(Array.Empty<Type>(), Type.Number),
            ["Выгрузить"] = Fn(Array.Empty<Type>(), Type.Array(rowType)),
            ["Найти"] = Fn(new[] { Type.Unknown, Type.Unknown }, rowType),
            ["НайтиСтроки"] = Fn(new[] { Type.Unknown }, Type.Array(rowType)),
        };

        return new RecordType($"{prefix}.{entityName}.{tsName}",
            Array.Empty<RecordField>(), methods, HasUnknownFields: true);
    }

    /// <summary>
    /// P2-12c: менеджер регистра — копия методов из общего
    /// "РегистрСведенийМенеджер" / "РегистрНакопленияМенеджер" (из
    /// platform-types.json) + entity-specific СоздатьНаборЗаписей / СоздатьКлючЗаписи.
    ///
    /// Return-типы создателей — NamedType, разворачивается через
    /// MetadataIndex.Enrich (в SemanticAnalyzer.EnrichWithMetadata stub).
    /// </summary>
    private static RecordType BuildRegisterManager(
        string prefix, string entityName, string regKind)
    {
        var fullName = $"{prefix}.{entityName}";

        // Хардкод стандартных методов менеджера регистра. Копирование из
        // PlatformTypeRegistry.TryGet невозможно: BuildRegisterManager
        // вызывается из TypeConversion.FromName внутри PlatformTypeRegistry.Load()
        // → _types ещё не инициализирован → TypeInitializationException.
        //
        // Generic-класс "РегистрСведенийМенеджер" (без .X) по-прежнему доступен
        // через PlatformTypeRegistry — если пользователь напишет
        // `X: РегистрСведенийМенеджер`, получит правильный тип.
        var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["Выбрать"] = new FunctionType(new[] { Type.Unknown }, Type.Unknown),
            ["Записать"] = new FunctionType(new[] { Type.Unknown }, Type.Undefined),
            ["ЗаписатьНабор"] = new FunctionType(new[] { Type.Unknown }, Type.Undefined),
            ["Удалить"] = new FunctionType(new[] { Type.Unknown }, Type.Undefined),
            ["МенеджерЗаписи"] = new FunctionType(Array.Empty<Type>(), Type.Unknown),
            ["ПрочитатьЗапись"] = new FunctionType(
                new[] { Type.Unknown, Type.Unknown }, Type.Boolean),
            ["ЗаписатьЗапись"] = new FunctionType(
                new[] { Type.Unknown, Type.Unknown }, Type.Undefined),
        };
        var fields = new List<RecordField>();

        // Entity-specific создатели.
        methods["СоздатьНаборЗаписей"] = new FunctionType(
            Array.Empty<Type>(),
            new NamedType($"{regKind}НаборЗаписей.{entityName}"));
        methods["СоздатьКлючЗаписи"] = new FunctionType(
            Array.Empty<Type>(),
            new NamedType($"{regKind}КлючЗаписи.{entityName}"));

        return new RecordType(fullName, fields, methods, HasUnknownFields: true);
    }

    private static FunctionType Fn(IReadOnlyList<Type> ps, Type ret) => new(ps, ret);

    private static Type Union2(Type a, Type b) => new UnionType(new[] { a, b });
}