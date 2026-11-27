using PaneDeck.Core.Layout;
using Xunit;

namespace PaneDeck.Core.Tests.Layout;

public sealed class PaneLayoutTests
{
    [Theory]
    [InlineData(PaneLayout.Single, 1, 1)]
    [InlineData(PaneLayout.TwoColumns, 2, 2)]
    [InlineData(PaneLayout.TwoRows, 2, 1)]
    [InlineData(PaneLayout.Quad, 4, 2)]
    public void PaneCountAndColumns_AreStable(PaneLayout layout, int panes, int columns)
    {
        Assert.Equal(panes, layout.PaneCount());
        Assert.Equal(columns, layout.Columns());
        Assert.False(string.IsNullOrWhiteSpace(layout.DisplayName()));
    }
}
