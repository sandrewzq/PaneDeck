using System.Reflection;
using System.Runtime.InteropServices;

namespace PaneDeck.Native;

internal static class NativeMethods
{
    private const string LibraryName = "panedeck_native";

    static NativeMethods()
    {
        NativeLibrary.SetDllImportResolver(typeof(NativeMethods).Assembly, Resolve);
    }

    [DllImport(LibraryName, EntryPoint = "pd_abi_version", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int AbiVersion();

    [DllImport(LibraryName, EntryPoint = "pd_icon_for_path", CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr IconForPath([MarshalAs(UnmanagedType.LPUTF8Str)] string path);

    [DllImport(LibraryName, EntryPoint = "pd_free_string", CallingConvention = CallingConvention.Cdecl)]
    internal static extern void FreeString(IntPtr value);

    [DllImport(LibraryName, EntryPoint = "pd_free_bytes", CallingConvention = CallingConvention.Cdecl)]
    internal static extern long FreeBytes([MarshalAs(UnmanagedType.LPUTF8Str)] string path);

    [DllImport(LibraryName, EntryPoint = "pd_trash_item", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int TrashItem([MarshalAs(UnmanagedType.LPUTF8Str)] string path);

    [DllImport(LibraryName, EntryPoint = "pd_trash_item_path", CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr TrashItemPath([MarshalAs(UnmanagedType.LPUTF8Str)] string path);

    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, LibraryName, StringComparison.Ordinal))
        {
            return IntPtr.Zero;
        }

        foreach (var candidate in Candidates())
        {
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out var handle))
            {
                return handle;
            }
        }

        return IntPtr.Zero;
    }

    private static IEnumerable<string> Candidates()
    {
        var configured = Environment.GetEnvironmentVariable("PANEDECK_NATIVE_PATH");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            yield return Path.GetFullPath(configured);
        }

        var baseDirectory = AppContext.BaseDirectory;
        yield return Path.Combine(baseDirectory, "libpanedeck_native.dylib");
        yield return Path.Combine(baseDirectory, "runtimes", "osx-arm64", "native", "libpanedeck_native.dylib");
        yield return Path.GetFullPath(Path.Combine(baseDirectory, "..", "Resources", "libpanedeck_native.dylib"));
        yield return Path.GetFullPath(Path.Combine(baseDirectory, "..", "..", "..", "..", "artifacts", "native", "libpanedeck_native.dylib"));
    }
}
