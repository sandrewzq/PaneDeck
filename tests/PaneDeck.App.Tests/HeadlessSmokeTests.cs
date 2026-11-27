using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PaneDeck.App.Controls;
using PaneDeck.App.ViewModels;
using PaneDeck.App.Views;
using PaneDeck.Core.Layout;
using Xunit;

namespace PaneDeck.App.Tests;

public sealed class HeadlessSmokeTests
{
    private static readonly object Gate = new();
    private static bool _initialized;

    [Fact]
    public async Task PaneView_SelectionAndInlineRename_WorkWithoutDisplay()
    {
        var directory = Path.Combine(Path.GetTempPath(), "panedeck-headless", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "old.txt"), "x");
            var viewModel = new PaneViewModel("测试", showHiddenFiles: false);
            await viewModel.NavigateAsync(directory);

            EnsureHeadless();
            var view = new PaneView { DataContext = viewModel };
            var window = new Window { Content = view, Width = 900, Height = 600 };
            window.Show();
            window.Measure(new Size(900, 600));
            window.Arrange(new Rect(0, 0, 900, 600));
            view.Measure(new Size(900, 600));
            view.Arrange(new Rect(0, 0, 900, 600));
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            var list = view.FindControl<ListBox>("EntryList");
            Assert.NotNull(list);
            Assert.NotNull(view.FindControl<TextBox>("PathBox"));
            Assert.Equal(directory, view.FindControl<TextBox>("PathBox")!.Text);

            list!.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            Assert.Single(viewModel.Selection);
            Assert.Equal("old.txt", viewModel.SelectedEntry?.Name);

            var entry = Assert.Single(viewModel.Entries);
            viewModel.BeginRenameCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(entry.IsEditing);

            viewModel.CancelRename(entry);
            Dispatcher.UIThread.RunJobs();

            Assert.False(entry.IsEditing);
            Assert.Equal("old.txt", entry.Name);
            window.Close();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }


    [Fact]
    public void PaneLayoutPanel_ArrangesQuadWithRatios()
    {
        EnsureHeadless();
        var panel = new PaneLayoutPanel
        {
            Layout = PaneLayout.Quad,
            ColumnRatio = 0.4,
            RowRatio = 0.6,
            Width = 1000,
            Height = 600,
        };
        for (var index = 0; index < 4; index++)
        {
            panel.Children.Add(new Border());
        }

        panel.Measure(new Size(1000, 600));
        panel.Arrange(new Rect(0, 0, 1000, 600));

        var usableWidth = 1000 - PaneLayoutPanel.SplitterSize;
        var usableHeight = 600 - PaneLayoutPanel.SplitterSize;
        var left = usableWidth * 0.4;
        var top = usableHeight * 0.6;

        Assert.InRange(panel.Children[0].Bounds.X, -1, 1);
        Assert.InRange(panel.Children[0].Bounds.Y, -1, 1);
        Assert.InRange(panel.Children[0].Bounds.Width, left - 1.5, left + 1.5);
        Assert.InRange(panel.Children[0].Bounds.Height, top - 1.5, top + 1.5);
        Assert.InRange(panel.Children[1].Bounds.X, left + PaneLayoutPanel.SplitterSize - 1.5, left + PaneLayoutPanel.SplitterSize + 1.5);
        Assert.InRange(panel.Children[2].Bounds.Y, top + PaneLayoutPanel.SplitterSize - 1.5, top + PaneLayoutPanel.SplitterSize + 1.5);
        Assert.InRange(panel.Children[3].Bounds.Width, usableWidth - left - 1.5, usableWidth - left + 1.5);
        Assert.InRange(panel.Children[3].Bounds.Height, usableHeight - top - 1.5, usableHeight - top + 1.5);

        panel.Layout = PaneLayout.Single;
        panel.Measure(new Size(1000, 600));
        panel.Arrange(new Rect(0, 0, 1000, 600));

        Assert.InRange(panel.Children[0].Bounds.Width, 999, 1000);
        Assert.InRange(panel.Children[0].Bounds.Height, 599, 600);
    }

    private static void EnsureHeadless()
    {
        lock (Gate)
        {
            if (_initialized)
            {
                return;
            }

            AppBuilder.Configure<Application>()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions())
                .SetupWithoutStarting();
            _initialized = true;
        }
    }
}
