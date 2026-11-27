using PaneDeck.Core.Files;

namespace PaneDeck.Core.Operations;

/// <summary>
/// 串行文件操作执行器。所有方法在后台线程运行，进度通过 IProgress 回到调用方。
/// 复制/移动按顶层条目计数；字节进度用于大文件。
/// </summary>
public sealed class FileOperationService
{
    private const int BufferSize = 128 * 1024;

    private readonly ITrashService? _trash;
    private readonly object _undoGate = new();
    private readonly Stack<UndoAction> _undo = new();

    public FileOperationService(ITrashService? trash = null)
    {
        _trash = trash;
    }

    public bool CanUndo
    {
        get
        {
            lock (_undoGate)
            {
                return _undo.Count > 0;
            }
        }
    }

    public string? UndoDescription
    {
        get
        {
            lock (_undoGate)
            {
                return _undo.Count == 0 ? null : _undo.Peek().Description;
            }
        }
    }

    public Task<OperationResult> CopyAsync(
        IReadOnlyList<string> sources,
        string destinationDirectory,
        FileOperationOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(
            () => TransferAsync(sources, destinationDirectory, move: false, options ?? new FileOperationOptions(), cancellationToken),
            cancellationToken);

    public Task<OperationResult> MoveAsync(
        IReadOnlyList<string> sources,
        string destinationDirectory,
        FileOperationOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(
            () => TransferAsync(sources, destinationDirectory, move: true, options ?? new FileOperationOptions(), cancellationToken),
            cancellationToken);

    public Task<OperationResult> TrashAsync(
        IReadOnlyList<string> paths,
        IProgress<OperationProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => TrashCore(paths, progress, cancellationToken), cancellationToken);

    public CreateDirectoryResult CreateDirectory(string parentDirectory, string name)
    {
        var validation = NameValidator.Validate(name);
        if (!validation.IsValid)
        {
            return new CreateDirectoryResult(false, null, validation.Error);
        }

        if (!Directory.Exists(parentDirectory))
        {
            return new CreateDirectoryResult(false, null, "父目录不存在");
        }

        var target = System.IO.Path.Combine(parentDirectory, name.Trim());
        if (File.Exists(target) || Directory.Exists(target))
        {
            return new CreateDirectoryResult(false, null, "同名文件或文件夹已存在");
        }

        try
        {
            Directory.CreateDirectory(target);
            PushUndo($"新建文件夹 {name}", _ =>
            {
                if (Directory.Exists(target) && !Directory.EnumerateFileSystemEntries(target).Any())
                {
                    Directory.Delete(target);
                }
                else
                {
                    throw new IOException("文件夹不是空的，未删除");
                }

                return Task.CompletedTask;
            });
            return new CreateDirectoryResult(true, target, null);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            return new CreateDirectoryResult(false, null, ex.Message);
        }
    }

    /// <summary>记录一次外部完成的重命名，供 ⌘Z 撤销。</summary>
    public void RecordRename(string oldPath, string newPath)
    {
        PushUndo($"重命名 {System.IO.Path.GetFileName(newPath)}", _ =>
        {
            if (File.Exists(newPath) || Directory.Exists(newPath))
            {
                if (File.Exists(oldPath) || Directory.Exists(oldPath))
                {
                    throw new IOException("原路径已被占用");
                }

                MoveEntry(newPath, oldPath);
            }

            return Task.CompletedTask;
        });
    }

    public async Task<UndoResult> UndoLastAsync(CancellationToken cancellationToken = default)
    {
        UndoAction? action;
        lock (_undoGate)
        {
            action = _undo.Count == 0 ? null : _undo.Pop();
        }

        if (action is null)
        {
            return new UndoResult(false, "没有可撤销的操作");
        }

        try
        {
            await action.Run(cancellationToken).ConfigureAwait(false);
            return new UndoResult(true, $"已撤销：{action.Description}");
        }
        catch (Exception ex) when (IsFileError(ex) || ex is InvalidOperationException or OperationCanceledException)
        {
            lock (_undoGate)
            {
                _undo.Push(action);
            }

            return new UndoResult(false, $"撤销失败：{ex.Message}");
        }
    }

    private async Task<OperationResult> TransferAsync(
        IReadOnlyList<string> sources,
        string destinationDirectory,
        bool move,
        FileOperationOptions options,
        CancellationToken cancellationToken)
    {
        var errors = new List<OperationError>();
        var created = new List<string>();
        var moved = new List<(string Source, string Target)>();
        var completed = 0;
        var skipped = 0;
        var total = sources.Count;
        var bytesDone = 0L;
        var bytesTotal = 0L;
        var applyAll = (ConflictAction?)null;

        if (!Directory.Exists(destinationDirectory))
        {
            return new OperationResult(0, 0, total, false,
                [new OperationError(destinationDirectory, "目标目录不存在")]);
        }

        foreach (var source in sources)
        {
            bytesTotal += GetSize(source);
        }

        void Report(string path) => options.Progress?.Report(
            new OperationProgress(completed + skipped, total, bytesDone, bytesTotal, path));

        try
        {
            foreach (var source in sources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Report(source);

                if (!File.Exists(source) && !Directory.Exists(source))
                {
                    errors.Add(new OperationError(source, "源文件不存在"));
                    continue;
                }

                var name = System.IO.Path.GetFileName(source.TrimEnd('/'));
                if (string.IsNullOrEmpty(name))
                {
                    errors.Add(new OperationError(source, "无法操作根目录"));
                    continue;
                }

                if (IsSameOrSubPath(destinationDirectory, source))
                {
                    errors.Add(new OperationError(source, "不能复制或移动到自身内部"));
                    continue;
                }

                var target = System.IO.Path.Combine(destinationDirectory, name);
                if (PathsEqual(source, target))
                {
                    errors.Add(new OperationError(source, "源和目标相同"));
                    continue;
                }

                var existed = File.Exists(target) || Directory.Exists(target);
                if (existed)
                {
                    var resolution = applyAll is { } fixedAction
                        ? new ConflictResolution(fixedAction)
                        : await ResolveConflictAsync(
                            new FileConflict(source, target, Directory.Exists(source)),
                            options,
                            cancellationToken).ConfigureAwait(false);
                    var action = resolution.Action;
                    if (resolution.ApplyToAll && action != ConflictAction.Cancel)
                    {
                        applyAll = action;
                    }

                    if (action == ConflictAction.Cancel)
                    {
                        throw new OperationCanceledException(cancellationToken);
                    }

                    if (action == ConflictAction.Skip)
                    {
                        skipped++;
                        Report(source);
                        continue;
                    }

                    if (action == ConflictAction.KeepBoth)
                    {
                        target = MakeUniquePath(target);
                        existed = false;
                    }
                    else
                    {
                        DeletePath(target, recursive: true);
                    }
                }

                try
                {
                    if (move)
                    {
                        MoveEntry(source, target);
                        moved.Add((source, target));
                    }
                    else
                    {
                        CopyEntry(source, target, options, cancellationToken, ref bytesDone, total, bytesTotal, Report);
                        created.Add(target);
                    }

                    completed++;
                    Report(source);
                }
                catch (OperationCanceledException)
                {
                    if (!move && !existed)
                    {
                        TryDelete(target);
                    }

                    throw;
                }
                catch (Exception ex) when (IsFileError(ex))
                {
                    if (!move && !existed)
                    {
                        TryDelete(target);
                    }

                    errors.Add(new OperationError(source, ex.Message));
                }
            }
        }
        catch (OperationCanceledException)
        {
            PushUndoForTransfer(move, created, moved);
            return new OperationResult(completed, skipped, errors.Count, true, errors);
        }

        PushUndoForTransfer(move, created, moved);
        return new OperationResult(completed, skipped, errors.Count, false, errors);
    }

    private async Task<ConflictResolution> ResolveConflictAsync(
        FileConflict conflict,
        FileOperationOptions options,
        CancellationToken cancellationToken)
    {
        if (options.ResolveConflict is null)
        {
            return ConflictResolution.Skip;
        }

        return await options.ResolveConflict(conflict, cancellationToken).ConfigureAwait(false);
    }

    private void PushUndoForTransfer(bool move, List<string> created, List<(string Source, string Target)> moved)
    {
        if (created.Count > 0)
        {
            var paths = created.ToArray();
            PushUndo($"复制 {paths.Length} 项", _ =>
            {
                foreach (var path in paths)
                {
                    DeletePath(path, recursive: true);
                }

                return Task.CompletedTask;
            });
        }

        if (moved.Count > 0)
        {
            var pairs = moved.ToArray();
            PushUndo($"移动 {pairs.Length} 项", _ =>
            {
                foreach (var (source, target) in pairs.Reverse())
                {
                    if (File.Exists(target) || Directory.Exists(target))
                    {
                        MoveEntry(target, source);
                    }
                }

                return Task.CompletedTask;
            });
        }
    }

    private void CopyEntry(
        string source,
        string target,
        FileOperationOptions options,
        CancellationToken cancellationToken,
        ref long bytesDone,
        int completed,
        long bytesTotal,
        Action<string> report)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Directory.Exists(source))
        {
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException("暂不复制符号链接目录");
            }

            Directory.CreateDirectory(target);
            foreach (var child in Directory.EnumerateFileSystemEntries(source))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var childTarget = System.IO.Path.Combine(target, System.IO.Path.GetFileName(child));
                CopyEntry(child, childTarget, options, cancellationToken, ref bytesDone, completed, bytesTotal, report);
            }

            if (options.PreserveTimestamps)
            {
                Directory.SetLastWriteTimeUtc(target, Directory.GetLastWriteTimeUtc(source));
            }

            return;
        }

        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize);
        using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize);
        var buffer = new byte[BufferSize];
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            output.Write(buffer, 0, read);
            bytesDone += read;
            options.Progress?.Report(new OperationProgress(
                completed, 1, bytesDone, bytesTotal, System.IO.Path.GetFileName(source)));
        }

        output.Flush(flushToDisk: false);
        if (options.PreserveTimestamps)
        {
            File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(source));
        }
    }

    private static void MoveEntry(string source, string target)
    {
        if (Directory.Exists(source))
        {
            try
            {
                Directory.Move(source, target);
            }
            catch (IOException)
            {
                CopyDirectoryFallback(source, target);
                Directory.Delete(source, recursive: true);
            }

            return;
        }

        try
        {
            File.Move(source, target);
        }
        catch (IOException)
        {
            File.Copy(source, target);
            File.Delete(source);
        }
    }

    private static void CopyDirectoryFallback(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var child in Directory.EnumerateFileSystemEntries(source))
        {
            var childTarget = System.IO.Path.Combine(target, System.IO.Path.GetFileName(child));
            if (Directory.Exists(child))
            {
                CopyDirectoryFallback(child, childTarget);
            }
            else
            {
                File.Copy(child, childTarget);
            }
        }
    }

    private OperationResult TrashCore(
        IReadOnlyList<string> paths,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken)
    {
        var errors = new List<OperationError>();
        var trashed = new List<(string Original, string Trash)>();
        var completed = 0;
        var total = paths.Count;

        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new OperationProgress(completed, total, 0, total, path));
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                errors.Add(new OperationError(path, "文件不存在"));
                continue;
            }

            if (_trash is null || !_trash.TryTrash(path, out var trashedPath))
            {
                errors.Add(new OperationError(path, "移入废纸篓失败（原生层不可用或系统拒绝）"));
                continue;
            }

            if (!string.IsNullOrEmpty(trashedPath))
            {
                trashed.Add((path, trashedPath));
            }

            completed++;
        }

        if (trashed.Count > 0)
        {
            var pairs = trashed.ToArray();
            PushUndo($"移入废纸篓 {pairs.Length} 项", _ =>
            {
                foreach (var (original, trash) in pairs.Reverse())
                {
                    if (File.Exists(trash) || Directory.Exists(trash))
                    {
                        MoveEntry(trash, original);
                    }
                }

                return Task.CompletedTask;
            });
        }

        return new OperationResult(completed, 0, errors.Count, false, errors);
    }

    private void PushUndo(string description, Func<CancellationToken, Task> action)
    {
        lock (_undoGate)
        {
            _undo.Push(new UndoAction(description, action));
        }
    }

    private static void DeletePath(string path, bool recursive)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive);
        }
        else if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            DeletePath(path, recursive: true);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            // 清理失败不覆盖原始错误。
        }
    }

    private static string MakeUniquePath(string target)
    {
        var directory = System.IO.Path.GetDirectoryName(target) ?? string.Empty;
        var name = System.IO.Path.GetFileNameWithoutExtension(target);
        var extension = System.IO.Path.GetExtension(target);
        for (var index = 1; index < 10_000; index++)
        {
            var candidate = System.IO.Path.Combine(
                directory,
                index == 1 ? $"{name} 副本{extension}" : $"{name} 副本 {index}{extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return System.IO.Path.Combine(directory, $"{name} 副本 {Guid.NewGuid():N}{extension}");
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(
            System.IO.Path.GetFullPath(left).TrimEnd(System.IO.Path.DirectorySeparatorChar),
            System.IO.Path.GetFullPath(right).TrimEnd(System.IO.Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);

    private static bool IsSameOrSubPath(string candidate, string parent)
    {
        var fullCandidate = System.IO.Path.GetFullPath(candidate)
            .TrimEnd(System.IO.Path.DirectorySeparatorChar);
        var fullParent = System.IO.Path.GetFullPath(parent)
            .TrimEnd(System.IO.Path.DirectorySeparatorChar);
        return fullCandidate.Equals(fullParent, StringComparison.OrdinalIgnoreCase) ||
               fullCandidate.StartsWith(fullParent + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static long GetSize(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                return new FileInfo(path).Length;
            }

            if (!Directory.Exists(path))
            {
                return 0;
            }

            var total = 0L;
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                total += new FileInfo(file).Length;
            }

            return total;
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            return 0;
        }
    }

    private static bool IsFileError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or PathTooLongException;

    private sealed record UndoAction(string Description, Func<CancellationToken, Task> Run);
}
