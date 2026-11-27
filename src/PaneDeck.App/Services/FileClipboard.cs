namespace PaneDeck.App.Services;

/// <summary>
/// 进程内文件剪贴板。系统剪贴板只保存文本，这里显式保存路径与剪切/复制意图。
/// </summary>
public sealed class FileClipboard
{
    private string[] _paths = [];

    public IReadOnlyList<string> Paths => _paths;

    public bool IsCut { get; private set; }

    public bool HasItems => _paths.Length > 0;

    public void Set(IEnumerable<string> paths, bool cut)
    {
        _paths = paths.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct().ToArray();
        IsCut = cut;
    }

    public void Clear()
    {
        _paths = [];
        IsCut = false;
    }
}
