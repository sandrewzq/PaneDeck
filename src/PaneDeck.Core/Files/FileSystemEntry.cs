namespace PaneDeck.Core.Files;

public sealed record FileSystemEntry(
    string Name,
    string FullPath,
    bool IsDirectory,
    long Size,
    DateTime Modified,
    bool IsHidden);

public enum SortColumn
{
    Name,
    Kind,
    Size,
    Modified,
}

public enum SortDirection
{
    Ascending,
    Descending,
}

public sealed record SortSpec(SortColumn Column, SortDirection Direction)
{
    public static SortSpec Default { get; } = new(SortColumn.Name, SortDirection.Ascending);

    public SortSpec Toggle(SortColumn column) =>
        Column == column
            ? this with { Direction = Direction == SortDirection.Ascending ? SortDirection.Descending : SortDirection.Ascending }
            : new SortSpec(column, SortDirection.Ascending);
}
