using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using PaneDeck.Core.Operations;

namespace PaneDeck.App.Services;

/// <summary>
/// 用代码构建的小型模态对话框，避免把业务对话框塞进 PaneView。
/// </summary>
public sealed class FileDialogService : IFileDialogService
{
    public async Task<string?> PromptForNameAsync(string title, string prompt, string initialValue)
    {
        var owner = ActiveWindow();
        if (owner is null)
        {
            return null;
        }

        var input = new TextBox
        {
            Text = initialValue,
            MinWidth = 360,
            Margin = new Thickness(0, 4, 0, 0),
        };

        var window = CreateWindow(title, 440, 168);
        var ok = new Button { Content = "确定", IsDefault = true, MinWidth = 76 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 76 };
        ok.Click += (_, _) => window.Close(input.Text);
        cancel.Click += (_, _) => window.Close(null);

        window.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap },
                input,
                Buttons(ok, cancel),
            },
        };
        window.Opened += (_, _) =>
        {
            input.Focus();
            input.SelectAll();
        };

        return await window.ShowDialog<string?>(owner);
    }

    public async Task<bool> ConfirmAsync(string title, string message)
    {
        var owner = ActiveWindow();
        if (owner is null)
        {
            return false;
        }

        var window = CreateWindow(title, 440, 176);
        var ok = new Button { Content = "确定", IsDefault = true, MinWidth = 76 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 76 };
        ok.Click += (_, _) => window.Close(true);
        cancel.Click += (_, _) => window.Close(false);

        window.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                Buttons(ok, cancel),
            },
        };

        return await window.ShowDialog<bool>(owner);
    }

    public async Task<ConflictResolution> ResolveConflictAsync(FileConflict conflict)
    {
        var owner = ActiveWindow();
        if (owner is null)
        {
            return ConflictResolution.Skip;
        }

        var choices = new[] { "保留两者", "替换", "跳过" };
        var actions = new[]
        {
            ConflictAction.KeepBoth,
            ConflictAction.Replace,
            ConflictAction.Skip,
        };
        var selector = new ComboBox
        {
            ItemsSource = choices,
            SelectedIndex = 0,
            MinWidth = 220,
        };
        var applyAll = new CheckBox { Content = "对后续冲突使用相同选择" };
        var window = CreateWindow("文件已存在", 500, 232);
        var ok = new Button { Content = "确定", IsDefault = true, MinWidth = 76 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 76 };
        ok.Click += (_, _) =>
        {
            var action = actions[Math.Max(0, selector.SelectedIndex)];
            window.Close(new ConflictResolution(action, applyAll.IsChecked == true));
        };
        cancel.Click += (_, _) => window.Close(ConflictResolution.Cancel);

        window.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 10,
            Children =
            {
                new TextBlock
                {
                    Text = $"目标已存在：{conflict.DestinationPath}",
                    TextWrapping = TextWrapping.Wrap,
                    FontWeight = FontWeight.SemiBold,
                },
                new TextBlock
                {
                    Text = conflict.IsDirectory ? "文件夹冲突" : "文件冲突",
                    Foreground = new SolidColorBrush(Color.Parse("#88000000")),
                    FontSize = 11,
                },
                selector,
                applyAll,
                Buttons(ok, cancel),
            },
        };

        return await window.ShowDialog<ConflictResolution>(owner);
    }

    private static Window CreateWindow(string title, double width, double height) => new()
    {
        Title = title,
        Width = width,
        Height = height,
        CanResize = false,
        ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
    };

    private static StackPanel Buttons(params Control[] buttons)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
        };
        foreach (var button in buttons)
        {
            panel.Children.Add(button);
        }

        return panel;
    }

    private static Window? ActiveWindow()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return null;
        }

        return desktop.Windows.FirstOrDefault(window => window.IsActive)
            ?? desktop.Windows.FirstOrDefault();
    }
}
