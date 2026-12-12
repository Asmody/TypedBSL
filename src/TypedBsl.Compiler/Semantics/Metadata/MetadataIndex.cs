using System.Collections.Concurrent;

namespace TypedBsl.Compiler.Semantics.Metadata;

public sealed record MetadataAttribute(string Name, Type Type);

public sealed record MetadataEntity(
    string Kind,                                     // "Catalog", "Document", "Enum"
    string Name,
    IReadOnlyList<MetadataAttribute> Attributes,     // Catalog/Document
    IReadOnlyList<string> EnumValues);               // Enum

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
        var kind = prefix switch
        {
            "СправочникСсылка" or "СправочникОбъект" or "СправочникВыборка" => "Catalog",
            "ДокументСсылка" or "ДокументОбъект" or "ДокументВыборка" => "Document",
            _ => (string?)null,
        };
        if (kind is null) return null;
        if (!_byKindName.TryGetValue($"{kind}.{entityName}", out var entity)) return null;

        var merged = new List<RecordField>(wildcard.Fields);
        foreach (var attr in entity.Attributes)
        {
            if (merged.Any(f => f.Name.Equals(attr.Name, StringComparison.OrdinalIgnoreCase)))
                continue;
            merged.Add(new RecordField(attr.Name, attr.Type));
        }

        var result = wildcard with
        {
            Fields = merged,
            HasUnknownFields = false,
        };
        _enrichedCache[qualifiedName] = result;
        return result;
    }
}