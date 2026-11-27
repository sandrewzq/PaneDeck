namespace PaneDeck.Core.Files;

/// <summary>
/// 目录枚举。逐项容错，单条目无权访问不会中断整个目录。
/// 目录始终排在文件之前；排序只在组内生效。
/// </summary>
public static class DirectoryReader
{
    public static Task<IReadOnlyList<FileSystemEntry>> ReadAsync(
        string path,
        bool includeHidden,
        SortSpec sort,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Read(path, includeHidden, sort, cancellationToken), cancellationToken);

    public static IReadOnlyList<FileSystemEntry> Read(
        string path,
        bool includeHidden,
        SortSpec sort,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(sort);

        var result = new List<FileSystemEntry>();
        var index = 0;

        foreach (var item in Directory.EnumerateFileSystemEntries(path))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var info = new FileInfo(item);
                var isDirectory = (info.Attributes & FileAttributes.Directory) != 0;
                var isHidden = info.Name.StartsWith(".", StringComparison.Ordinal);

                if (isHidden && !includeHidden)
                {
                    continue;
                }

                result.Add(new FileSystemEntry(
                    info.Name,
                    info.FullName,
                    isDirectory,
                    isDirectory ? 0 : info.Length,
                    info.LastWriteTime,
                    isHidden));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine($"跳过无法读取的条目 {item}: {ex.Message}");
            }

            if (++index % 256 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        result.Sort((left, right) => Compare(left, right, sort));
        return result;
    }

    private static int Compare(FileSystemEntry left, FileSystemEntry right, SortSpec sort)
    {
        if (left.IsDirectory != right.IsDirectory)
        {
            return left.IsDirectory ? -1 : 1;
        }

        var result = sort.Column switch
        {
            SortColumn.Name => string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase),
            SortColumn.Kind => string.Compare(GetKind(left), GetKind(right), StringComparison.Ordinal),
            SortColumn.Size => left.Size.CompareTo(right.Size),
            SortColumn.Modified => left.Modified.CompareTo(right.Modified),
            _ => 0,
        };

        if (result == 0)
        {
            result = string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase);
        }

        return sort.Direction == SortDirection.Ascending ? result : -result;
    }

    private static string GetKind(FileSystemEntry entry) =>
        entry.IsDirectory
            ? "folder"
            : Path.GetExtension(entry.Name).TrimStart('.').ToLowerInvariant();
}
