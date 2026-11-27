using System.Text.Json;
using PaneDeck.Core.Layout;
using PaneDeck.Core.Settings;
using Xunit;

namespace PaneDeck.Core.Tests;

public sealed class JsonSessionStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "panedeck-session-tests-" + Guid.NewGuid().ToString("N"));

    public JsonSessionStoreTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void Load_MissingFile_ReturnsNull()
    {
        var store = new JsonSessionStore(Path.Combine(_directory, "session.json"));

        Assert.Null(store.Load());
    }

    [Fact]
    public void SaveAndLoad_TwoWindows_RoundTrips()
    {
        var path = Path.Combine(_directory, "session.json");
        var store = new JsonSessionStore(path);
        var state = new SessionState
        {
            Windows =
            [
                new WindowSession("/tmp", "/Users", 10, 20, 900, 600),
                new WindowSession("/Users", "/Applications", 80, 100, 1000, 700, IsMaximized: true),
            ],
        };

        store.Save(state);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.Windows.Count);
        Assert.Equal("/tmp", loaded.EffectiveWindows[0].LeftPath);
        Assert.Equal(900, loaded.EffectiveWindows[0].Width);
        Assert.True(loaded.EffectiveWindows[1].IsMaximized);
        Assert.False(File.Exists(path + ".tmp"));
    }


    [Fact]
    public void SaveAndLoad_LayoutAndAllPanePaths_RoundTrips()
    {
        var path = Path.Combine(_directory, "session.json");
        var store = new JsonSessionStore(path);
        var state = new SessionState
        {
            Windows =
            [
                new WindowSession(
                    "/tmp",
                    "/Users",
                    Layout: PaneLayout.Quad,
                    PanePaths: ["/tmp", "/Users", "/Applications", "/Volumes"],
                    ActivePaneIndex: 2),
            ],
        };

        store.Save(state);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal(5, loaded.Version);
        var window = Assert.Single(loaded.EffectiveWindows);
        Assert.Equal(PaneLayout.Quad, window.EffectiveLayout);
        Assert.Equal(["/tmp", "/Users", "/Applications", "/Volumes"], window.EffectivePanePaths);
        Assert.Equal(2, window.ActivePaneIndex);
    }

    [Fact]
    public void SaveAndLoad_SplitRatios_RoundTrips()
    {
        var path = Path.Combine(_directory, "session.json");
        var store = new JsonSessionStore(path);
        var state = new SessionState
        {
            Windows =
            [
                new WindowSession(
                    Layout: PaneLayout.Quad,
                    PanePaths: ["/tmp", "/Users", "/Applications", "/Volumes"],
                    ColumnRatio: 0.32,
                    RowRatio: 0.68),
            ],
        };

        store.Save(state);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        var window = Assert.Single(loaded.EffectiveWindows);
        Assert.Equal(0.32, window.EffectiveColumnRatio, 3);
        Assert.Equal(0.68, window.EffectiveRowRatio, 3);
    }

    [Fact]
    public void SaveAndLoad_PaneTabs_RoundTrips()
    {
        var path = Path.Combine(_directory, "session.json");
        var store = new JsonSessionStore(path);
        var state = new SessionState
        {
            Windows =
            [
                new WindowSession(
                    Layout: PaneLayout.Quad,
                    PanePaths: ["/tmp", "/Users", "/Applications", "/Volumes"],
                    ActivePaneIndex: 1,
                    PaneTabs:
                    [
                        ["/tmp", "/Users"],
                        ["/Applications", "/System"],
                        ["/Volumes"],
                        ["/tmp"],
                    ],
                    ActiveTabIndices: [1, 0, 0, 0]),
            ],
        };

        store.Save(state);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        var window = Assert.Single(loaded.EffectiveWindows);
        Assert.Equal(5, loaded.Version);
        Assert.Equal(["/tmp", "/Users"], window.EffectivePaneTabs[0]);
        Assert.Equal(["/Applications", "/System"], window.EffectivePaneTabs[1]);
        Assert.Equal([1, 0, 0, 0], window.EffectiveActiveTabIndices);
    }

    [Fact]
    public void Load_LegacySingleWindowFile_ReturnsOneWindow()
    {
        var path = Path.Combine(_directory, "session.json");
        File.WriteAllText(path, """{"leftPath":"/tmp","rightPath":"/Users"}""");

        var state = new JsonSessionStore(path).Load();

        Assert.NotNull(state);
        var window = Assert.Single(state.EffectiveWindows);
        Assert.Equal("/tmp", window.LeftPath);
        Assert.Equal("/Users", window.RightPath);
        Assert.Equal(PaneLayout.TwoColumns, window.EffectiveLayout);
        Assert.Equal(["/tmp", "/Users"], window.EffectivePanePaths);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsNull()
    {
        var path = Path.Combine(_directory, "session.json");
        File.WriteAllText(path, "{not-json");

        Assert.Null(new JsonSessionStore(path).Load());
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
