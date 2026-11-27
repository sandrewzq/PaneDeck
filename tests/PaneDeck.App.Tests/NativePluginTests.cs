using PaneDeck.Native;
using Xunit;

namespace PaneDeck.App.Tests;

public sealed class NativePluginTests
{
    [Fact]
    public void NativePlugin_ReportsAbiVersion()
    {
        var plugin = new NativePlugin();

        Assert.True(plugin.IsAvailable);
        Assert.Equal(1, plugin.AbiVersion);
    }

    [Fact]
    public void NativePlugin_ReturnsVolumeFreeBytes()
    {
        var plugin = new NativePlugin();

        Assert.True(plugin.GetFreeBytes("/") > 0);
    }

    [Fact]
    public void NativePlugin_TrashesFile()
    {
        var plugin = new NativePlugin();
        var path = Path.Combine(Path.GetTempPath(), $"panedeck-trash-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, "panedeck");

        try
        {
            Assert.True(plugin.TryTrash(path));
            Assert.False(File.Exists(path));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
