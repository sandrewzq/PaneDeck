using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PaneDeck.App.Services;
using PaneDeck.Core.Files;

namespace PaneDeck.App.ViewModels;

public sealed partial class FileEntry : ObservableObject
{
    private readonly IIconProvider _icons;
    private Bitmap? _icon;
    private bool _iconRequested;

    public FileEntry(FileSystemEntry entry, IIconProvider icons)
        : this(entry.Name, entry.FullPath, entry.IsDirectory, entry.Size, entry.Modified, icons)
    {
        IsHidden = entry.IsHidden;
    }

    public FileEntry(
        string name,
        string fullPath,
        bool isDirectory,
        long size,
        DateTime modified,
        IIconProvider? icons = null)
    {
        Name = name;
        FullPath = fullPath;
        IsDirectory = isDirectory;
        Size = size;
        Modified = modified;
        _icons = icons ?? NullIconProvider.Instance;
        _editName = name;
    }

    public string Name { get; }

    public string FullPath { get; }

    public bool IsDirectory { get; }

    public long Size { get; }

    public DateTime Modified { get; }

    public bool IsHidden { get; }

    public string Glyph => IsDirectory ? "📁" : "📄";

    public string KindText =>
        IsDirectory
            ? "文件夹"
            : Path.GetExtension(Name).TrimStart('.').ToUpperInvariant() is { Length: > 0 } ext
                ? ext
                : "文件";

    public string SizeText => IsDirectory ? "—" : FormatSize(Size);

    public string ModifiedText => Modified.ToString("yyyy-MM-dd HH:mm");

    /// <summary>按需取图标；列表虚拟化只会为可见行触发。</summary>
    public Bitmap? Icon
    {
        get
        {
            if (!_iconRequested)
            {
                _iconRequested = true;
                LoadIconInBackground();
            }

            return _icon;
        }
    }

    private void LoadIconInBackground()
    {
        if (_icons is NullIconProvider)
        {
            return;
        }

        // 图标生成会走 NSWorkspace，必须在 UI 线程；先返回空图标，列表渲染后再补。
        Dispatcher.UIThread.Post(() =>
        {
            var icon = _icons.GetIcon(FullPath, 16, IsDirectory);
            if (icon is null)
            {
                return;
            }

            _icon = icon;
            OnPropertyChanged(nameof(Icon));
        }, DispatcherPriority.Background);
    }

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private string _editName;

    public bool IsNotEditing => !IsEditing;

    partial void OnIsEditingChanged(bool value) => OnPropertyChanged(nameof(IsNotEditing));

    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? $"{bytes} B"
            : $"{value:0.#} {units[unit]}";
    }
}
