using System.Xml.Linq;

namespace TypedBsl.Compiler.Semantics.Metadata;

/// <summary>
/// Загрузка метаданных из выгрузки Designer:
///   Configuration.xml (root) + Catalogs/*.xml + Documents/*.xml + Enums/*.xml.
///
/// Структура выгрузки:
///   /config/
///     Configuration.xml
///     Catalogs/Номенклатура.xml
///     Catalogs/Номенклатура/... (формы, команды — пропускаем)
///     Documents/ЗаказКлиента.xml
///     Enums/СтатусыЗаказовКлиентов.xml
///
/// EDT (*.mdo) — не поддерживается (P5-21).
/// </summary>
public static class MetadataLoader
{
    private static readonly XNamespace Md = "http://v8.1c.ru/8.3/MDClasses";
    private static readonly XNamespace V8 = "http://v8.1c.ru/8.1/data/core";

    /// <summary>Загрузить все метаданные из корня проекта. <c>null</c> — Configuration.xml не найден.</summary>
    public static MetadataIndex? LoadFromProject(string startDir)
    {
        var configPath = FindConfigurationXml(startDir);
        if (configPath is null) return null;

        var configDir = Path.GetDirectoryName(configPath)!;
        var index = new MetadataIndex();

        LoadDirectory(index, Path.Combine(configDir, "Catalogs"), "Catalog");
        LoadDirectory(index, Path.Combine(configDir, "Documents"), "Document");
        LoadDirectory(index, Path.Combine(configDir, "Enums"), "Enum");

        return index;
    }

    private static string? FindConfigurationXml(string startDir)
    {
        var dir = Path.GetFullPath(startDir);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir, "Configuration.xml");
            if (File.Exists(candidate)) return candidate;
            var parent = Path.GetDirectoryName(dir);
            if (parent == dir) break;
            dir = parent;
        }
        return null;
    }

    private static void LoadDirectory(MetadataIndex index, string dir, string kind)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var file in Directory.EnumerateFiles(dir, "*.xml"))
        {
            try
            {
                var doc = XDocument.Load(file);
                if (kind == "Enum")
                {
                    var enumEntity = ParseEnum(doc, kind);
                    if (enumEntity is not null) index.Add(enumEntity);
                }
                else
                {
                    var entity = ParseEntity(doc, kind);
                    if (entity is not null) index.Add(entity);
                }
            }
            catch
            {
                // Skip: битый XML или не наш формат.
            }
        }
    }

    private static MetadataEntity? ParseEntity(XDocument doc, string kind)
    {
        var root = doc.Root?.Element(Md + kind);
        if (root is null) return null;

        var name = root.Element(Md + "Properties")?.Element(Md + "Name")?.Value;
        if (string.IsNullOrEmpty(name)) return null;

        var attributes = new List<MetadataAttribute>();
        var childObjects = root.Element(Md + "ChildObjects");
        if (childObjects is not null)
        {
            foreach (var attr in childObjects.Elements(Md + "Attribute"))
            {
                var props = attr.Element(Md + "Properties");
                var attrName = props?.Element(Md + "Name")?.Value;
                if (string.IsNullOrEmpty(attrName)) continue;
                var typeElement = props?.Element(Md + "Type");
                var type = MetadataTypeMapper.MapTypeElement(typeElement);
                attributes.Add(new MetadataAttribute(attrName, type));
            }
        }

        return new MetadataEntity(kind, name, attributes, Array.Empty<string>());
    }

    private static MetadataEntity? ParseEnum(XDocument doc, string kind)
    {
        var root = doc.Root?.Element(Md + "Enum");
        if (root is null) return null;

        var name = root.Element(Md + "Properties")?.Element(Md + "Name")?.Value;
        if (string.IsNullOrEmpty(name)) return null;

        var values = new List<string>();
        var childObjects = root.Element(Md + "ChildObjects");
        if (childObjects is not null)
        {
            foreach (var ev in childObjects.Elements(Md + "EnumValue"))
            {
                var valName = ev.Element(Md + "Properties")?.Element(Md + "Name")?.Value;
                if (!string.IsNullOrEmpty(valName)) values.Add(valName);
            }
        }

        return new MetadataEntity(kind, name, Array.Empty<MetadataAttribute>(), values);
    }
}