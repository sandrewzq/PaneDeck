using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using PaneDeck.Core.Layout;

namespace PaneDeck.App.Controls;

/// <summary>
/// 按 1 / 左右 2 / 上下 2 / 4 区域排列子元素，并在区域之间提供可拖动的分隔条。
/// 比例由 ColumnRatio / RowRatio 控制，取值会被限制在 0.15–0.85。
/// </summary>
public sealed class PaneLayoutPanel : Panel
{
    public const double SplitterSize = 6;
    private const double MinRatio = 0.15;
    private const double MaxRatio = 0.85;
    private const double MinPaneWidth = 360;
    private const double MinPaneHeight = 220;
    private const double HitTolerance = 4;

    public static readonly StyledProperty<PaneLayout> LayoutProperty =
        AvaloniaProperty.Register<PaneLayoutPanel, PaneLayout>(nameof(Layout), PaneLayout.Quad);

    public static readonly StyledProperty<double> ColumnRatioProperty =
        AvaloniaProperty.Register<PaneLayoutPanel, double>(nameof(ColumnRatio), 0.5);

    public static readonly StyledProperty<double> RowRatioProperty =
        AvaloniaProperty.Register<PaneLayoutPanel, double>(nameof(RowRatio), 0.5);

    private static readonly Cursor HorizontalCursor = new(StandardCursorType.SizeWestEast);
    private static readonly Cursor VerticalCursor = new(StandardCursorType.SizeNorthSouth);
    private static readonly Cursor DefaultCursor = new(StandardCursorType.Arrow);

    private DragAxis _dragAxis;

    static PaneLayoutPanel()
    {
        AffectsMeasure<PaneLayoutPanel>(LayoutProperty);
        AffectsArrange<PaneLayoutPanel>(LayoutProperty, ColumnRatioProperty, RowRatioProperty);
    }

    public PaneLayout Layout
    {
        get => GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    public double ColumnRatio
    {
        get => GetValue(ColumnRatioProperty);
        set => SetValue(ColumnRatioProperty, value);
    }

    public double RowRatio
    {
        get => GetValue(RowRatioProperty);
        set => SetValue(RowRatioProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var rects = BuildCellRects(availableSize);
        var count = Math.Min(Children.Count, rects.Count);
        for (var index = 0; index < count; index++)
        {
            Children[index].Measure(rects[index].Size);
        }

        return availableSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var rects = BuildCellRects(finalSize);
        var count = Math.Min(Children.Count, rects.Count);
        for (var index = 0; index < count; index++)
        {
            Children[index].Arrange(rects[index]);
        }

        return finalSize;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var axis = HitTestSplitter(e.GetPosition(this));
        if (axis == DragAxis.None)
        {
            return;
        }

        _dragAxis = axis;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        if (_dragAxis != DragAxis.None)
        {
            if (_dragAxis == DragAxis.Column && Bounds.Width > SplitterSize)
            {
                SetCurrentValue(ColumnRatioProperty, ClampColumnRatio(point.X / Bounds.Width, Bounds.Width));
            }
            else if (_dragAxis == DragAxis.Row && Bounds.Height > SplitterSize)
            {
                SetCurrentValue(RowRatioProperty, ClampRowRatio(point.Y / Bounds.Height, Bounds.Height));
            }

            e.Handled = true;
            return;
        }

        Cursor = HitTestSplitter(point) switch
        {
            DragAxis.Column => HorizontalCursor,
            DragAxis.Row => VerticalCursor,
            _ => DefaultCursor,
        };
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragAxis == DragAxis.None)
        {
            return;
        }

        _dragAxis = DragAxis.None;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragAxis = DragAxis.None;
    }

    private DragAxis HitTestSplitter(Point point)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return DragAxis.None;
        }

        var rects = BuildCellRects(Bounds.Size);
        var best = HitTolerance + 1;
        var axis = DragAxis.None;

        if (Layout is PaneLayout.TwoColumns or PaneLayout.Quad)
        {
            var x = rects[0].Right + (SplitterSize / 2);
            var distance = Math.Abs(point.X - x);
            if (distance <= HitTolerance && distance < best)
            {
                best = distance;
                axis = DragAxis.Column;
            }
        }

        if (Layout is PaneLayout.TwoRows or PaneLayout.Quad)
        {
            var y = rects[0].Bottom + (SplitterSize / 2);
            var distance = Math.Abs(point.Y - y);
            if (distance <= HitTolerance && distance < best)
            {
                axis = DragAxis.Row;
            }
        }

        return axis;
    }

    private List<Rect> BuildCellRects(Size size)
    {
        var width = Math.Max(0, size.Width);
        var height = Math.Max(0, size.Height);
        var usableWidth = Math.Max(0, width - SplitterSize);
        var usableHeight = Math.Max(0, height - SplitterSize);

        if (Layout == PaneLayout.Single)
        {
            return [new Rect(0, 0, width, height)];
        }

        if (Layout == PaneLayout.TwoColumns)
        {
            var left = usableWidth * ClampColumnRatio(ColumnRatio, width);
            return
            [
                new Rect(0, 0, left, height),
                new Rect(left + SplitterSize, 0, Math.Max(0, usableWidth - left), height),
            ];
        }

        if (Layout == PaneLayout.TwoRows)
        {
            var top = usableHeight * ClampRowRatio(RowRatio, height);
            return
            [
                new Rect(0, 0, width, top),
                new Rect(0, top + SplitterSize, width, Math.Max(0, usableHeight - top)),
            ];
        }

        var column = usableWidth * ClampColumnRatio(ColumnRatio, width);
        var row = usableHeight * ClampRowRatio(RowRatio, height);
        var right = Math.Max(0, usableWidth - column);
        var bottom = Math.Max(0, usableHeight - row);
        return
        [
            new Rect(0, 0, column, row),
            new Rect(column + SplitterSize, 0, right, row),
            new Rect(0, row + SplitterSize, column, bottom),
            new Rect(column + SplitterSize, row + SplitterSize, right, bottom),
        ];
    }

    private static double ClampRatio(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinRatio, MaxRatio) : 0.5;

    private static double ClampColumnRatio(double value, double width)
    {
        var usable = width - SplitterSize;
        if (usable <= 0)
        {
            return 0.5;
        }

        var minimum = Math.Min(0.45, MinPaneWidth / usable);
        return Math.Clamp(ClampRatio(value), minimum, 1 - minimum);
    }

    private static double ClampRowRatio(double value, double height)
    {
        var usable = height - SplitterSize;
        if (usable <= 0)
        {
            return 0.5;
        }

        var minimum = Math.Min(0.45, MinPaneHeight / usable);
        return Math.Clamp(ClampRatio(value), minimum, 1 - minimum);
    }

    private enum DragAxis
    {
        None,
        Column,
        Row,
    }
}
