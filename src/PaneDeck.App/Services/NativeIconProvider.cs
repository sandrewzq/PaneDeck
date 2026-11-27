using Avalonia.Media.Imaging;
using PaneDeck.Native;

namespace PaneDeck.App.Services;

/// <summary>把原生 NSWorkspace 图标解码成 Avalonia Bitmap，并按路径+尺寸缓存。</summary>
public sealed class NativeIconProvider : IIconProvider
{
    private readonly NativePlugin _native;
    private readonly Dictionary<(string Key, int Size), Bitmap?> _cache = new();
    private readonly object _gate = new();

    public NativeIconProvider(NativePlugin native)
    {
        ArgumentNullException.ThrowIfNull(native);
        _native = native;
    }

    public Bitmap? GetIcon(string path, int size, bool isDirectory = false)
    {
        if (string.IsNullOrEmpty(path) || size <= 0 || !_native.IsAvailable)
        {
            return null;
        }

        // 目录共用一个图标；文件按扩展名复用，避免每个条目都走一次 NSWorkspace。
        // 自定义图标暂不区分，换取大目录下的首屏速度。
        var key = isDirectory
            ? ("__dir__", size)
            : ($"ext:{Path.GetExtension(path).ToLowerInvariant()}", size);
        lock (_gate)
        {
            if (_cache.TryGetValue(key, out var cached))
            {
                return cached;
            }
        }

        var icon = Decode(_native.GetIconPng(path));

        lock (_gate)
        {
            _cache[key] = icon;
        }

        return icon;
    }

    private static Bitmap? Decode(byte[]? png)
    {
        if (png is null || png.Length == 0)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(png, writable: false);
            return new Bitmap(stream);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"图标解码失败: {ex.Message}");
            return null;
        }
    }
}
