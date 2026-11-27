using Avalonia.Media.Imaging;

namespace PaneDeck.App.Services;

/// <summary>文件图标提供方。实现负责按路径和尺寸缓存。</summary>
public interface IIconProvider
{
    Bitmap? GetIcon(string path, int size, bool isDirectory = false);
}

/// <summary>无原生层或测试环境下的空实现。</summary>
public sealed class NullIconProvider : IIconProvider
{
    public static NullIconProvider Instance { get; } = new();

    public Bitmap? GetIcon(string path, int size, bool isDirectory = false) => null;
}
