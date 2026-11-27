using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PaneDeck.App.ViewModels;
using PaneDeck.Core.Layout;

namespace PaneDeck.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    public event EventHandler? NewWindowRequested;

    private void OnTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel &&
            DirectoryTree.SelectedItem is DirectoryNode node)
        {
            viewModel.OpenTreePath(node.Path);
        }
    }

    private void OnNewWindowClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        NewWindowRequested?.Invoke(this, EventArgs.Empty);

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Meta) &&
            !e.KeyModifiers.HasFlag(KeyModifiers.Shift) &&
            e.Key == Key.N)
        {
            NewWindowRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
        else if (DataContext is MainWindowViewModel viewModel &&
                 e.KeyModifiers.HasFlag(KeyModifiers.Meta) &&
                 TryGetDigit(e.Key, out var tabNumber) &&
                 tabNumber >= 1)
        {
            _ = viewModel.ActivePane.SelectTabByIndexAsync(tabNumber - 1);
            e.Handled = true;
        }
        else if (DataContext is MainWindowViewModel navigation &&
                 e.KeyModifiers.HasFlag(KeyModifiers.Alt) &&
                 !e.KeyModifiers.HasFlag(KeyModifiers.Control) &&
                 (e.Key == Key.Left || e.Key == Key.Right))
        {
            if (e.Key == Key.Left)
            {
                navigation.ActivatePreviousPane();
            }
            else
            {
                navigation.ActivateNextPane();
            }

            e.Handled = true;
        }
        else if (DataContext is MainWindowViewModel directional &&
                 e.KeyModifiers.HasFlag(KeyModifiers.Control) &&
                 e.KeyModifiers.HasFlag(KeyModifiers.Shift) &&
                 (e.Key is Key.Left or Key.Right or Key.Up or Key.Down))
        {
            var (deltaColumns, deltaRows) = e.Key switch
            {
                Key.Left => (-1, 0),
                Key.Right => (1, 0),
                Key.Up => (0, -1),
                _ => (0, 1),
            };
            directional.ActivatePaneInDirection(deltaColumns, deltaRows);
            e.Handled = true;
        }
        else if (DataContext is MainWindowViewModel fileActions &&
                 e.KeyModifiers.HasFlag(KeyModifiers.Meta) &&
                 !IsTextEditing(e.Source))
        {
            var pane = fileActions.ActivePane;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.N)
            {
                pane.NewFolderCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.C)
            {
                pane.CopySelectionCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.X)
            {
                pane.CutSelectionCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.V)
            {
                pane.PasteCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Z)
            {
                pane.UndoCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Back)
            {
                pane.DeleteSelectionCommand.Execute(null);
                e.Handled = true;
            }
        }
        else if (DataContext is MainWindowViewModel { } owner &&
                 e.KeyModifiers.HasFlag(KeyModifiers.Meta) &&
                 e.Key == Key.W)
        {
            if (owner.ActivePane is { } pane && pane.Tabs.Count > 1)
            {
                _ = pane.CloseTabAsync(pane.ActiveTab);
            }
            else
            {
                Close();
            }

            e.Handled = true;
        }
    }

    private static bool IsTextEditing(object? source) => source is TextBox;

    private static bool TryGetDigit(Key key, out int digit)
    {
        if (key >= Key.D1 && key <= Key.D9)
        {
            digit = (int)key - (int)Key.D1 + 1;
            return true;
        }

        if (key >= Key.NumPad1 && key <= Key.NumPad9)
        {
            digit = (int)key - (int)Key.NumPad1 + 1;
            return true;
        }

        digit = 0;
        return false;
    }

    private void OnPlaceSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (PlacesList.SelectedItem is not Place place || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.OpenPlace(place);
        PlacesList.SelectedItem = null;
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (DataContext is MainWindowViewModel viewModel)
        {
            await viewModel.InitializeAsync();
            await viewModel.InitializeTreeAsync();
        }
    }
}
