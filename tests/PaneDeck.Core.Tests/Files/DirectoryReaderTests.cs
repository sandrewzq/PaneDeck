using System.Diagnostics;
using PaneDeck.Core.Files;
using Xunit;
using Xunit.Abstractions;

namespace PaneDeck.Core.Tests.Files;

public sealed class DirectoryReaderTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "panedeck-reader-tests",
        Guid.NewGuid().ToString("N"));

    private readonly ITestOutputHelper _output;

    public DirectoryReaderTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException ex)
        {
            Debug.WriteLine(ex.Message);
        }
    }

    [Fact]
    public void Read_DirectoriesFirst_HidesDotFiles_AndSortsByName()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "zeta"));
        Directory.CreateDirectory(Path.Combine(_directory, "Alpha"));
        File.WriteAllText(Path.Combine(_directory, "b.txt"), "b");
        File.WriteAllText(Path.Combine(_directory, "a.txt"), "a");
        File.WriteAllText(Path.Combine(_directory, ".hidden"), "x");

        var entries = DirectoryReader.Read(_directory, includeHidden: false, SortSpec.Default);

        Assert.Equal(["Alpha", "zeta", "a.txt", "b.txt"], entries.Select(e => e.Name));
        Assert.All(entries.Take(2), e => Assert.True(e.IsDirectory));
        Assert.All(entries.Skip(2), e => Assert.False(e.IsDirectory));
    }

    [Fact]
    public void Read_DescendingSize_KeepsDirectoriesFirst()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "dir"));
        File.WriteAllText(Path.Combine(_directory, "small.txt"), "1");
        File.WriteAllText(Path.Combine(_directory, "large.txt"), new string('x', 1024));

        var entries = DirectoryReader.Read(
            _directory,
            includeHidden: false,
            new SortSpec(SortColumn.Size, SortDirection.Descending));

        Assert.Equal("dir", entries[0].Name);
        Assert.Equal("large.txt", entries[1].Name);
        Assert.Equal("small.txt", entries[2].Name);
    }

    [Fact]
    public void Read_TenThousandEntries_CompletesUnderBaseline()
    {
        for (var index = 0; index < 10_000; index++)
        {
            File.WriteAllText(Path.Combine(_directory, $"file-{index:D5}.txt"), string.Empty);
        }

        var stopwatch = Stopwatch.StartNew();
        var entries = DirectoryReader.Read(
            _directory,
            includeHidden: false,
            new SortSpec(SortColumn.Name, SortDirection.Ascending));
        stopwatch.Stop();

        _output.WriteLine($"10,000 项枚举耗时 {stopwatch.ElapsedMilliseconds} ms");
        Assert.Equal(10_000, entries.Count);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromMilliseconds(1500), $"枚举耗时 {stopwatch.Elapsed}");
    }
}
