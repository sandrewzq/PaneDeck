using CommunityToolkit.Mvvm.Input;
using PaneDeck.App.ViewModels;
using Xunit;

namespace PaneDeck.App.Tests;

public sealed class PaneViewModelTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "panedeck-vm-tests",
        Guid.NewGuid().ToString("N"));

    public PaneViewModelTests()
    {
        Directory.CreateDirectory(_directory);
    }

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
    public async Task NavigateAsync_ListsDirectoriesFirstAndHidesDotFiles()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "sub"));
        File.WriteAllText(Path.Combine(_directory, "a.txt"), "hello");
        File.WriteAllText(Path.Combine(_directory, ".hidden"), "x");
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);

        await viewModel.NavigateAsync(_directory);

        Assert.Equal(2, viewModel.Entries.Count);
        Assert.True(viewModel.Entries[0].IsDirectory);
        Assert.Equal("sub", viewModel.Entries[0].Name);
        Assert.Equal("a.txt", viewModel.Entries[1].Name);
        Assert.Equal(_directory, viewModel.CurrentPath);
        Assert.Equal("2 项", viewModel.Status);
    }

    [Fact]
    public async Task GoUpCommand_MovesToParentDirectory()
    {
        var child = Path.Combine(_directory, "child");
        Directory.CreateDirectory(child);
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(child);

        await viewModel.GoUpCommand.ExecuteAsync(null);

        Assert.Equal(_directory, viewModel.CurrentPath);
    }

    [Fact]
    public async Task NavigateAsync_MissingDirectory_KeepsCurrentPath()
    {
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        var before = viewModel.CurrentPath;

        await viewModel.NavigateAsync(Path.Combine(_directory, "missing"));

        Assert.Equal(before, viewModel.CurrentPath);
    }
    [Fact]
    public async Task BackAndForward_RestoreVisitedDirectories()
    {
        var first = Path.Combine(_directory, "first");
        var second = Path.Combine(_directory, "second");
        Directory.CreateDirectory(first);
        Directory.CreateDirectory(second);
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);

        await viewModel.NavigateAsync(first);
        await viewModel.NavigateAsync(second);

        await viewModel.BackCommand.ExecuteAsync(null);
        Assert.Equal(first, viewModel.CurrentPath);
        Assert.True(viewModel.CanGoForward);

        await viewModel.ForwardCommand.ExecuteAsync(null);
        Assert.Equal(second, viewModel.CurrentPath);
    }

    [Fact]
    public async Task SortBySize_TogglesDirection()
    {
        File.WriteAllText(Path.Combine(_directory, "small.txt"), "1");
        File.WriteAllText(Path.Combine(_directory, "large.txt"), new string('x', 2048));
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(_directory);

        await viewModel.SortByCommand.ExecuteAsync("Size");
        Assert.Equal("small.txt", viewModel.Entries[0].Name);
        Assert.Equal("large.txt", viewModel.Entries[1].Name);
        Assert.Equal("大小 ↑", viewModel.SizeHeader);
        Assert.Equal("名称", viewModel.NameHeader);

        await viewModel.SortByCommand.ExecuteAsync("Size");
        Assert.Equal("large.txt", viewModel.Entries[0].Name);
        Assert.Equal("大小 ↓", viewModel.SizeHeader);
    }

    [Fact]
    public async Task ToggleHidden_ReloadsWithDotFiles()
    {
        File.WriteAllText(Path.Combine(_directory, ".hidden"), "x");
        File.WriteAllText(Path.Combine(_directory, "visible.txt"), "x");
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(_directory);

        Assert.Single(viewModel.Entries);

        await viewModel.ToggleHiddenCommand.ExecuteAsync(null);

        Assert.Equal(2, viewModel.Entries.Count);
        Assert.True(viewModel.ShowHiddenFiles);
    }

    [Fact]
    public async Task EmptyDirectory_SetsEmptyState()
    {
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(_directory);

        Assert.True(viewModel.IsEmpty);
        Assert.False(viewModel.HasError);
    }

    [Fact]
    public async Task MissingDirectory_SetsErrorAndKeepsPath()
    {
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(_directory);
        var before = viewModel.CurrentPath;

        await viewModel.NavigateAsync(Path.Combine(_directory, "missing"));

        Assert.True(viewModel.HasError);
        Assert.Equal(before, viewModel.CurrentPath);
    }

    [Fact]
    public async Task Rename_MovesFileAndReloads()
    {
        var source = Path.Combine(_directory, "old.txt");
        File.WriteAllText(source, "x");
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(_directory);
        var entry = viewModel.Entries.Single(item => item.Name == "old.txt");
        viewModel.SetSelection([entry]);
        viewModel.BeginRenameCommand.Execute(null);
        entry.EditName = "new.txt";

        await viewModel.CommitRenameAsync(entry);

        Assert.False(File.Exists(source));
        Assert.True(File.Exists(Path.Combine(_directory, "new.txt")));
        Assert.Contains(viewModel.Entries, item => item.Name == "new.txt");
    }

    [Fact]
    public async Task Rename_Conflict_KeepsOriginal()
    {
        var source = Path.Combine(_directory, "old.txt");
        File.WriteAllText(source, "x");
        File.WriteAllText(Path.Combine(_directory, "new.txt"), "y");
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(_directory);
        var entry = viewModel.Entries.Single(item => item.Name == "old.txt");
        viewModel.SetSelection([entry]);
        viewModel.BeginRenameCommand.Execute(null);
        entry.EditName = "new.txt";

        await viewModel.CommitRenameAsync(entry);

        Assert.True(File.Exists(source));
        Assert.Contains("已存在", viewModel.ErrorMessage);
    }

    [Fact]
    public async Task Rename_InvalidName_SetsError()
    {
        var source = Path.Combine(_directory, "old.txt");
        File.WriteAllText(source, "x");
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(_directory);
        var entry = viewModel.Entries.Single(item => item.Name == "old.txt");
        viewModel.SetSelection([entry]);
        viewModel.BeginRenameCommand.Execute(null);
        entry.EditName = "bad/name";

        await viewModel.CommitRenameAsync(entry);

        Assert.True(File.Exists(source));
        Assert.False(string.IsNullOrWhiteSpace(viewModel.ErrorMessage));
    }

    [Fact]
    public async Task Breadcrumbs_ContainRootAndDirectoryNames()
    {
        var child = Path.Combine(_directory, "child");
        Directory.CreateDirectory(child);
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);

        await viewModel.NavigateAsync(child);

        Assert.Equal("/", viewModel.Breadcrumbs[0].Name);
        Assert.Equal("child", viewModel.Breadcrumbs[^1].Name);
        Assert.Equal(child, viewModel.Breadcrumbs[^1].Path);
    }

    [Fact]
    public async Task Selection_ExposesCount()
    {
        File.WriteAllText(Path.Combine(_directory, "a.txt"), "a");
        File.WriteAllText(Path.Combine(_directory, "b.txt"), "b");
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(_directory);

        viewModel.SetSelection(viewModel.Entries);

        Assert.Equal(2, viewModel.Selection.Count);
        Assert.Contains("2", viewModel.SelectionText);
    }

    [Fact]
    public async Task NavigateAsync_LastRequestWins()
    {
        var first = Path.Combine(_directory, "first");
        var second = Path.Combine(_directory, "second");
        Directory.CreateDirectory(first);
        Directory.CreateDirectory(second);
        File.WriteAllText(Path.Combine(first, "a.txt"), "a");
        File.WriteAllText(Path.Combine(second, "b.txt"), "b");
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);

        var firstLoad = viewModel.NavigateAsync(first);
        var secondLoad = viewModel.NavigateAsync(second);
        await Task.WhenAll(firstLoad, secondLoad);

        Assert.Equal(second, viewModel.CurrentPath);
        Assert.Contains(viewModel.Entries, entry => entry.Name == "b.txt");
        Assert.DoesNotContain(viewModel.Entries, entry => entry.Name == "a.txt");
    }


    [Fact]
    public async Task Tabs_NewTabKeepsCurrentPathAndCanSwitchBack()
    {
        var first = Path.Combine(_directory, "first");
        var second = Path.Combine(_directory, "second");
        Directory.CreateDirectory(first);
        Directory.CreateDirectory(second);
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(first);
        await viewModel.NewTabAsync();
        await viewModel.NavigateAsync(second);

        Assert.Equal(2, viewModel.Tabs.Count);
        Assert.Equal(second, viewModel.ActiveTab.Path);
        Assert.Equal(second, viewModel.CurrentPath);

        await viewModel.SelectTabAsync(viewModel.Tabs[0]);

        Assert.Equal(first, viewModel.CurrentPath);
        Assert.Equal(first, viewModel.ActiveTab.Path);
        Assert.True(viewModel.Tabs[0].IsActive);
        Assert.False(viewModel.Tabs[1].IsActive);
    }

    [Fact]
    public async Task Tabs_SwitchRestoresIndependentNavigationHistory()
    {
        var first = Path.Combine(_directory, "first");
        var second = Path.Combine(_directory, "second");
        var third = Path.Combine(_directory, "third");
        Directory.CreateDirectory(first);
        Directory.CreateDirectory(second);
        Directory.CreateDirectory(third);
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(first);
        await viewModel.NavigateAsync(second);

        await viewModel.NewTabAsync();
        await viewModel.NavigateAsync(third);

        await viewModel.SelectTabAsync(viewModel.Tabs[0]);
        await viewModel.BackCommand.ExecuteAsync(null);

        Assert.Equal(first, viewModel.CurrentPath);
        Assert.True(viewModel.CanGoForward);
    }

    [Fact]
    public async Task Tabs_CloseActiveTabSelectsNeighbor()
    {
        var first = Path.Combine(_directory, "first");
        var second = Path.Combine(_directory, "second");
        Directory.CreateDirectory(first);
        Directory.CreateDirectory(second);
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(first);
        await viewModel.NewTabAsync();
        await viewModel.NavigateAsync(second);

        var closing = viewModel.ActiveTab;
        await viewModel.CloseTabAsync(closing);

        Assert.Single(viewModel.Tabs);
        Assert.Equal(first, viewModel.CurrentPath);
        Assert.False(viewModel.Tabs[0].CanClose);
    }

    [Fact]
    public async Task Tabs_SelectByIndex_SwitchesActiveTab()
    {
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NewTabAsync();
        await viewModel.NewTabAsync();

        await viewModel.SelectTabByIndexAsync(0);

        Assert.Equal(0, viewModel.ActiveTabIndex);

        await viewModel.SelectTabByIndexAsync(2);

        Assert.Equal(2, viewModel.ActiveTabIndex);
    }

    [Fact]
    public async Task Tabs_NavigateUpdatesActiveTabHeader()
    {
        var first = Path.Combine(_directory, "first");
        var second = Path.Combine(_directory, "second");
        Directory.CreateDirectory(first);
        Directory.CreateDirectory(second);
        var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
        await viewModel.NavigateAsync(first);
        await viewModel.NewTabAsync();
        await viewModel.NavigateAsync(second);

        Assert.Equal("second", viewModel.ActiveTab.Header);

        await viewModel.SelectTabAsync(viewModel.Tabs[0]);

        Assert.Equal("first", viewModel.ActiveTab.Header);
    }
}
