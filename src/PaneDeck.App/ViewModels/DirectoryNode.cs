using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PaneDeck.App.ViewModels;

/// <summary>左侧目录树节点。子目录在展开时异步读取，避免启动时递归扫描。</summary>
public sealed partial class DirectoryNode : ObservableObject
{
    private readonly bool _includeHidden;
    private bool _loaded;
    private bool _loading;

    public DirectoryNode(string name, string path, bool includeHidden = false)
    {
        Name = name;
        Path = path;
        _includeHidden = includeHidden;

        // 先放一个占位子项，让 TreeView 显示展开箭头；展开后再替换成真实目录。
        if (!string.IsNullOrEmpty(path))
        {
            Children.Add(new DirectoryNode("…", string.Empty));
        }
    }

    public string Name { get; }

    public string Path { get; }

    public ObservableCollection<DirectoryNode> Children { get; } = [];

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isSelected;

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
        {
            _ = LoadChildrenAsync();
        }
    }

    public async Task LoadChildrenAsync()
    {
        if (_loaded || _loading || string.IsNullOrEmpty(Path))
        {
            return;
        }

        _loading = true;
        try
        {
            var children = await Task.Run(() =>
            {
                try
                {
                    return Directory.EnumerateDirectories(Path)
                        .Select(path => new DirectoryInfo(path))
                        .Where(info => _includeHidden || !info.Name.StartsWith('.'))
                        .OrderBy(info => info.Name, StringComparer.CurrentCultureIgnoreCase)
                        .Select(info => new DirectoryNode(info.Name, info.FullName, _includeHidden))
                        .ToList();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    return [];
                }
            });

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Children.Clear();
                foreach (var child in children)
                {
                    Children.Add(child);
                }
            });
            _loaded = true;
        }
        finally
        {
            _loading = false;
        }
    }
}
