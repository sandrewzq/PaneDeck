using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using PaneDeck.App.ViewModels;
using PaneDeck.App.Views;
using PaneDeck.Core.Layout;
using PaneDeck.Core.Settings;
using Serilog;

namespace PaneDeck.App.Services;

/// <summary>
/// 创建、跟踪和恢复多个独立窗口。每个窗口有自己的 1/2/4 区域布局和会话条目。
/// </summary>
public sealed class WindowManager
{
    private readonly IServiceProvider _services;
    private readonly JsonSessionStore _sessionStore;
    private readonly List<MainWindow> _windows = [];
    private readonly Dictionary<MainWindow, WindowSession> _closingSnapshots = [];
    private WindowSession? _lastClosed;
    private int _nextWindowNumber = 1;
    private bool _shuttingDown;

    public WindowManager(IServiceProvider services, JsonSessionStore sessionStore)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(sessionStore);
        _services = services;
        _sessionStore = sessionStore;
    }

    public IReadOnlyList<MainWindow> Windows => _windows;

    public void Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);
        desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;

        var sessions = _sessionStore.Load()?.EffectiveWindows ?? [];
        if (sessions.Count == 0)
        {
            desktop.MainWindow = CreateWindowCore(null, show: false);
        }
        else
        {
            for (var index = 0; index < sessions.Count; index++)
            {
                var window = CreateWindowCore(sessions[index], show: index > 0);
                if (index == 0)
                {
                    desktop.MainWindow = window;
                }
            }
        }

        desktop.ShutdownRequested += (_, _) =>
        {
            _shuttingDown = true;
            Persist();
        };
    }

    public MainWindow CreateWindow(WindowSession? session = null) =>
        CreateWindowCore(session, show: true);

    private MainWindow CreateWindowCore(WindowSession? session, bool show)
    {
        var viewModel = _services.GetRequiredService<MainWindowViewModel>();
        viewModel.WindowNumber = _nextWindowNumber++;
        var window = new MainWindow
        {
            DataContext = viewModel,
        };

        ApplySession(window, session);
        window.NewWindowRequested += (_, _) => CreateWindow();
        window.Closing += OnWindowClosing;
        window.Closed += OnWindowClosed;
        _windows.Add(window);

        _ = viewModel.InitializeAsync(session);

        if (show)
        {
            window.Show();
            window.Activate();
            if (session?.IsMaximized == true)
            {
                window.WindowState = WindowState.Maximized;
            }
        }
        else if (session?.IsMaximized == true)
        {
            window.WindowState = WindowState.Maximized;
        }

        return window;
    }

    private void ApplySession(MainWindow window, WindowSession? session)
    {
        if (session is null)
        {
            if (_windows.Count > 0)
            {
                var origin = _windows[^1].Position;
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Position = new PixelPoint(origin.X + 40, origin.Y + 40);
            }

            return;
        }

        if (session.Width is > 0 and < 10000)
        {
            window.Width = session.Width.Value;
        }

        if (session.Height is > 0 and < 10000)
        {
            window.Height = session.Height.Value;
        }

        if (session.X is not null && session.Y is not null)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = new PixelPoint(session.X.Value, session.Y.Value);
        }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (sender is MainWindow window)
        {
            _closingSnapshots[window] = Capture(window);
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (sender is not MainWindow window)
        {
            return;
        }

        if (!_closingSnapshots.Remove(window, out var snapshot))
        {
            snapshot = Capture(window);
        }

        _windows.Remove(window);

        if (_windows.Count == 0)
        {
            _lastClosed = snapshot;
        }

        if (!_shuttingDown)
        {
            Persist();
        }
    }

    private void Persist()
    {
        var snapshots = _windows
            .Select(window => _closingSnapshots.TryGetValue(window, out var snapshot) ? snapshot : Capture(window))
            .ToList();
        if (snapshots.Count == 0 && _lastClosed is not null)
        {
            snapshots.Add(_lastClosed);
        }

        if (snapshots.Count == 0)
        {
            return;
        }

        try
        {
            _sessionStore.Save(new SessionState { Windows = snapshots });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "保存会话失败");
        }
    }

    private static WindowSession Capture(MainWindow window)
    {
        var viewModel = window.DataContext as MainWindowViewModel;
        var bounds = window.Bounds;
        var paths = viewModel is null
            ? Array.Empty<string?>()
            : viewModel.Panes.Select(pane => (string?)pane.CurrentPath).ToArray();
        var tabs = viewModel is null
            ? Array.Empty<string?[]>()
            : viewModel.Panes
                .Select(pane => pane.Tabs.Select(tab => (string?)tab.Path).ToArray())
                .ToArray();
        var activeTabs = viewModel is null
            ? Array.Empty<int>()
            : viewModel.Panes
                .Select(pane => Math.Max(0, pane.ActiveTabIndex))
                .ToArray();

        return new WindowSession(
            paths.ElementAtOrDefault(0),
            paths.ElementAtOrDefault(1),
            window.Position.X,
            window.Position.Y,
            bounds.Width,
            bounds.Height,
            window.WindowState == WindowState.Maximized,
            viewModel?.Layout ?? PaneLayout.Quad,
            paths,
            viewModel?.ActivePaneIndex ?? 0,
            tabs,
            activeTabs,
            viewModel?.ColumnRatio ?? 0.5,
            viewModel?.RowRatio ?? 0.5);
    }
}
