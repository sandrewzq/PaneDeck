using Xunit;

namespace PaneDeck.App.Tests;

public sealed class AppAssemblyTests
{
    [Fact]
    public void AssemblyVersion_MatchesReleaseVersion()
    {
        var version = typeof(PaneDeck.App.App).Assembly.GetName().Version;

        Assert.Equal(new Version(0, 5, 1, 0), version);
    }
}
