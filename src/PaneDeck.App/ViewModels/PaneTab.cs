using CommunityToolkit.Mvvm.ComponentModel;
using PaneDeck.Core.Files;

namespace PaneDeck.App.ViewModels;

/// <summary>
/// 一个窗格标签页保存的导航状态。目录内容由 PaneViewModel 在切换时重新加载。
/// </summary>
public sealed partial class PaneTab : ObservableObject
{
    public PaneTab(string header, string path)
    {
        _header = header;
        _path = path;
    }

    [ObservableProperty]
    private string _header;

    [ObservableProperty]
    private string _path;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _canClose;

    [ObservableProperty]
    private SortSpec _sort = SortSpec.Default;

    [ObservableProperty]
    private bool _showHiddenFiles;

    public IReadOnlyList<string> BackPaths { get; set; } = [];

    public IReadOnlyList<string> ForwardPaths { get; set; } = [];
}
