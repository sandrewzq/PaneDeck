namespace PaneDeck.Core.Layout;

/// <summary>一个窗口内的区域布局。</summary>
public enum PaneLayout
{
    Single = 0,
    TwoColumns = 1,
    TwoRows = 2,
    Quad = 3,
}

public static class PaneLayoutExtensions
{
    public static int PaneCount(this PaneLayout layout) => layout switch
    {
        PaneLayout.Single => 1,
        PaneLayout.TwoColumns => 2,
        PaneLayout.TwoRows => 2,
        PaneLayout.Quad => 4,
        _ => 1,
    };

    public static int Columns(this PaneLayout layout) => layout switch
    {
        PaneLayout.TwoColumns => 2,
        PaneLayout.Quad => 2,
        _ => 1,
    };

    public static string DisplayName(this PaneLayout layout) => layout switch
    {
        PaneLayout.Single => "单窗格",
        PaneLayout.TwoColumns => "左右双窗格",
        PaneLayout.TwoRows => "上下双窗格",
        PaneLayout.Quad => "四窗格",
        _ => "单窗格",
    };
}
