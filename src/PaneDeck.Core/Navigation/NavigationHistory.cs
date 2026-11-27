namespace PaneDeck.Core.Navigation;

/// <summary>
/// 单个窗格的导航历史。只保存已成功加载过的目录。
/// </summary>
public sealed class NavigationHistory
{
    private readonly Stack<string> _back = new();
    private readonly Stack<string> _forward = new();

    public string? Current { get; private set; }

    public bool CanGoBack => _back.Count > 0;

    public bool CanGoForward => _forward.Count > 0;

    public void Reset(string path)
    {
        _back.Clear();
        _forward.Clear();
        Current = path;
    }

    /// <summary>记录一次新的导航，并清空前进栈。</summary>
    public void Push(string path)
    {
        if (Current is not null)
        {
            _back.Push(Current);
        }

        Current = path;
        _forward.Clear();
    }

    public string? PeekBack() => CanGoBack ? _back.Peek() : null;

    public string? PeekForward() => CanGoForward ? _forward.Peek() : null;

    /// <summary>后退栈快照，栈顶在前，用于标签页切换时保存状态。</summary>
    public IReadOnlyList<string> SnapshotBack() => _back.ToArray();

    /// <summary>前进栈快照，栈顶在前，用于标签页切换时保存状态。</summary>
    public IReadOnlyList<string> SnapshotForward() => _forward.ToArray();

    /// <summary>恢复标签页保存的历史；快照均为栈顶在前。</summary>
    public void Restore(IReadOnlyList<string> back, string current, IReadOnlyList<string> forward)
    {
        _back.Clear();
        _forward.Clear();
        for (var index = back.Count - 1; index >= 0; index--)
        {
            _back.Push(back[index]);
        }

        for (var index = forward.Count - 1; index >= 0; index--)
        {
            _forward.Push(forward[index]);
        }

        Current = current;
    }

    /// <summary>加载成功后提交后退：当前目录进入前进栈，后退栈弹出目标。</summary>
    public bool MoveBack(string expectedTarget)
    {
        if (!CanGoBack || !string.Equals(_back.Peek(), expectedTarget, StringComparison.Ordinal))
        {
            return false;
        }

        if (Current is not null)
        {
            _forward.Push(Current);
        }

        Current = _back.Pop();
        return true;
    }

    /// <summary>加载成功后提交前进：当前目录进入后退栈，前进栈弹出目标。</summary>
    public bool MoveForward(string expectedTarget)
    {
        if (!CanGoForward || !string.Equals(_forward.Peek(), expectedTarget, StringComparison.Ordinal))
        {
            return false;
        }

        if (Current is not null)
        {
            _back.Push(Current);
        }

        Current = _forward.Pop();
        return true;
    }
}
