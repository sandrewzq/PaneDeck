using Xunit;

using PaneDeck.Core.Settings;

namespace PaneDeck.Core.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "panedeck-tests",
        Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var store = NewStore();

        var settings = store.Load();

        Assert.Equal(1, settings.SchemaVersion);
        Assert.False(settings.ShowHiddenFiles);
        Assert.True(settings.RestoreSession);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = NewStore();
        var expected = new AppSettings
        {
            ShowHiddenFiles = true,
            FontSize = 15,
            DefaultView = "grid",
        };

        store.Save(expected);
        var actual = store.Load();

        Assert.True(actual.ShowHiddenFiles);
        Assert.Equal(15, actual.FontSize);
        Assert.Equal("grid", actual.DefaultView);
    }

    [Fact]
    public void Save_DoesNotLeaveTempFile()
    {
        var store = NewStore();

        store.Save(new AppSettings());

        Assert.False(File.Exists(store.Path + ".tmp"));
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaultsAndBacksUp()
    {
        var store = NewStore();
        Directory.CreateDirectory(_directory);
        File.WriteAllText(store.Path, "{ not json");

        var settings = store.Load();

        Assert.Equal(1, settings.SchemaVersion);
        Assert.Single(Directory.GetFiles(_directory, "settings.json.corrupt-*"));
    }

    private JsonSettingsStore NewStore() =>
        new(Path.Combine(_directory, "settings.json"));
}
