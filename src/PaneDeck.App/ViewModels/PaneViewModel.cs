using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PaneDeck.App.Services;
using PaneDeck.Core;
using PaneDeck.Core.Files;
using PaneDeck.Core.Navigation;
using PaneDeck.Core.Operations;
using Serilog;

namespace PaneDeck.App.ViewModels;

public sealed partial class PaneViewModel : ObservableObject
{
    private enum HistoryMode
    {
        None,
        Push,
        Reset,
    }

    private readonly IIconProvider _icons;
    private readonly FileOperationService _operations;
    private readonly FileClipboard _clipboard;
    private readonly IFileDialogService _dialogs;
    private readonly NavigationHistory _history = new();
    private readonly List<FileEntry> _selection = [];
    private CancellationTokenSource? _loadCts;
    private int _loadVersion;
    private string? _pendingSelectName;
    private CancellationTokenSource? _operationCts;

    public PaneViewModel(
        string title,
        bool showHiddenFiles,
        IIconProvider? icons = null,
        FileOperationService? operations = null,
        FileClipboard? clipboard = null,
        IFileDialogService? dialogs = null)
    {
        Title = title;
        _icons = icons ?? NullIconProvider.Instance;
        _operations = operations ?? new FileOperationService();
        _clipboard = clipboard ?? new FileClipboard();
        _dialogs = dialogs ?? NullFileDialogService.Instance;
        ShowHiddenFiles = showHiddenFiles;
        CurrentPath = AppPaths.HomeDirectory;
        DisplayName = GetDisplayName(CurrentPath);
        PathInput = CurrentPath;
        _history.Reset(CurrentPath);
        BuildBreadcrumbs(CurrentPath);

        var initialTab = new PaneTab(DisplayName, CurrentPath)
        {
            IsActive = true,
            CanClose = false,
            ShowHiddenFiles = ShowHiddenFiles,
            Sort = Sort,
        };
        Tabs.Add(initialTab);
        _activeTab = initialTab;
    }

    public event EventHandler? Activated;

    /// <summary>文件操作完成后触发，让同一窗口的其他窗格刷新。</summary>
    public event EventHandler? FilesChanged;

    public string Title { get; }

    public ObservableCollection<PaneTab> Tabs { get; } = [];

    [ObservableProperty]
    private PaneTab _activeTab = null!;

    public int ActiveTabIndex => Tabs.IndexOf(ActiveTab);

    public ObservableCollection<FileEntry> Entries { get; } = [];

    public ObservableCollection<BreadcrumbSegment> Breadcrumbs { get; } = [];

    public IReadOnlyList<FileEntry> Selection => _selection;

    [ObservableProperty]
    private string _currentPath;

    [ObservableProperty]
    private string _displayName;

    [ObservableProperty]
    private string _pathInput;

    [ObservableProperty]
    private FileEntry? _selectedEntry;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private string _selectionText = string.Empty;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _isOperating;

    [ObservableProperty]
    private string _operationText = string.Empty;

    [ObservableProperty]
    private double _operationFraction;

    [ObservableProperty]
    private bool _showHiddenFiles;

    [ObservableProperty]
    private SortSpec _sort = SortSpec.Default;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public bool IsEmpty => !IsLoading && !HasError && Entries.Count == 0;

    public bool CanGoBack => _history.CanGoBack;

    public bool CanGoForward => _history.CanGoForward;

    public string HiddenLabel => ShowHiddenFiles ? "隐藏文件：开" : "隐藏文件：关";

    public string NameHeader => HeaderText("名称", SortColumn.Name);

    public string KindHeader => HeaderText("类型", SortColumn.Kind);

    public string SizeHeader => HeaderText("大小", SortColumn.Size);

    public string ModifiedHeader => HeaderText("修改时间", SortColumn.Modified);

    partial void OnShowHiddenFilesChanged(bool value) => OnPropertyChanged(nameof(HiddenLabel));

    partial void OnSortChanged(SortSpec value)
    {
        OnPropertyChanged(nameof(NameHeader));
        OnPropertyChanged(nameof(KindHeader));
        OnPropertyChanged(nameof(SizeHeader));
        OnPropertyChanged(nameof(ModifiedHeader));
    }

    private string HeaderText(string label, SortColumn column) =>
        Sort.Column != column
            ? label
            : Sort.Direction == SortDirection.Ascending ? $"{label} ↑" : $"{label} ↓";

    partial void OnErrorMessageChanged(string? value) => RefreshState();

    partial void OnIsLoadingChanged(bool value) => RefreshState();

    public Task InitializeAsync() => LoadAsync(CurrentPath, HistoryMode.Reset);

    [RelayCommand]
    public Task NavigateAsync(string? path) => LoadAsync(path, HistoryMode.Push);

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private async Task BackAsync()
    {
        var target = _history.PeekBack();
        if (target is null)
        {
            return;
        }

        if (await LoadAsync(target, HistoryMode.None) && _history.MoveBack(target))
        {
            NotifyHistoryState();
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private async Task ForwardAsync()
    {
        var target = _history.PeekForward();
        if (target is null)
        {
            return;
        }

        if (await LoadAsync(target, HistoryMode.None) && _history.MoveForward(target))
        {
            NotifyHistoryState();
        }
    }

    [RelayCommand]
    private Task GoUpAsync()
    {
        var parent = Directory.GetParent(CurrentPath)?.FullName;
        return parent is null ? Task.CompletedTask : LoadAsync(parent, HistoryMode.Push);
    }

    [RelayCommand]
    public Task RefreshAsync() => LoadAsync(CurrentPath, HistoryMode.None);

    [RelayCommand]
    private Task CommitPathAsync() => NavigateAsync(PathInput);

    [RelayCommand]
    private Task ToggleHiddenAsync()
    {
        ShowHiddenFiles = !ShowHiddenFiles;
        return LoadAsync(CurrentPath, HistoryMode.None);
    }

    [RelayCommand]
    private Task SortByAsync(string? column)
    {
        if (!Enum.TryParse<SortColumn>(column, ignoreCase: true, out var parsed))
        {
            return Task.CompletedTask;
        }

        Sort = Sort.Toggle(parsed);
        return LoadAsync(CurrentPath, HistoryMode.None);
    }

    public Task NavigateBreadcrumbAsync(BreadcrumbSegment? segment) =>
        segment is null ? Task.CompletedTask : NavigateAsync(segment.Path);

    [RelayCommand]
    private void BeginRename()
    {
        var entry = SelectedEntry ?? _selection.LastOrDefault();
        if (entry is null)
        {
            return;
        }

        foreach (var item in Entries)
        {
            item.IsEditing = false;
        }

        entry.EditName = entry.Name;
        entry.IsEditing = true;
        SelectedEntry = entry;
        SelectionText = "重命名：Enter 确认，Esc 取消";
    }

    public void CancelRename(FileEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        entry.EditName = entry.Name;
        entry.IsEditing = false;
        SelectionText = string.Empty;
    }

    public async Task CommitRenameAsync(FileEntry? entry)
    {
        if (entry is null || !entry.IsEditing)
        {
            return;
        }

        var newName = entry.EditName;
        var validation = NameValidator.Validate(newName);
        if (!validation.IsValid)
        {
            ErrorMessage = validation.Error;
            return;
        }

        if (string.Equals(entry.Name, newName, StringComparison.Ordinal))
        {
            entry.IsEditing = false;
            SelectionText = string.Empty;
            return;
        }

        var target = Path.Combine(CurrentPath, newName);
        var targetExists = File.Exists(target) || Directory.Exists(target);
        var caseOnly = NameValidator.NamesEqual(entry.Name, newName);

        if (targetExists && !caseOnly)
        {
            ErrorMessage = "目标名称已存在";
            return;
        }

        try
        {
            if (caseOnly)
            {
                var temporary = Path.Combine(CurrentPath, $".panedeck-rename-{Guid.NewGuid():N}");
                Move(entry.FullPath, temporary, entry.IsDirectory);
                Move(temporary, target, entry.IsDirectory);
            }
            else
            {
                Move(entry.FullPath, target, entry.IsDirectory);
            }

            _operations.RecordRename(entry.FullPath, target);
            entry.IsEditing = false;
            _pendingSelectName = newName;
            ErrorMessage = null;
            SelectionText = string.Empty;
            await LoadAsync(CurrentPath, HistoryMode.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            ErrorMessage = $"重命名失败：{ex.Message}";
        }
    }

    [RelayCommand]
    private void CopySelection()
    {
        if (_selection.Count == 0)
        {
            ErrorMessage = "未选中任何项目";
            return;
        }

        _clipboard.Set(_selection.Select(entry => entry.FullPath), cut: false);
        SelectionText = $"已复制 {_selection.Count} 项，⌘V 粘贴";
        ErrorMessage = null;
    }

    [RelayCommand]
    private void CutSelection()
    {
        if (_selection.Count == 0)
        {
            ErrorMessage = "未选中任何项目";
            return;
        }

        _clipboard.Set(_selection.Select(entry => entry.FullPath), cut: true);
        SelectionText = $"已剪切 {_selection.Count} 项，⌘V 粘贴";
        ErrorMessage = null;
    }

    [RelayCommand]
    public async Task PasteAsync()
    {
        if (!_clipboard.HasItems)
        {
            ErrorMessage = "剪贴板为空";
            return;
        }

        var existing = _clipboard.Paths
            .Where(path => File.Exists(path) || Directory.Exists(path))
            .ToArray();
        if (existing.Length == 0)
        {
            ErrorMessage = "剪贴板中的项目已不存在";
            _clipboard.Clear();
            return;
        }

        var cut = _clipboard.IsCut;
        var paths = cut
            ? existing.Where(path => !string.Equals(Path.GetDirectoryName(path), CurrentPath, StringComparison.Ordinal)).ToArray()
            : existing;
        if (paths.Length == 0)
        {
            SelectionText = "项目已在当前文件夹";
            return;
        }

        var result = await RunOperationAsync(
            cut ? "移动" : "复制",
            (options, cancellationToken) => cut
                ? _operations.MoveAsync(paths, CurrentPath, options, cancellationToken)
                : _operations.CopyAsync(paths, CurrentPath, options, cancellationToken));

        if (cut && !result.Canceled && result.Failed == 0)
        {
            _clipboard.Clear();
        }
    }

    [RelayCommand]
    public async Task DeleteSelectionAsync()
    {
        if (_selection.Count == 0)
        {
            ErrorMessage = "未选中任何项目";
            return;
        }

        var count = _selection.Count;
        var confirmed = await _dialogs.ConfirmAsync(
            "移到废纸篓",
            $"确定把选中的 {count} 项移到废纸篓吗？可从废纸篓恢复。");
        if (!confirmed)
        {
            return;
        }

        var paths = _selection.Select(entry => entry.FullPath).ToArray();
        await RunOperationAsync(
            "移到废纸篓",
            (options, cancellationToken) => _operations.TrashAsync(paths, options.Progress, cancellationToken));
        SetSelection([]);
    }

    [RelayCommand]
    public async Task NewFolderAsync()
    {
        var name = await _dialogs.PromptForNameAsync("新建文件夹", "输入文件夹名称：", "新建文件夹");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var result = _operations.CreateDirectory(CurrentPath, name);
        if (!result.Success || result.Path is null)
        {
            ErrorMessage = result.Error ?? "新建文件夹失败";
            return;
        }

        _pendingSelectName = Path.GetFileName(result.Path);
        ErrorMessage = null;
        SelectionText = $"已新建 {_pendingSelectName}";
        await LoadAsync(CurrentPath, HistoryMode.None);
    }

    [RelayCommand]
    public async Task UndoAsync()
    {
        var result = await _operations.UndoLastAsync();
        if (!result.Success)
        {
            ErrorMessage = result.Message;
            return;
        }

        ErrorMessage = null;
        SelectionText = result.Message;
        await LoadAsync(CurrentPath, HistoryMode.None);
    }

    [RelayCommand]
    private void CancelOperation() => _operationCts?.Cancel();

    private Task<ConflictResolution> ResolveConflictAsync(FileConflict conflict, CancellationToken cancellationToken)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return _dialogs.ResolveConflictAsync(conflict);
        }

        var completion = new TaskCompletionSource<ConflictResolution>(TaskCreationOptions.RunContinuationsAsynchronously);
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                completion.SetResult(await _dialogs.ResolveConflictAsync(conflict));
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });
        return completion.Task;
    }

    private async Task<OperationResult> RunOperationAsync(
        string verb,
        Func<FileOperationOptions, CancellationToken, Task<OperationResult>> action)
    {
        if (IsOperating)
        {
            return new OperationResult(0, 0, 0, false, []);
        }

        using var cancellation = new CancellationTokenSource();
        _operationCts = cancellation;
        IsOperating = true;
        OperationText = verb;
        OperationFraction = 0;
        ErrorMessage = null;

        var options = new FileOperationOptions
        {
            ResolveConflict = ResolveConflictAsync,
            Progress = new Progress<OperationProgress>(progress =>
            {
                OperationText = progress.TotalItems > 0
                    ? $"{verb} {progress.CompletedItems}/{progress.TotalItems}"
                    : verb;
                OperationFraction = progress.Fraction;
            }),
        };

        try
        {
            var result = await action(options, cancellation.Token);
            if (result.Canceled)
            {
                SelectionText = $"{verb}已取消";
            }
            else if (result.Failed > 0)
            {
                ErrorMessage = result.Errors.FirstOrDefault()?.Message ?? $"{verb}失败";
                SelectionText = $"{verb}：{result.Completed} 完成，{result.Failed} 失败";
            }
            else
            {
                SelectionText = $"{verb}完成：{result.Completed} 项";
            }

            if (result.Completed > 0)
            {
                await LoadAsync(CurrentPath, HistoryMode.None);
                FilesChanged?.Invoke(this, EventArgs.Empty);
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            SelectionText = $"{verb}已取消";
            return new OperationResult(0, 0, 0, true, []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            ErrorMessage = $"{verb}失败：{ex.Message}";
            return new OperationResult(0, 0, 0, false, [new OperationError(CurrentPath, ex.Message)]);
        }
        finally
        {
            IsOperating = false;
            OperationText = string.Empty;
            OperationFraction = 0;
            _operationCts = null;
        }
    }

    public void Activate()
    {
        IsActive = true;
        Activated?.Invoke(this, EventArgs.Empty);
    }

    public void SetSelection(IEnumerable<FileEntry> entries)
    {
        _selection.Clear();
        _selection.AddRange(entries);
        SelectedEntry = _selection.LastOrDefault();
        SelectionText = _selection.Count > 1 ? $"已选 {_selection.Count} 项" : string.Empty;
    }

    public async Task DropAsync(IReadOnlyList<string> paths, string targetDirectory, bool copy)
    {
        if (paths.Count == 0 || !Directory.Exists(targetDirectory))
        {
            return;
        }

        var sources = copy
            ? paths
            : paths.Where(path => !string.Equals(
                Path.GetDirectoryName(path),
                targetDirectory.TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.Ordinal)).ToArray();
        if (sources.Count == 0)
        {
            return;
        }

        await RunOperationAsync(
            copy ? "复制" : "移动",
            (options, cancellationToken) => copy
                ? _operations.CopyAsync(sources, targetDirectory, options, cancellationToken)
                : _operations.MoveAsync(sources, targetDirectory, options, cancellationToken));
    }

    public void ActivateSelected()
    {
        var entry = SelectedEntry ?? _selection.LastOrDefault();
        if (entry is null)
        {
            return;
        }

        if (entry.IsDirectory)
        {
            _ = NavigateAsync(entry.FullPath);
            return;
        }

        OpenFile(entry);
    }

    [RelayCommand]
    public Task NewTabAsync()
    {
        SaveActiveTab();
        var tab = new PaneTab(DisplayName, CurrentPath)
        {
            ShowHiddenFiles = ShowHiddenFiles,
            Sort = Sort,
        };
        Tabs.Add(tab);
        UpdateTabCloseState();
        return SelectTabAsync(tab);
    }

    public Task CloseTabAsync(PaneTab? tab)
    {
        if (tab is null || Tabs.Count <= 1)
        {
            return Task.CompletedTask;
        }

        var index = Tabs.IndexOf(tab);
        if (index < 0)
        {
            return Task.CompletedTask;
        }

        var wasActive = ReferenceEquals(tab, ActiveTab);
        Tabs.Remove(tab);
        UpdateTabCloseState();

        if (!wasActive)
        {
            return Task.CompletedTask;
        }

        var next = Tabs[Math.Min(index, Tabs.Count - 1)];
        return SelectTabAsync(next, saveCurrent: false);
    }

    public Task SelectTabAsync(PaneTab? tab) => SelectTabAsync(tab, saveCurrent: true);

    private async Task SelectTabAsync(PaneTab? tab, bool saveCurrent)
    {
        if (tab is null || !Tabs.Contains(tab) || ReferenceEquals(tab, ActiveTab))
        {
            return;
        }

        if (saveCurrent)
        {
            SaveActiveTab();
        }

        foreach (var item in Tabs)
        {
            item.IsActive = ReferenceEquals(item, tab);
        }

        ActiveTab = tab;
        ShowHiddenFiles = tab.ShowHiddenFiles;
        Sort = tab.Sort;

        if (await LoadAsync(tab.Path, HistoryMode.None))
        {
            _history.Restore(tab.BackPaths, tab.Path, tab.ForwardPaths);
            NotifyHistoryState();
        }
    }

    [RelayCommand]
    public Task SelectTabByIndexAsync(int index) =>
        index >= 0 && index < Tabs.Count ? SelectTabAsync(Tabs[index]) : Task.CompletedTask;

    [RelayCommand]
    public Task SelectNextTabAsync()
    {
        if (Tabs.Count < 2)
        {
            return Task.CompletedTask;
        }

        var index = (Tabs.IndexOf(ActiveTab) + 1) % Tabs.Count;
        return SelectTabAsync(Tabs[index]);
    }

    [RelayCommand]
    public Task SelectPreviousTabAsync()
    {
        if (Tabs.Count < 2)
        {
            return Task.CompletedTask;
        }

        var index = (Tabs.IndexOf(ActiveTab) - 1 + Tabs.Count) % Tabs.Count;
        return SelectTabAsync(Tabs[index]);
    }

    public async Task RestoreTabsAsync(IReadOnlyList<string?>? paths, int activeIndex)
    {
        var restored = paths?
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path!)
            .ToList() ?? [];

        if (restored.Count == 0)
        {
            restored.Add(CurrentPath);
        }

        Tabs.Clear();
        foreach (var path in restored)
        {
            Tabs.Add(new PaneTab(GetDisplayName(path), path)
            {
                ShowHiddenFiles = ShowHiddenFiles,
                Sort = Sort,
            });
        }

        var index = Math.Clamp(activeIndex, 0, Tabs.Count - 1);
        foreach (var item in Tabs)
        {
            item.IsActive = ReferenceEquals(item, Tabs[index]);
        }

        ActiveTab = Tabs[index];
        UpdateTabCloseState();
        await LoadAsync(ActiveTab.Path, HistoryMode.Reset);
    }

    private void SaveActiveTab()
    {
        if (ActiveTab is null)
        {
            return;
        }

        ActiveTab.Path = CurrentPath;
        ActiveTab.Header = DisplayName;
        ActiveTab.Sort = Sort;
        ActiveTab.ShowHiddenFiles = ShowHiddenFiles;
        ActiveTab.BackPaths = _history.SnapshotBack();
        ActiveTab.ForwardPaths = _history.SnapshotForward();
    }

    private void UpdateTabCloseState()
    {
        foreach (var tab in Tabs)
        {
            tab.CanClose = Tabs.Count > 1;
        }
    }

    private async Task<bool> LoadAsync(string? path, HistoryMode mode)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            ErrorMessage = "路径不能为空";
            return false;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path, CurrentPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            ErrorMessage = "路径格式无效";
            return false;
        }

        if (!Directory.Exists(fullPath))
        {
            ErrorMessage = "目录不存在或不可访问";
            return false;
        }

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        var version = Interlocked.Increment(ref _loadVersion);

        IsLoading = true;
        ErrorMessage = null;
        RefreshState();

        try
        {
            var entries = await DirectoryReader.ReadAsync(
                fullPath,
                ShowHiddenFiles,
                Sort,
                cts.Token);

            if (cts.IsCancellationRequested || version != Volatile.Read(ref _loadVersion))
            {
                return false;
            }

            Entries.Clear();
            foreach (var entry in entries)
            {
                Entries.Add(new FileEntry(entry, _icons));
            }

            CurrentPath = fullPath;
            DisplayName = GetDisplayName(fullPath);
            PathInput = fullPath;
            Status = $"{Entries.Count} 项";
            BuildBreadcrumbs(fullPath);
            if (ActiveTab is not null)
            {
                ActiveTab.Path = fullPath;
                ActiveTab.Header = DisplayName;
            }

            if (mode == HistoryMode.Push)
            {
                _history.Push(fullPath);
            }
            else if (mode == HistoryMode.Reset)
            {
                _history.Reset(fullPath);
            }

            ApplyPendingSelection();
            NotifyHistoryState();
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            if (version == Volatile.Read(ref _loadVersion))
            {
                PathInput = CurrentPath;
                ErrorMessage = "macOS 未授权访问该文件夹。请允许 PaneDeck，或在“系统设置 > 隐私与安全性 > 文件与文件夹”中开启访问。";
                Status = "未授权";
            }

            return false;
        }
        catch (IOException ex)
        {
            if (version == Volatile.Read(ref _loadVersion))
            {
                PathInput = CurrentPath;
                ErrorMessage = ex.Message;
                Status = ex.Message;
            }

            return false;
        }
        finally
        {
            if (version == Volatile.Read(ref _loadVersion))
            {
                IsLoading = false;
                RefreshState();
            }
        }
    }

    private void ApplyPendingSelection()
    {
        if (_pendingSelectName is null)
        {
            return;
        }

        var match = Entries.FirstOrDefault(entry =>
            string.Equals(entry.Name, _pendingSelectName, StringComparison.OrdinalIgnoreCase));
        _pendingSelectName = null;
        if (match is not null)
        {
            SelectedEntry = match;
            SetSelection([match]);
        }
    }

    private void BuildBreadcrumbs(string path)
    {
        Breadcrumbs.Clear();
        var root = Path.GetPathRoot(path) ?? "/";
        Breadcrumbs.Add(new BreadcrumbSegment(root, root));

        var relative = path[root.Length..];
        var current = root;
        foreach (var segment in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            Breadcrumbs.Add(new BreadcrumbSegment(segment, current));
        }
    }

    private void NotifyHistoryState()
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        BackCommand.NotifyCanExecuteChanged();
        ForwardCommand.NotifyCanExecuteChanged();
    }

    private void RefreshState()
    {
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void RevealSelected()
    {
        var entry = SelectedEntry ?? _selection.LastOrDefault();
        if (entry is null)
        {
            return;
        }

        try
        {
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = "/usr/bin/open",
                ArgumentList = { "-R", entry.FullPath },
                UseShellExecute = false,
            });
            process?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or IOException)
        {
            Status = ex.Message;
        }
    }

    private void OpenFile(FileEntry entry)
    {
        try
        {
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = "/usr/bin/open",
                ArgumentList = { entry.FullPath },
                UseShellExecute = false,
            });
            process?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or IOException)
        {
            Status = ex.Message;
        }
    }

    private static void Move(string source, string target, bool isDirectory)
    {
        if (isDirectory)
        {
            Directory.Move(source, target);
        }
        else
        {
            File.Move(source, target);
        }
    }

    private static string GetDisplayName(string path)
    {
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? path : name;
    }
}

public sealed record BreadcrumbSegment(string Name, string Path);
