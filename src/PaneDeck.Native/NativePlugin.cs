using System.Runtime.InteropServices;

namespace PaneDeck.Native;

/// <summary>
/// 原生层封装。库缺失时所有方法安全降级，不抛异常。
/// </summary>
public sealed class NativePlugin
{
    private readonly Lazy<bool> _available;

    public NativePlugin()
    {
        _available = new Lazy<bool>(Probe, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public bool IsAvailable => _available.Value;

    public int AbiVersion
    {
        get
        {
            if (!IsAvailable)
            {
                return 0;
            }

            try
            {
                return NativeMethods.AbiVersion();
            }
            catch (Exception ex) when (IsNativeFailure(ex))
            {
                return 0;
            }
        }
    }

    public byte[]? GetIconPng(string path)
    {
        if (!IsAvailable || string.IsNullOrEmpty(path))
        {
            return null;
        }

        var pointer = IntPtr.Zero;
        try
        {
            pointer = NativeMethods.IconForPath(path);
            if (pointer == IntPtr.Zero)
            {
                return null;
            }

            var base64 = Marshal.PtrToStringUTF8(pointer);
            return string.IsNullOrEmpty(base64) ? null : Convert.FromBase64String(base64);
        }
        catch (Exception ex) when (IsNativeFailure(ex) || ex is FormatException)
        {
            return null;
        }
        finally
        {
            if (pointer != IntPtr.Zero)
            {
                NativeMethods.FreeString(pointer);
            }
        }
    }

    public long GetFreeBytes(string path)
    {
        if (!IsAvailable || string.IsNullOrEmpty(path))
        {
            return -1;
        }

        try
        {
            return NativeMethods.FreeBytes(path);
        }
        catch (Exception ex) when (IsNativeFailure(ex))
        {
            return -1;
        }
    }

    public bool TryTrash(string path) => TryTrash(path, out _);

    public bool TryTrash(string path, out string? trashedPath)
    {
        trashedPath = null;
        if (!IsAvailable || string.IsNullOrEmpty(path))
        {
            return false;
        }

        var pointer = IntPtr.Zero;
        try
        {
            pointer = NativeMethods.TrashItemPath(path);
            if (pointer == IntPtr.Zero)
            {
                return false;
            }

            trashedPath = Marshal.PtrToStringUTF8(pointer);
            return !string.IsNullOrEmpty(trashedPath);
        }
        catch (Exception ex) when (IsNativeFailure(ex))
        {
            return false;
        }
        finally
        {
            if (pointer != IntPtr.Zero)
            {
                NativeMethods.FreeString(pointer);
            }
        }
    }

    private static bool Probe()
    {
        try
        {
            return NativeMethods.AbiVersion() > 0;
        }
        catch (Exception ex) when (IsNativeFailure(ex))
        {
            return false;
        }
    }

    private static bool IsNativeFailure(Exception ex) =>
        ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException;
}
