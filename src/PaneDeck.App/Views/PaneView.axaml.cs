using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PaneDeck.App.ViewModels;

namespace PaneDeck.App.Views;

public partial class PaneView : UserControl
{
    private bool _allowMultipleSelection;
    private bool _normalizingSelection;
    private FileEntry? _clickedEntry;
    private FileEntry? _dragCandidate;
    private Point _dragStart;
    private PointerPressedEventArgs? _dragStartArgs;

    private static readonly DataFormat<string> PathsFormat =
        DataFormat.CreateStringApplicationFormat("panedeck-paths");

    public PaneView()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, OnTunnelPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnPaneDragOver);
        AddHandler(DragDrop.DropEvent, OnPaneDrop);
        AddHandler(GotFocusEvent, (_, _) =>
        {
            if (DataContext is PaneViewModel viewModel)
            {
                viewModel.Activate();
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void OnTunnelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is PaneViewModel viewModel)
        {
            viewModel.Activate();
        }

        // Multiple 模式默认不会在普通点击时清掉旧选择；记录本次点击是否允许连选。
        _allowMultipleSelection =
            e.KeyModifiers.HasFlag(KeyModifiers.Control) ||
            e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var item = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>();
        _clickedEntry = item?.DataContext as FileEntry;

        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsLeftButtonPressed && _clickedEntry is { } candidate)
        {
            _dragCandidate = candidate;
            _dragStart = e.GetPosition(this);
            _dragStartArgs = e;
        }

        if (point.Properties.IsRightButtonPressed && _clickedEntry is { } rightClicked)
        {
            _allowMultipleSelection = false;
            _clickedEntry = rightClicked;
            EntryList.SelectedItems?.Clear();
            EntryList.SelectedItems?.Add(rightClicked);
        }
    }

    private void OnPanePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is PaneViewModel viewModel)
        {
            viewModel.Activate();
        }

        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsLeftButtonPressed &&
            (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>()?.DataContext is FileEntry candidate)
        {
            _dragCandidate = candidate;
            _dragStart = e.GetPosition(this);
            _dragStartArgs = e;
        }

        if (!point.Properties.IsRightButtonPressed)
        {
            return;
        }

        // 右键先选中指针下的条目，再让 ContextMenu 使用当前选择。
        var item = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>();
        if (item?.DataContext is FileEntry entry)
        {
            _allowMultipleSelection = false;
            _clickedEntry = entry;
            EntryList.SelectedItems?.Clear();
            EntryList.SelectedItems?.Add(entry);
        }
    }

    private void OnEntryListPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragCandidate is null || DataContext is not PaneViewModel viewModel ||
            !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _dragStart.X) < 4 && Math.Abs(position.Y - _dragStart.Y) < 4)
        {
            return;
        }

        var paths = viewModel.Selection.Count > 0
            ? viewModel.Selection.Select(entry => entry.FullPath).ToArray()
            : [_dragCandidate.FullPath];
        if (!paths.Contains(_dragCandidate.FullPath, StringComparer.Ordinal))
        {
            paths = [_dragCandidate.FullPath];
        }

        _dragCandidate = null;
        if (_dragStartArgs is null)
        {
            return;
        }

        _ = StartDragAsync(_dragStartArgs, paths);
    }

    private static async Task StartDragAsync(PointerPressedEventArgs trigger, string[] paths)
    {
        using var transfer = new DataTransfer();
        var item = new DataTransferItem();
        item.Set(PathsFormat, JsonSerializer.Serialize(paths));
        transfer.Add(item);
        await DragDrop.DoDragDropAsync(trigger, transfer, DragDropEffects.Copy | DragDropEffects.Move);
    }

    private void OnPaneDragOver(object? sender, DragEventArgs e)
    {
        var hasInternal = TryGetInternalPaths(e) .Length > 0;
        var hasFiles = e.DataTransfer.TryGetFiles()?.Any() == true;
        e.DragEffects = hasInternal || hasFiles
            ? DragDropEffects.Copy | DragDropEffects.Move
            : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnPaneDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not PaneViewModel viewModel)
        {
            return;
        }

        var internalPaths = TryGetInternalPaths(e);
        var externalPaths = e.DataTransfer.TryGetFiles()?
            .Select(item => item.TryGetLocalPath())
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path!)
            .ToArray() ?? [];
        var paths = internalPaths.Length > 0 ? internalPaths : externalPaths;
        if (paths.Length == 0)
        {
            return;
        }

        var item = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>();
        var target = item?.DataContext is FileEntry { IsDirectory: true } directory
            ? directory.FullPath
            : viewModel.CurrentPath;
        var copy = internalPaths.Length == 0 || e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        await viewModel.DropAsync(paths, target, copy);
    }

    private static string[] TryGetInternalPaths(DragEventArgs e)
    {
        var json = e.DataTransfer.TryGetValue(PathsFormat);
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private void OnContextOpen(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.ActivateSelected();

    private void OnContextReveal(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.RevealSelected();

    private void OnContextRename(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.BeginRenameCommand.Execute(null);

    private void OnContextCopy(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.CopySelectionCommand.Execute(null);

    private void OnContextCut(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.CutSelectionCommand.Execute(null);

    private void OnContextPaste(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.PasteCommand.Execute(null);

    private void OnContextNewFolder(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.NewFolderCommand.Execute(null);

    private void OnContextDelete(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.DeleteSelectionCommand.Execute(null);

    private void OnContextUndo(object? sender, RoutedEventArgs e) =>
        (DataContext as PaneViewModel)?.UndoCommand.Execute(null);

    private void OnTabClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: PaneTab tab } && DataContext is PaneViewModel viewModel)
        {
            _ = viewModel.SelectTabAsync(tab);
            e.Handled = true;
        }
    }

    private void OnTabCloseClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: PaneTab tab } && DataContext is PaneViewModel viewModel)
        {
            _ = viewModel.CloseTabAsync(tab);
            e.Handled = true;
        }
    }

    private void OnPaneKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not PaneViewModel viewModel || viewModel.Entries.Any(entry => entry.IsEditing))
        {
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Meta) && e.Key == Key.T)
        {
            _ = viewModel.NewTabAsync();
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Meta) && e.Key == Key.W && viewModel.Tabs.Count > 1)
        {
            _ = viewModel.CloseTabAsync(viewModel.ActiveTab);
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.Tab)
        {
            _ = e.KeyModifiers.HasFlag(KeyModifiers.Shift)
                ? viewModel.SelectPreviousTabAsync()
                : viewModel.SelectNextTabAsync();
            e.Handled = true;
        }
    }

    private void OnEntrySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_normalizingSelection || DataContext is not PaneViewModel viewModel)
        {
            return;
        }

        var selected = EntryList.SelectedItems?.OfType<FileEntry>().ToList() ?? [];
        if (!_allowMultipleSelection && selected.Count > 1)
        {
            _normalizingSelection = true;
            try
            {
                var keep = _clickedEntry is not null && selected.Contains(_clickedEntry)
                    ? _clickedEntry
                    : selected[^1];
                EntryList.SelectedItems!.Clear();
                EntryList.SelectedItems.Add(keep);
                selected = [keep];
            }
            finally
            {
                _normalizingSelection = false;
            }
        }

        viewModel.SetSelection(selected);
    }

    private void OnEntryListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is PaneViewModel viewModel && !viewModel.Entries.Any(entry => entry.IsEditing))
        {
            viewModel.ActivateSelected();
        }
    }

    private void OnEntryListKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not PaneViewModel viewModel)
        {
            return;
        }

        if (viewModel.Entries.Any(entry => entry.IsEditing))
        {
            return;
        }

        if (e.Key == Key.F2)
        {
            viewModel.BeginRenameCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            viewModel.ActivateSelected();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Back)
        {
            viewModel.GoUpCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (!e.KeyModifiers.HasFlag(KeyModifiers.Meta))
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Up:
                viewModel.GoUpCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.OemOpenBrackets:
                viewModel.BackCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.OemCloseBrackets:
                viewModel.ForwardCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.A:
                _allowMultipleSelection = true;
                EntryList.SelectAll();
                e.Handled = true;
                break;
        }
    }

    private void OnPathKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not PaneViewModel viewModel)
        {
            return;
        }

        if (viewModel.Entries.Any(entry => entry.IsEditing))
        {
            return;
        }

        if (e.Key == Key.F2)
        {
            viewModel.BeginRenameCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            viewModel.CommitPathCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            viewModel.PathInput = viewModel.CurrentPath;
            e.Handled = true;
        }
    }

    private void OnBreadcrumbClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string path } && DataContext is PaneViewModel viewModel)
        {
            _ = viewModel.NavigateAsync(path);
        }
    }

    private void OnRenameKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: FileEntry entry } || DataContext is not PaneViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            _ = viewModel.CommitRenameAsync(entry);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            viewModel.CancelRename(entry);
            e.Handled = true;
        }
    }

    private void OnRenameLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: FileEntry entry } && DataContext is PaneViewModel viewModel)
        {
            _ = viewModel.CommitRenameAsync(entry);
        }
    }

    private void OnRenameAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is not TextBox { DataContext: FileEntry { IsEditing: true } } textBox)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (textBox.IsVisible)
            {
                textBox.Focus();
                textBox.SelectAll();
            }
        });
    }
}
