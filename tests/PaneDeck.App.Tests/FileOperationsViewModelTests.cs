using PaneDeck.App.Services;
using PaneDeck.App.ViewModels;
using PaneDeck.Core.Operations;
using Xunit;

namespace PaneDeck.App.Tests;

public sealed class FileOperationsViewModelTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "panedeck-vm-operations",
        Guid.NewGuid().ToString("N"));

    public FileOperationsViewModelTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    [Fact]
    public async Task CopyPaste_CopiesSelectedFileToActivePane()
    {
        var sourceDirectory = NewDirectory("source");
        var targetDirectory = NewDirectory("target");
        var source = Path.Combine(sourceDirectory, "file.txt");
        await File.WriteAllTextAsync(source, "content");
        var pane = NewPane();

        await pane.NavigateAsync(sourceDirectory);
        pane.SetSelection([pane.Entries.Single(entry => entry.Name == "file.txt")]);
        pane.CopySelectionCommand.Execute(null);
        await pane.NavigateAsync(targetDirectory);

        await pane.PasteAsync();

        Assert.True(File.Exists(Path.Combine(targetDirectory, "file.txt")));
        Assert.Equal("content", await File.ReadAllTextAsync(Path.Combine(targetDirectory, "file.txt")));
    }

    [Fact]
    public async Task NewFolder_CreatesAndSelectsFolder()
    {
        var dialogs = new FakeDialogs { Name = "新目录" };
        var pane = NewPane(dialogs: dialogs);
        await pane.NavigateAsync(_root);

        await pane.NewFolderAsync();

        Assert.True(Directory.Exists(Path.Combine(_root, "新目录")));
        Assert.Equal("新目录", pane.SelectedEntry?.Name);
    }

    [Fact]
    public async Task Delete_TrashesAndUndoRestores()
    {
        var sourceDirectory = NewDirectory("source");
        var source = Path.Combine(sourceDirectory, "delete.txt");
        await File.WriteAllTextAsync(source, "content");
        var trashDirectory = NewDirectory("trash");
        var operations = new FileOperationService(new FakeTrashService(trashDirectory));
        var pane = NewPane(operations: operations, dialogs: new FakeDialogs { Confirm = true });
        await pane.NavigateAsync(sourceDirectory);
        pane.SetSelection([pane.Entries.Single(entry => entry.Name == "delete.txt")]);

        await pane.DeleteSelectionAsync();

        Assert.False(File.Exists(source));
        Assert.True(File.Exists(Path.Combine(trashDirectory, "delete.txt")));

        await pane.UndoAsync();

        Assert.True(File.Exists(source));
    }

    [Fact]
    public async Task DropAsync_MovesFileAndRaisesFilesChanged()
    {
        var sourceDirectory = NewDirectory("drop-source");
        var targetDirectory = NewDirectory("drop-target");
        var source = Path.Combine(sourceDirectory, "dragged.txt");
        await File.WriteAllTextAsync(source, "move me");
        var pane = NewPane();
        var changed = 0;
        pane.FilesChanged += (_, _) => changed++;
        await pane.NavigateAsync(sourceDirectory);

        await pane.DropAsync([source], targetDirectory, copy: false);

        Assert.False(File.Exists(source));
        Assert.True(File.Exists(Path.Combine(targetDirectory, "dragged.txt")));
        Assert.True(changed > 0);
    }

    [Fact]
    public async Task DropAsync_CopyKeepsSource()
    {
        var sourceDirectory = NewDirectory("drop-copy-source");
        var targetDirectory = NewDirectory("drop-copy-target");
        var source = Path.Combine(sourceDirectory, "copy.txt");
        await File.WriteAllTextAsync(source, "copy me");
        var pane = NewPane();
        await pane.NavigateAsync(sourceDirectory);

        await pane.DropAsync([source], targetDirectory, copy: true);

        Assert.True(File.Exists(source));
        Assert.True(File.Exists(Path.Combine(targetDirectory, "copy.txt")));
    }

    private PaneViewModel NewPane(
        FileOperationService? operations = null,
        FakeDialogs? dialogs = null) =>
        new("PANE 1", showHiddenFiles: false, icons: null, operations: operations ?? new FileOperationService(), dialogs: dialogs);

    private string NewDirectory(string name)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class FakeDialogs : IFileDialogService
    {
        public string? Name { get; init; }

        public bool Confirm { get; init; }

        public Task<string?> PromptForNameAsync(string title, string prompt, string initialValue) =>
            Task.FromResult(Name);

        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(Confirm);

        public Task<ConflictResolution> ResolveConflictAsync(FileConflict conflict) =>
            Task.FromResult(ConflictResolution.KeepBoth);
    }

    private sealed class FakeTrashService(string trashDirectory) : ITrashService
    {
        public bool TryTrash(string path, out string? trashedPath)
        {
            var target = Path.Combine(trashDirectory, Path.GetFileName(path));
            try
            {
                File.Move(path, target);
                trashedPath = target;
                return true;
            }
            catch (IOException)
            {
                trashedPath = null;
                return false;
            }
        }
    }
}
