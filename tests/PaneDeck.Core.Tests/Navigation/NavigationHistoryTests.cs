using PaneDeck.Core.Navigation;
using Xunit;

namespace PaneDeck.Core.Tests.Navigation;

public sealed class NavigationHistoryTests
{
    [Fact]
    public void Push_ClearsForwardStack()
    {
        var history = new NavigationHistory();
        history.Reset("/a");
        history.Push("/b");
        history.Push("/c");

        var back = history.PeekBack();
        Assert.Equal("/b", back);
        Assert.True(history.MoveBack("/b"));
        Assert.Equal("/b", history.Current);
        Assert.True(history.CanGoForward);

        history.Push("/d");
        Assert.False(history.CanGoForward);
        Assert.Equal("/d", history.Current);
    }

    [Fact]
    public void MoveBack_And_MoveForward_RestoreOrder()
    {
        var history = new NavigationHistory();
        history.Reset("/a");
        history.Push("/b");
        history.Push("/c");

        Assert.True(history.MoveBack("/b"));
        Assert.Equal("/b", history.Current);
        Assert.Equal("/c", history.PeekForward());

        Assert.True(history.MoveForward("/c"));
        Assert.Equal("/c", history.Current);
        Assert.Equal("/b", history.PeekBack());
    }

    [Fact]
    public void MoveBack_WithWrongTarget_DoesNothing()
    {
        var history = new NavigationHistory();
        history.Reset("/a");
        history.Push("/b");

        Assert.False(history.MoveBack("/nope"));
        Assert.Equal("/b", history.Current);
    }
}
