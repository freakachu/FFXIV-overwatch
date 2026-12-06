using System.IO.Compression;
using System.Text.Json;

namespace ChildSafety.Tests;

public class PluginNameTests
{
    [Fact]
    public void Install_name_is_overwatch_and_command_is_overwatch()
    {
        var root = RepoRoot();
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "src", "ChildSafety", "ChildSafety.json")));
        Assert.Equal("overwatch", manifest.RootElement.GetProperty("Name").GetString());

        using var master = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "pluginmaster.json")));
        var entry = master.RootElement[0];
        Assert.Equal("overwatch", entry.GetProperty("Name").GetString());
        Assert.Equal("ChildSafety", entry.GetProperty("InternalName").GetString());

        var plugin = File.ReadAllText(Path.Combine(root, "src", "ChildSafety", "Plugin.cs"));
        Assert.Contains("\"/overwatch\"", plugin, StringComparison.Ordinal);
        Assert.DoesNotContain("/childsafety", plugin, StringComparison.OrdinalIgnoreCase);

        var window = File.ReadAllText(Path.Combine(root, "src", "ChildSafety", "ConfigWindow.cs"));
        Assert.Contains("\"overwatch\"", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Child Safety", window, StringComparison.Ordinal);

        using var zip = ZipFile.OpenRead(Path.Combine(root, "plugins", "ChildSafety", "latest.zip"));
        var packed = zip.GetEntry("ChildSafety.json") ?? throw new InvalidOperationException("ChildSafety.json missing from latest.zip");
        using var packedJson = JsonDocument.Parse(new StreamReader(packed.Open()).ReadToEnd());
        Assert.Equal("overwatch", packedJson.RootElement.GetProperty("Name").GetString());
        Assert.Equal("1.0.2.0", packedJson.RootElement.GetProperty("AssemblyVersion").GetString());
        Assert.DoesNotContain("terms of service", packedJson.RootElement.GetProperty("Description").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "pluginmaster.json"))
                && File.Exists(Path.Combine(dir.FullName, "ChildSafety.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
