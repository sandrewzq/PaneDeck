namespace PaneDeck.Core.Operations;

public enum ConflictAction
{
    Replace,
    KeepBoth,
    Skip,
    Cancel,
}

public sealed record ConflictResolution(ConflictAction Action, bool ApplyToAll = false)
{
    public static ConflictResolution Cancel { get; } = new(ConflictAction.Cancel);
    public static ConflictResolution Skip { get; } = new(ConflictAction.Skip);
    public static ConflictResolution Replace { get; } = new(ConflictAction.Replace);
    public static ConflictResolution KeepBoth { get; } = new(ConflictAction.KeepBoth);
}

public sealed record FileConflict(string SourcePath, string DestinationPath, bool IsDirectory);

public sealed record OperationProgress(
    int CompletedItems,
    int TotalItems,
    long BytesDone,
    long BytesTotal,
    string CurrentPath)
{
    public double Fraction => BytesTotal > 0
        ? Math.Clamp((double)BytesDone / BytesTotal, 0, 1)
        : TotalItems > 0
            ? Math.Clamp((double)CompletedItems / TotalItems, 0, 1)
            : 0;
}

public sealed record OperationError(string Path, string Message);

public sealed record OperationResult(
    int Completed,
    int Skipped,
    int Failed,
    bool Canceled,
    IReadOnlyList<OperationError> Errors)
{
    public int Total => Completed + Skipped + Failed;
}

public sealed record UndoResult(bool Success, string Message);

public sealed record CreateDirectoryResult(bool Success, string? Path, string? Error);

public sealed class FileOperationOptions
{
    public Func<FileConflict, CancellationToken, Task<ConflictResolution>>? ResolveConflict { get; init; }

    public IProgress<OperationProgress>? Progress { get; init; }

    public bool PreserveTimestamps { get; init; } = true;
}

public interface ITrashService
{
    bool TryTrash(string path, out string? trashedPath);
}
