using TypedBsl.Compiler.Compilation;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class ProjectManifestTests
{
    [Fact]
    public void Empty_Manifest_Parses()
    {
        var m = ProjectManifest.Parse("""{ "version": 1, "modules": [] }""");
        Assert.Equal(1, m.Version);
        Assert.Empty(m.Modules);
    }

    [Fact]
    public void Module_Entry_Parsed()
    {
        var m = ProjectManifest.Parse("""
        {
            "version": 1,
            "modules": [
                {
                    "file": "common/Коллекции.tbsl",
                    "kind": "server-common",
                    "name": "Коллекции"
                }
            ]
        }
        """);
        Assert.Single(m.Modules);
        var e = m.Modules[0];
        Assert.Equal("common/Коллекции.tbsl", e.File);
        Assert.Equal("server-common", e.Kind);
        Assert.Equal("Коллекции", e.Name);
    }

    [Fact]
    public void Config_Path_Parsed_For_Forms()
    {
        var m = ProjectManifest.Parse("""
        {
            "modules": [
                {
                    "file": "forms/ЗаказФорма.tbsl",
                    "kind": "form",
                    "config-path": "Документ.Заказ.Форма"
                }
            ]
        }
        """);
        Assert.Equal("Документ.Заказ.Форма", m.Modules[0].ConfigPath);
    }
}
