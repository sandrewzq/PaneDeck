using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PaneDeck.App.Services;
using PaneDeck.Core;
using PaneDeck.Core.Layout;
using PaneDeck.Core.Operations;
using PaneDeck.Core.Settings;
using PaneDeck.Native;
using Serilog;

namespace PaneDeck.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    public const int MaxPanes = 4;

    private bool _initialized;

    public MainWindowViewModel(
        JsonSettingsStore settingsStore,
        IIconProvider icons,
        NativePlugin? native = null,
        FileOperationService? operations = null,
        FileClipboard? clipboard = null,
        IFileDialogService? dialogs = null)
    {
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(icons);

        var settings = settingsStore.Load();
        Panes = Enumerable.Range(1, MaxPanes)
            .Select(index => new PaneViewModel(
                $"PANE {index}",
                settings.ShowHiddenFiles,
                icons,
                operations,
                clipboard,
                dialogs))
            .ToArray();

        foreach (var pane in Panes)
        {
            pane.PropertyChanged += OnPanePropertyChanged;
            pane.Activated += OnPaneActivated;
            pane.FilesChanged += OnPaneFilesChanged;
        }

        ActivePane = Panes[0];
        Panes[0].IsActive = true;
        RebuildVisiblePanes();
        BuildPlaces();

        var iconBytes = native?.GetIconPng(AppPaths.HomeDirectory);
        NativeStatus = native?.IsAvailable == true
            ? $"原生层 ABI {native.AbiVersion} · 图标 {iconBytes?.Length ?? 0} B"
            : "原生层不可用（界面仍可使用）";
    }

    public IReadOnlyList<PaneViewModel> Panes { get; }

    public ObservableCollection<PaneViewModel> VisiblePanes { get; } = [];

    public ObservableCollection<Place> Places { get; } = [];

    public ObservableCollection<DirectoryNode> TreeRoots { get; } = [];

    private bool _treeInitialized;

    [ObservableProperty]
    private PaneViewModel _activePane;

    [ObservableProperty]
    private PaneLayout _layout = PaneLayout.Quad;

    [ObservableProperty]
    private double _columnRatio = 0.5;

    [ObservableProperty]
    private double _rowRatio = 0.5;

    public int LayoutColumns => Layout.Columns();

    public int LayoutRows => Layout switch
    {
        PaneLayout.TwoRows => 2,
        PaneLayout.Quad => 2,
        _ => 1,
    };

    public string LayoutDisplayName => Layout.DisplayName();

    public bool IsSingleLayout => Layout == PaneLayout.Single;

    public bool IsTwoColumnsLayout => Layout == PaneLayout.TwoColumns;

    public bool IsTwoRowsLayout => Layout == PaneLayout.TwoRows;

    public bool IsQuadLayout => Layout == PaneLayout.Quad;

    partial void OnLayoutChanged(PaneLayout value) => RebuildVisiblePanes();

    public int ActivePaneIndex
    {
        get
        {
            for (var index = 0; index < Panes.Count; index++)
            {
                if (ReferenceEquals(Panes[index], ActivePane))
                {
                    return index;
                }
            }

            return 0;
        }
    }

    public string VersionText { get; } =
        $"v{typeof(MainWindowViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.0.0"}";

    [ObservableProperty]
    private string _title = "PaneDeck";

    [ObservableProperty]
    private string _nativeStatus = string.Empty;

    public int WindowNumber { get; set; } = 1;

    public async Task InitializeAsync(WindowSession? session = null)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        try
        {
            Layout = session?.EffectiveLayout ?? PaneLayout.Quad;
            ColumnRatio = session?.EffectiveColumnRatio ?? 0.5;
            RowRatio = session?.EffectiveRowRatio ?? 0.5;
            var tabPaths = session?.EffectivePaneTabs ?? [];
            var activeTabs = session?.EffectiveActiveTabIndices ?? [];

            var loads = new List<Task>(MaxPanes);
            for (var index = 0; index < Panes.Count; index++)
            {
                var tabs = index < tabPaths.Count
                    ? NormalizeTabPaths(tabPaths[index])
                    : null;
                var activeTab = index < activeTabs.Count ? activeTabs[index] : 0;
                loads.Add(Panes[index].RestoreTabsAsync(tabs, activeTab));
            }

            await Task.WhenAll(loads);

            var activeIndex = session?.ActivePaneIndex ?? 0;
            activeIndex = Math.Clamp(activeIndex, 0, VisiblePanes.Count - 1);
            ActivatePane(VisiblePanes[activeIndex]);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "初始化窗格失败");
        }
    }

    private static IReadOnlyList<string?>? NormalizeTabPaths(IReadOnlyList<string?> paths)
    {
        var existing = paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => ExistingDirectory(path))
            .Where(path => path is not null)
            .Select(path => (string?)path)
            .ToList();

        return existing.Count == 0 ? null : existing;
    }

    public async Task InitializeTreeAsync()
    {
        if (_treeInitialized)
        {
            return;
        }

        _treeInitialized = true;
        var home = new DirectoryNode("个人", AppPaths.HomeDirectory);
        var root = new DirectoryNode("根目录", "/");
        TreeRoots.Add(home);
        TreeRoots.Add(root);

        // 首页只展开个人目录；其余目录按需加载，避免启动时扫描整棵磁盘。
        home.IsExpanded = true;
        await home.LoadChildrenAsync();
    }

    public void OpenTreePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return;
        }

        _ = ActivePane.NavigateAsync(path);
    }

    public void OpenPlace(Place place)
    {
        if (place is null || !Directory.Exists(place.Path))
        {
            return;
        }

        _ = ActivePane.NavigateAsync(place.Path);
    }

    public void ActivateNextPane()
    {
        var index = VisiblePanes.IndexOf(ActivePane);
        if (index >= 0 && VisiblePanes.Count > 1)
        {
            ActivatePane(VisiblePanes[(index + 1) % VisiblePanes.Count]);
        }
    }

    public void ActivatePreviousPane()
    {
        var index = VisiblePanes.IndexOf(ActivePane);
        if (index >= 0 && VisiblePanes.Count > 1)
        {
            ActivatePane(VisiblePanes[(index - 1 + VisiblePanes.Count) % VisiblePanes.Count]);
        }
    }

    public void ActivatePaneInDirection(int deltaColumns, int deltaRows)
    {
        var index = VisiblePanes.IndexOf(ActivePane);
        if (index < 0 || VisiblePanes.Count < 2)
        {
            return;
        }

        var columns = Math.Max(1, LayoutColumns);
        var rows = Math.Max(1, LayoutRows);
        var row = Math.Clamp((index / columns) + deltaRows, 0, rows - 1);
        var column = Math.Clamp((index % columns) + deltaColumns, 0, columns - 1);
        var target = (row * columns) + column;
        if (target >= 0 && target < VisiblePanes.Count)
        {
            ActivatePane(VisiblePanes[target]);
        }
    }

    public void ActivatePaneByIndex(int index)
    {
        if (index >= 0 && index < VisiblePanes.Count)
        {
            ActivatePane(VisiblePanes[index]);
        }
    }

    [RelayCommand]
    private void SetLayout(string? layout)
    {
        if (Enum.TryParse<PaneLayout>(layout, ignoreCase: true, out var parsed))
        {
            Layout = parsed;
        }
    }

    private void RebuildVisiblePanes()
    {
        var count = Layout.PaneCount();
        VisiblePanes.Clear();
        for (var index = 0; index < count && index < Panes.Count; index++)
        {
            VisiblePanes.Add(Panes[index]);
        }

        if (VisiblePanes.Count == 0)
        {
            return;
        }

        if (!VisiblePanes.Contains(ActivePane))
        {
            ActivatePane(VisiblePanes[0]);
        }

        OnPropertyChanged(nameof(LayoutColumns));
        OnPropertyChanged(nameof(LayoutRows));
        OnPropertyChanged(nameof(LayoutDisplayName));
        OnPropertyChanged(nameof(IsSingleLayout));
        OnPropertyChanged(nameof(IsTwoColumnsLayout));
        OnPropertyChanged(nameof(IsTwoRowsLayout));
        OnPropertyChanged(nameof(IsQuadLayout));
        UpdateTitle();
    }

    private async void OnPaneFilesChanged(object? sender, EventArgs e)
    {
        try
        {
            foreach (var pane in Panes)
            {
                await pane.RefreshAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "文件操作后刷新窗格失败");
        }
    }

    private void OnPaneActivated(object? sender, EventArgs e)
    {
        if (sender is PaneViewModel pane)
        {
            ActivatePane(pane);
        }
    }

    private void ActivatePane(PaneViewModel pane)
    {
        if (!Panes.Contains(pane))
        {
            return;
        }

        foreach (var item in Panes)
        {
            item.IsActive = ReferenceEquals(item, pane);
        }

        ActivePane = pane;
        OnPropertyChanged(nameof(ActivePaneIndex));
        UpdateTitle();
    }

    partial void OnColumnRatioChanged(double value)
    {
        if (value < 0.15)
        {
            ColumnRatio = 0.15;
        }
        else if (value > 0.85)
        {
            ColumnRatio = 0.85;
        }
    }

    partial void OnRowRatioChanged(double value)
    {
        if (value < 0.15)
        {
            RowRatio = 0.15;
        }
        else if (value > 0.85)
        {
            RowRatio = 0.85;
        }
    }

    private void BuildPlaces()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        AddPlace("个人", AppPaths.HomeDirectory, "🏠", seen);
        AddPlace("桌面", Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "🖥", seen);
        AddPlace("下载", Path.Combine(AppPaths.HomeDirectory, "Downloads"), "⬇", seen);
        AddPlace("文稿", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "📄", seen);
        AddPlace("应用程序", "/Applications", "🚀", seen);

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady ||
                    drive.Name.StartsWith("/System/Volumes/", StringComparison.Ordinal) ||
                    drive.Name == "/dev")
                {
                    continue;
                }

                var name = drive.Name == "/" ? "根目录" : drive.VolumeLabel;
                if (string.IsNullOrWhiteSpace(name) || name.StartsWith("/", StringComparison.Ordinal))
                {
                    name = System.IO.Path.GetFileName(drive.Name.TrimEnd('/'));
                }

                if (string.IsNullOrWhiteSpace(name))
                {
                    name = drive.Name;
                }

                AddPlace(name, drive.Name, "💽", seen);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Debug(ex, "跳过无法读取的卷 {Volume}", drive.Name);
            }
        }
    }

    private void AddPlace(string name, string? path, string glyph, HashSet<string> seen)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path) || !seen.Add(path))
        {
            return;
        }

        Places.Add(new Place(name, path, glyph));
    }

    private static string? ExistingDirectory(string? path) =>
        !string.IsNullOrWhiteSpace(path) && Directory.Exists(path) ? path : null;

    private void OnPanePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PaneViewModel.DisplayName) && ReferenceEquals(sender, ActivePane))
        {
            UpdateTitle();
        }
    }

    private void UpdateTitle()
    {
        var layout = Layout.DisplayName();
        var active = ActivePane?.DisplayName ?? "PaneDeck";
        Title = WindowNumber > 1
            ? $"PaneDeck（窗口 {WindowNumber}）— {layout} · {active}"
            : $"PaneDeck — {layout} · {active}";
    }
}

public sealed record Place(string Name, string Path, string Glyph);
