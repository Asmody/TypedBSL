using System.Collections.Concurrent;

namespace TypedBsl.Compiler.Semantics.Metadata;

public sealed record MetadataAttribute(string Name, Type Type);

public sealed record MetadataTabularSection(
    string Name,
    IReadOnlyList<MetadataAttribute> Columns);

public sealed record MetadataEntity(
    string Kind,
    string Name,
    IReadOnlyList<MetadataAttribute> Attributes,
    IReadOnlyList<string> EnumValues,
    IReadOnlyList<MetadataTabularSection>? TabularSections = null,
    IReadOnlyList<MetadataAttribute>? Dimensions = null,
    IReadOnlyList<MetadataAttribute>? Resources = null)
{
    public IReadOnlyList<MetadataTabularSection> TabularSectionsOrEmpty
        => TabularSections ?? Array.Empty<MetadataTabularSection>();

    public IReadOnlyList<MetadataAttribute> DimensionsOrEmpty
        => Dimensions ?? Array.Empty<MetadataAttribute>();

    public IReadOnlyList<MetadataAttribute> ResourcesOrEmpty
        => Resources ?? Array.Empty<MetadataAttribute>();
}

/// <summary>
/// Индекс метаданных из Configuration.xml + Catalogs/*.xml + Documents/*.xml + Enums/*.xml.
/// Хранит реквизиты и значения перечислений. Используется для обогащения
/// wildcard-RecordType из <see cref="Platform.PlatformTypeFactory"/>.
///
/// Без метаданных wildcard RecordType имеет HasUnknownFields: true (любое поле
/// разрешено). С метаданными — HasUnknownFields: false (typos дают Error).
/// </summary>
public sealed class MetadataIndex
{
    private readonly Dictionary<string, MetadataEntity> _byKindName = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, RecordType> _enrichedCache = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, MetadataEntity> Entities => _byKindName;

    public void Add(MetadataEntity entity)
        => _byKindName[$"{entity.Kind}.{entity.Name}"] = entity;

    public IReadOnlyCollection<string> GetCatalogNames() => GetNames("Catalog");
    public IReadOnlyCollection<string> GetDocumentNames() => GetNames("Document");
    public IReadOnlyCollection<string> GetEnumNames() => GetNames("Enum");

    private IReadOnlyCollection<string> GetNames(string kind)
        => _byKindName.Values
            .Where(e => e.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Name)
            .ToList();

    /// <summary>
    /// Обогащает wildcard-RecordType (СправочникСсылка.X и т.п.) реквизитами
    /// из метаданных. <c>null</c> — тип не платформенный или X не в метаданных.
    ///
    /// <see cref="RecordType.HasUnknownFields"/> = false после обогащения
    /// (полный список реквизитов известен). Typos в именах полей → Error.
    /// </summary>
    public RecordType? Enrich(string qualifiedName, RecordType wildcard)
    {
        if (_enrichedCache.TryGetValue(qualifiedName, out var cached)) return cached;

        var dot = qualifiedName.IndexOf('.');
        if (dot <= 0) return null;
        var prefix = qualifiedName[..dot];
        var entityName = qualifiedName[(dot + 1)..];

        // P2-12c: регистры — НаборЗаписей (D+R+A) и КлючЗаписи (D).
        // КлючЗаписи — Dimensions + стандартные Period/Recorder если есть.
        // НаборЗаписей — Dimensions + Resources + Attributes + стандартные
        // Period/Recorder/Active/LineNumber.
        // Остальные (Менеджер, Выборка, Список) — оставляем wildcard из PlatformTypeFactory.
        if (IsRegisterRecordSet(prefix) || IsRegisterRecordKey(prefix))
        {
            var (regKind, isKey) = ParseRegisterPrefix(prefix, entityName);
            if (regKind is null) return null;

            // entityName для record-типов = "X" (без .Товары).
            if (!_byKindName.TryGetValue($"{regKind}.{entityName}", out var reg)) return null;

            var fields = new List<RecordField>();

            // Стандартные поля набора записей.
            // Периодичность: у AccumulationRegister Period всегда; у InformationRegister
            // зависит от InformationRegisterPeriodicity — не парсим в MVP, HasUnknownFields = true
            // для всего, что не знаем.
            // Для КлючЗаписи — Period (если есть) + Dimensions.

            // Dimensions (всегда).
            foreach (var d in reg.DimensionsOrEmpty)
                fields.Add(new RecordField(d.Name, d.Type));

            if (!isKey)
            {
                // Resources + Attributes (только для НаборЗаписей).
                foreach (var r in reg.ResourcesOrEmpty)
                    fields.Add(new RecordField(r.Name, r.Type));
                foreach (var a in reg.Attributes)
                    fields.Add(new RecordField(a.Name, a.Type));
            }

            // HasUnknownFields: true — стандартные поля (Period, Recorder, Active,
            // LineNumber) не парсим, они могут быть. Typos не ловятся, но и ложных
            // ошибок нет. MVP.
            var rgResult = wildcard with
            {
                Fields = fields,
                HasUnknownFields = true,
            };
            _enrichedCache[qualifiedName] = rgResult;
            return rgResult;
        }

        // P2-12c: менеджер регистра — база из PlatformTypeRegistry +
        // entity-specific создатели. PlatformTypeRegistry.Load уже завершён
        // к моменту Enrich (вызывается из SemanticAnalyzer после Load),
        // рекурсии нет.
        if (prefix is "РегистрСведенийМенеджер" or "РегистрНакопленияМенеджер")
        {
            var regKind = prefix == "РегистрСведенийМенеджер" ? "РегистрСведений" : "РегистрНакопления";
            if (!_byKindName.TryGetValue($"{regKind}.{entityName}", out _)) return null;

            var methods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase);
            var fields = new List<RecordField>();

            if (PlatformTypeRegistry.TryGet($"{regKind}Менеджер", out var baseType))
            {
                foreach (var (name, m) in baseType.Methods)
                    methods[name] = m.Type;
                foreach (var (name, t) in baseType.Properties)
                    fields.Add(new RecordField(name, t));
            }

            // Entity-specific создатели (возвращают NamedType, разворачиваются
            // повторным Enrich через EnrichWithMetadata).
            methods["СоздатьНаборЗаписей"] = new FunctionType(
                Array.Empty<Type>(),
                new NamedType($"{regKind}НаборЗаписей.{entityName}"));
            methods["СоздатьКлючЗаписи"] = new FunctionType(
                Array.Empty<Type>(),
                new NamedType($"{regKind}КлючЗаписи.{entityName}"));

            var regResult = new RecordType(
                $"{prefix}.{entityName}",
                fields,
                methods,
                HasUnknownFields: true);
            _enrichedCache[qualifiedName] = regResult;
            return regResult;
        }

        // ПеречислениеМенеджер.X — значения как fields.
        if (prefix.Equals("ПеречислениеМенеджер", StringComparison.OrdinalIgnoreCase))
        {
            if (!_byKindName.TryGetValue($"Enum.{entityName}", out var enumEntity))
                return null;
            var enumFields = enumEntity.EnumValues
                .Select(v => new RecordField(v, new NamedType($"ПеречислениеСсылка.{entityName}")))
                .ToList();
            var enumEnriched = wildcard with
            {
                Fields = enumFields,
                HasUnknownFields = false,
            };
            _enrichedCache[qualifiedName] = enumEnriched;
            return enumEnriched;
        }

        // Менеджеры (СправочникМенеджер, ДокументМенеджер) — только методы.
        // ПеречислениеСсылка — только Ссылка+Представление (wildcard).
        // Не обогащаем.
        // ТЧ: "ДокументТабличнаяЧасть.X.Y" — fields из metadata.TS[Y].Columns.
        if (prefix is "ДокументТабличнаяЧасть" or "СправочникТабличнаяЧасть")
        {
            var lastDot = entityName.LastIndexOf('.');
            if (lastDot <= 0) return null;
            var ownerName = entityName[..lastDot];
            var tsName = entityName[(lastDot + 1)..];
            var entityKind = prefix == "ДокументТабличнаяЧасть" ? "Document" : "Catalog";
            if (!_byKindName.TryGetValue($"{entityKind}.{ownerName}", out var owner)) return null;
            var ts = owner.TabularSectionsOrEmpty.FirstOrDefault(
                t => t.Name.Equals(tsName, StringComparison.OrdinalIgnoreCase));
            if (ts is null) return null;

            var tsFields = ts.Columns
                .Select(c => new RecordField(c.Name, c.Type))
                .ToList();
            var tsResult = wildcard with { Fields = tsFields, HasUnknownFields = false };
            _enrichedCache[qualifiedName] = tsResult;
            return tsResult;
        }

        var kind = prefix switch
        {
            "СправочникОбъект" => "Catalog",
            "ДокументОбъект" => "Document",
            _ => (string?)null,
        };

        // Ref/Выборка — не обогащаем ТЧ (у ссылки нет ТЧ напрямую).
        // Только Object: ДокументОбъект.X / СправочникОбъект.X — имеют .Товары.
        if (kind is null)
        {
            var kindForRef = prefix switch
            {
                "СправочникСсылка" or "СправочникВыборка" => "Catalog",
                "ДокументСсылка" or "ДокументВыборка" => "Document",
                _ => (string?)null,
            };
            if (kindForRef is null) return null;
            if (!_byKindName.TryGetValue($"{kindForRef}.{entityName}", out var refEntity)) return null;
            var refMerged = new List<RecordField>(wildcard.Fields);
            foreach (var attr in refEntity.Attributes)
            {
                if (refMerged.Any(f => f.Name.Equals(attr.Name, StringComparison.OrdinalIgnoreCase)))
                    continue;
                refMerged.Add(new RecordField(attr.Name, attr.Type));
            }

            // P2-12b: `Ссылка.X.Товары` на сервере — неявный запрос. Тип тот же
            // TableType, что у Объекта. На клиенте — runtime error, но это
            // ограничение execution context, не типов.
            var refTypePrefix = kindForRef == "Document" ? "Документ" : "Справочник";
            var refOwnerRef = new NamedType($"{refTypePrefix}Ссылка.{entityName}");
            foreach (var ts in refEntity.TabularSectionsOrEmpty)
            {
                if (refMerged.Any(f => f.Name.Equals(ts.Name, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var tsType = BuildTabularSectionType(
                    refTypePrefix, entityName, ts, refOwnerRef);
                refMerged.Add(new RecordField(ts.Name, tsType));
            }

            var refResult = wildcard with { Fields = refMerged, HasUnknownFields = false };
            _enrichedCache[qualifiedName] = refResult;
            return refResult;
        }

        if (!_byKindName.TryGetValue($"{kind}.{entityName}", out var entity)) return null;

        var merged = new List<RecordField>(wildcard.Fields);
        foreach (var attr in entity.Attributes)
        {
            if (merged.Any(f => f.Name.Equals(attr.Name, StringComparison.OrdinalIgnoreCase)))
                continue;
            merged.Add(new RecordField(attr.Name, attr.Type));
        }

        // P2-12b: ТЧ как inline TableType в Fields объекта.
        // RowType — стандартные НомерСтроки, Ссылка + колонки ТЧ.
        var kindPrefix = kind == "Document" ? "Документ" : "Справочник";
        var ownerRef = new NamedType($"{kindPrefix}Ссылка.{entityName}");
        foreach (var ts in entity.TabularSectionsOrEmpty)
        {
            if (merged.Any(f => f.Name.Equals(ts.Name, StringComparison.OrdinalIgnoreCase)))
                continue;
            var tsType = BuildTabularSectionType(kindPrefix, entityName, ts, ownerRef);
            merged.Add(new RecordField(ts.Name, tsType));
        }

        var result = wildcard with
        {
            Fields = merged,
            HasUnknownFields = false,
        };
        _enrichedCache[qualifiedName] = result;
        return result;
    }

    private static bool IsRegisterRecordSet(string prefix)
    => prefix.Equals("РегистрСведенийНаборЗаписей", StringComparison.OrdinalIgnoreCase)
    || prefix.Equals("РегистрНакопленияНаборЗаписей", StringComparison.OrdinalIgnoreCase);

    private static bool IsRegisterRecordKey(string prefix)
        => prefix.Equals("РегистрСведенийКлючЗаписи", StringComparison.OrdinalIgnoreCase)
        || prefix.Equals("РегистрНакопленияКлючЗаписи", StringComparison.OrdinalIgnoreCase);

    private static (string? Kind, bool IsKey) ParseRegisterPrefix(string prefix, string entityName)
    {
        var isKey = prefix.EndsWith("КлючЗаписи", StringComparison.OrdinalIgnoreCase);
        var isSet = prefix.EndsWith("НаборЗаписей", StringComparison.OrdinalIgnoreCase);
        if (!isKey && !isSet) return (null, false);

        var kind = prefix.StartsWith("РегистрСведений", StringComparison.OrdinalIgnoreCase)
            ? "InformationRegister"
            : "AccumulationRegister";
        return (kind, isKey);
    }

    /// <summary>
    /// P2-12b: TableType + RowType для табличной части.
    /// <paramref name="kindPrefix"/> — "Документ" / "Справочник" (для имён).
    /// RowType.Name = "ДокументТабличнаяЧастьСтрока.X.TS" (стандарт 1С).
    /// TableType.Name = "ДокументТабличнаяЧасть.X.TS".
    /// </summary>
    private static TableType BuildTabularSectionType(
        string kindPrefix, string entityName, MetadataTabularSection ts, Type ownerRef)
    {
        var tsColumns = ts.Columns
            .Select(c => new RecordField(c.Name, c.Type))
            .ToList();

        var rowFields = new List<RecordField>
        {
            new("НомерСтроки", Type.Number),
            new("Ссылка", ownerRef),
        };
        rowFields.AddRange(tsColumns);

        var rowType = new RecordType(
            $"{kindPrefix}ТабличнаяЧастьСтрока.{entityName}.{ts.Name}",
            rowFields,
            new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase),
            HasUnknownFields: false);

        var tsMethods = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase)
        {
            ["Добавить"] = new FunctionType(Array.Empty<Type>(), rowType),
            ["Очистить"] = new FunctionType(Array.Empty<Type>(), Type.Undefined),
            ["Количество"] = new FunctionType(Array.Empty<Type>(), Type.Number),
            ["Выгрузить"] = new FunctionType(Array.Empty<Type>(),
                new ArrayType(rowType)),
            ["Найти"] = new FunctionType(new[] { Type.Unknown, Type.Unknown }, rowType),
            ["НайтиСтроки"] = new FunctionType(new[] { Type.Unknown },
                new ArrayType(rowType)),
        };

        return new TableType(
            $"{kindPrefix}ТабличнаяЧасть.{entityName}.{ts.Name}",
            tsColumns,
            tsMethods,
            rowType);
    }
}