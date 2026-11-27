using PaneDeck.App.Services;
using PaneDeck.App.ViewModels;
using PaneDeck.Core.Layout;
using PaneDeck.Core.Settings;
using Xunit;

namespace PaneDeck.App.Tests;

public sealed class WindowIndependenceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "panedeck-window-" + Guid.NewGuid().ToString("N"));

    public WindowIndependenceTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "first"));
        Directory.CreateDirectory(Path.Combine(_root, "second"));
    }

    [Fact]
    public async Task TwoViewModels_KeepIndependentPathsAndTitles()
    {
        var firstRoot = Path.GetFullPath(Path.Combine(_root, "first"));
        var secondRoot = Path.GetFullPath(Path.Combine(_root, "second"));
        var store = new JsonSettingsStore(Path.Combine(_root, "settings.json"));
        var first = new MainWindowViewModel(store, NullIconProvider.Instance)
        {
            WindowNumber = 1,
        };
        var second = new MainWindowViewModel(store, NullIconProvider.Instance)
        {
            WindowNumber = 2,
        };

        await first.InitializeAsync(new WindowSession(firstRoot, firstRoot));
        await second.InitializeAsync(new WindowSession(secondRoot, secondRoot));

        Assert.Equal(firstRoot, first.Panes[0].CurrentPath);
        Assert.Equal(secondRoot, second.Panes[0].CurrentPath);
        Assert.Equal(PaneLayout.TwoColumns, first.Layout);
        Assert.Equal(2, first.VisiblePanes.Count);
        Assert.StartsWith("PaneDeck — ", first.Title, StringComparison.Ordinal);
        Assert.Contains("（窗口 2）", second.Title, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LayoutSwitch_ShowsRequestedRegionsAndKeepsPanePaths()
    {
        var paths = Enumerable.Range(1, 4)
            .Select(index =>
            {
                var path = Path.Combine(_root, "pane-" + index);
                Directory.CreateDirectory(path);
                return Path.GetFullPath(path);
            })
            .ToArray();
        var store = new JsonSettingsStore(Path.Combine(_root, "settings.json"));
        var viewModel = new MainWindowViewModel(store, NullIconProvider.Instance);

        await viewModel.InitializeAsync(new WindowSession(
            paths[0],
            paths[1],
            Layout: PaneLayout.Quad,
            PanePaths: paths,
            ActivePaneIndex: 2));

        Assert.Equal(PaneLayout.Quad, viewModel.Layout);
        Assert.Equal(4, viewModel.VisiblePanes.Count);
        Assert.Equal(paths[2], viewModel.ActivePane.CurrentPath);
        Assert.Equal(2, viewModel.ActivePaneIndex);

        viewModel.SetLayoutCommand.Execute("Single");
        Assert.Equal(PaneLayout.Single, viewModel.Layout);
        Assert.Single(viewModel.VisiblePanes);
        Assert.Equal(paths[0], viewModel.ActivePane.CurrentPath);

        viewModel.SetLayoutCommand.Execute("TwoRows");
        Assert.Equal(PaneLayout.TwoRows, viewModel.Layout);
        Assert.Equal(2, viewModel.VisiblePanes.Count);
        Assert.Equal(1, viewModel.LayoutColumns);
        Assert.Equal(2, viewModel.LayoutRows);

        viewModel.SetLayoutCommand.Execute("Quad");
        Assert.Equal(4, viewModel.VisiblePanes.Count);
        Assert.Equal(paths[0], viewModel.Panes[0].CurrentPath);
        Assert.Equal(paths[3], viewModel.Panes[3].CurrentPath);
    }


    [Fact]
    public async Task DirectionalNavigation_MovesActivePaneAcrossGrid()
    {
        var paths = Enumerable.Range(1, 4)
            .Select(index =>
            {
                var path = Path.Combine(_root, "nav-" + index);
                Directory.CreateDirectory(path);
                return Path.GetFullPath(path);
            })
            .ToArray();
        var store = new JsonSettingsStore(Path.Combine(_root, "settings.json"));
        var viewModel = new MainWindowViewModel(store, NullIconProvider.Instance);
        await viewModel.InitializeAsync(new WindowSession(
            paths[0],
            paths[1],
            Layout: PaneLayout.Quad,
            PanePaths: paths,
            ActivePaneIndex: 0));

        viewModel.ActivatePaneInDirection(1, 0);
        Assert.Equal(1, viewModel.ActivePaneIndex);

        viewModel.ActivatePaneInDirection(0, 1);
        Assert.Equal(3, viewModel.ActivePaneIndex);

        viewModel.ActivateNextPane();
        Assert.Equal(0, viewModel.ActivePaneIndex);

        viewModel.ActivatePreviousPane();
        Assert.Equal(3, viewModel.ActivePaneIndex);
    }

    [Fact]
    public async Task ActivatingPane_SwitchesActivePaneAndBorderState()
    {
        var store = new JsonSettingsStore(Path.Combine(_root, "settings.json"));
        var viewModel = new MainWindowViewModel(store, NullIconProvider.Instance);
        await viewModel.InitializeAsync(new WindowSession(_root, _root, Layout: PaneLayout.Quad));

        viewModel.Panes[1].Activate();

        Assert.Same(viewModel.Panes[1], viewModel.ActivePane);
        Assert.True(viewModel.Panes[1].IsActive);
        Assert.False(viewModel.Panes[0].IsActive);
        Assert.Equal(1, viewModel.ActivePaneIndex);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
