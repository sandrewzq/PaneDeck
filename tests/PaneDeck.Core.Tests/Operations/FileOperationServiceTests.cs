using PaneDeck.Core.Operations;
using Xunit;

namespace PaneDeck.Core.Tests.Operations;

public sealed class FileOperationServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "panedeck-operation-tests",
        Guid.NewGuid().ToString("N"));

    public FileOperationServiceTests()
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
    public async Task CopyFile_WritesContentAndCanUndo()
    {
        var source = NewFile("source.txt", "hello");
        var destination = NewDirectory("destination");
        var service = new FileOperationService();

        var result = await service.CopyAsync([source], destination);

        Assert.False(result.Canceled);
        Assert.Equal(1, result.Completed);
        Assert.Equal("hello", File.ReadAllText(Path.Combine(destination, "source.txt")));
        Assert.True(service.CanUndo);

        var undo = await service.UndoLastAsync();

        Assert.True(undo.Success);
        Assert.False(File.Exists(Path.Combine(destination, "source.txt")));
    }

    [Fact]
    public async Task CopyDirectory_CopiesNestedFilesAndUndoRemovesTree()
    {
        var source = NewDirectory("folder");
        Directory.CreateDirectory(Path.Combine(source, "nested"));
        File.WriteAllText(Path.Combine(source, "a.txt"), "a");
        File.WriteAllText(Path.Combine(source, "nested", "b.txt"), "b");
        var destination = NewDirectory("destination");
        var service = new FileOperationService();

        var result = await service.CopyAsync([source], destination);

        Assert.Equal(1, result.Completed);
        Assert.True(File.Exists(Path.Combine(destination, "folder", "nested", "b.txt")));

        await service.UndoLastAsync();

        Assert.False(Directory.Exists(Path.Combine(destination, "folder")));
    }

    [Fact]
    public async Task CopyConflict_KeepBothCreatesUniqueName()
    {
        var source = NewFile("same.txt", "new");
        var destination = NewDirectory("destination");
        File.WriteAllText(Path.Combine(destination, "same.txt"), "old");
        var service = new FileOperationService();

        var result = await service.CopyAsync([source], destination, new FileOperationOptions
        {
            ResolveConflict = (_, _) => Task.FromResult(ConflictResolution.KeepBoth),
        });

        Assert.Equal(1, result.Completed);
        Assert.Equal("old", File.ReadAllText(Path.Combine(destination, "same.txt")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(destination, "same 副本.txt")));
    }

    [Fact]
    public async Task CopyConflict_ReplaceOverwrites()
    {
        var source = NewFile("same.txt", "new");
        var destination = NewDirectory("destination");
        var target = Path.Combine(destination, "same.txt");
        File.WriteAllText(target, "old");
        var service = new FileOperationService();

        await service.CopyAsync([source], destination, new FileOperationOptions
        {
            ResolveConflict = (_, _) => Task.FromResult(ConflictResolution.Replace),
        });

        Assert.Equal("new", File.ReadAllText(target));
    }

    [Fact]
    public async Task CopyConflict_SkipLeavesTargetAndCountsSkipped()
    {
        var source = NewFile("same.txt", "new");
        var destination = NewDirectory("destination");
        var target = Path.Combine(destination, "same.txt");
        File.WriteAllText(target, "old");
        var service = new FileOperationService();

        var result = await service.CopyAsync([source], destination, new FileOperationOptions
        {
            ResolveConflict = (_, _) => Task.FromResult(ConflictResolution.Skip),
        });

        Assert.Equal(1, result.Skipped);
        Assert.Equal("old", File.ReadAllText(target));
    }

    [Fact]
    public async Task CopyConflict_ApplyToAllIsUsedForFollowingConflicts()
    {
        var firstDirectory = NewDirectory("first");
        var secondDirectory = NewDirectory("second");
        var first = Path.Combine(firstDirectory, "same.txt");
        var second = Path.Combine(secondDirectory, "same.txt");
        File.WriteAllText(first, "one");
        File.WriteAllText(second, "two");
        var destination = NewDirectory("destination");
        File.WriteAllText(Path.Combine(destination, "same.txt"), "old");
        var calls = 0;
        var service = new FileOperationService();

        var result = await service.CopyAsync([first, second], destination, new FileOperationOptions
        {
            ResolveConflict = (_, _) =>
            {
                calls++;
                return Task.FromResult(new ConflictResolution(ConflictAction.KeepBoth, ApplyToAll: true));
            },
        });

        Assert.Equal(2, result.Completed);
        Assert.Equal(1, calls);
        Assert.Equal("one", File.ReadAllText(Path.Combine(destination, "same 副本.txt")));
        Assert.Equal("two", File.ReadAllText(Path.Combine(destination, "same 副本 2.txt")));
    }

    [Fact]
    public async Task MoveFile_CanUndoBackToSource()
    {
        var source = NewFile("move.txt", "content");
        var destination = NewDirectory("destination");
        var service = new FileOperationService();

        var result = await service.MoveAsync([source], destination);

        Assert.Equal(1, result.Completed);
        Assert.False(File.Exists(source));
        Assert.True(File.Exists(Path.Combine(destination, "move.txt")));

        var undo = await service.UndoLastAsync();

        Assert.True(undo.Success);
        Assert.True(File.Exists(source));
        Assert.False(File.Exists(Path.Combine(destination, "move.txt")));
    }

    [Fact]
    public async Task CreateDirectory_ValidatesAndUndoDeletesEmptyFolder()
    {
        var parent = NewDirectory("parent");
        var service = new FileOperationService();

        var invalid = service.CreateDirectory(parent, "bad/name");
        var created = service.CreateDirectory(parent, "新建文件夹");

        Assert.False(invalid.Success);
        Assert.True(created.Success);
        Assert.True(Directory.Exists(created.Path));

        var undo = await service.UndoLastAsync();

        Assert.True(undo.Success);
        Assert.False(Directory.Exists(created.Path));
    }

    [Fact]
    public async Task Trash_MovesToTrashAndUndoRestores()
    {
        var source = NewFile("trash.txt", "content");
        var trashDirectory = NewDirectory("trash");
        var trash = new FakeTrashService(trashDirectory);
        var service = new FileOperationService(trash);

        var result = await service.TrashAsync([source]);

        Assert.Equal(1, result.Completed);
        Assert.False(File.Exists(source));
        Assert.True(File.Exists(Path.Combine(trashDirectory, "trash.txt")));

        var undo = await service.UndoLastAsync();

        Assert.True(undo.Success);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public async Task Copy_CancellationCleansPartialTarget()
    {
        var source = NewFile("large.bin", new string('x', 2 * 1024 * 1024));
        var destination = NewDirectory("destination");
        var service = new FileOperationService();
        using var cts = new CancellationTokenSource();

        var result = await service.CopyAsync(
            [source],
            destination,
            new FileOperationOptions { Progress = new InlineProgress(progress =>
            {
                if (progress.BytesDone > 0)
                {
                    cts.Cancel();
                }
            }) },
            cts.Token);

        Assert.True(result.Canceled);
        Assert.False(File.Exists(Path.Combine(destination, "large.bin")));
    }

    [Fact]
    public async Task Copy_RejectsDestinationInsideSource()
    {
        var source = NewDirectory("folder");
        var nested = Path.Combine(source, "nested");
        var service = new FileOperationService();

        var result = await service.CopyAsync([source], nested);

        Assert.Equal(0, result.Completed);
        Assert.Single(result.Errors);
    }

    private string NewFile(string name, string content)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, content);
        return path;
    }

    private string NewDirectory(string name)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class InlineProgress(Action<OperationProgress> report) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value) => report(value);
    }

    private sealed class FakeTrashService(string trashDirectory) : ITrashService
    {
        public bool TryTrash(string path, out string? trashedPath)
        {
            var target = Path.Combine(trashDirectory, Path.GetFileName(path));
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Move(path, target);
                }
                else
                {
                    File.Move(path, target);
                }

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
