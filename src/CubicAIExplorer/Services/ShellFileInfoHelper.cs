using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using CubicAIExplorer.Models;

namespace CubicAIExplorer.Services;

public static class ShellFileInfoHelper
{
    private const uint SHGFI_DISPLAYNAME = 0x000000200;
    private const uint SHGFI_TYPENAME = 0x000000400;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;
    private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

    public static string? TryGetDisplayName(string path)
        => GetShellInfo(path, SHGFI_DISPLAYNAME, inferItemType: null).DisplayName;

    public static string? TryGetTypeName(string path, FileSystemItemType itemType)
        => GetShellInfo(path, SHGFI_TYPENAME, itemType).TypeName;

    // Type text per extension ("" = no extension) and for a plain folder, filled on first use.
    private const string PlainFolderCacheKey = "<folder>";
    private static readonly ConcurrentDictionary<string, string?> TypeNameCache = new(StringComparer.OrdinalIgnoreCase);
    private static int _typeNameShellLookups;

    /// <summary>Number of shell calls made for type names so far (diagnostics / smoke tests).</summary>
    public static int TypeNameShellLookups => Volatile.Read(ref _typeNameShellLookups);

    /// <summary>
    /// Type text for an item of a folder listing, without touching the item itself: a file's
    /// type follows from its extension and a plain folder's is always the same, so the shell is
    /// asked once per extension (SHGFI_USEFILEATTRIBUTES - no disk or network access) and the
    /// answer is reused. On a network share the per-item lookup cost several round trips each.
    /// Only folders the shell may treat specially (read-only / system, i.e. desktop.ini
    /// candidates) and drives are still looked up by path.
    /// </summary>
    public static string? GetListingTypeName(string path, FileSystemItemType itemType, FileAttributes attributes)
    {
        switch (itemType)
        {
            case FileSystemItemType.File:
                var extension = Path.GetExtension(path);
                return TypeNameCache.GetOrAdd(extension, static ext =>
                    GetTypeNameFromAttributes(ext.Length == 0 ? "file" : ext, FILE_ATTRIBUTE_NORMAL));
            case FileSystemItemType.Directory when IsPlainFolder(attributes):
                return TypeNameCache.GetOrAdd(PlainFolderCacheKey, static _ =>
                    GetTypeNameFromAttributes("folder", FILE_ATTRIBUTE_DIRECTORY));
            default:
                return TryGetTypeName(path, itemType);
        }
    }

    /// <summary>
    /// True for a folder the shell shows with the generic folder icon and type: it only looks
    /// for a desktop.ini (custom icon, localized name) in folders marked read-only or system.
    /// Junctions, mount points and other reparse points have their own icon and type too.
    /// False when the attributes are unknown (not read from disk).
    /// </summary>
    public static bool IsPlainFolder(FileAttributes attributes)
        => attributes.HasFlag(FileAttributes.Directory)
            && (attributes & (FileAttributes.ReadOnly | FileAttributes.System | FileAttributes.ReparsePoint)) == 0;

    private static string? GetTypeNameFromAttributes(string name, uint attributes)
    {
        Interlocked.Increment(ref _typeNameShellLookups);
        var shellInfo = new SHFILEINFO();
        var result = SHGetFileInfo(
            name,
            attributes,
            ref shellInfo,
            (uint)Marshal.SizeOf<SHFILEINFO>(),
            SHGFI_TYPENAME | SHGFI_USEFILEATTRIBUTES);

        return result == IntPtr.Zero ? null : NullIfWhiteSpace(shellInfo.szTypeName);
    }

    private static ShellFileInfo GetShellInfo(string path, uint flags, FileSystemItemType? inferItemType)
    {
        if (string.IsNullOrWhiteSpace(path))
            return ShellFileInfo.Empty;

        if ((flags & SHGFI_TYPENAME) != 0)
            Interlocked.Increment(ref _typeNameShellLookups);

        var shellInfo = new SHFILEINFO();
        var attributes = FILE_ATTRIBUTE_NORMAL;
        var actualFlags = flags;

        if (!PathExists(path))
        {
            actualFlags |= SHGFI_USEFILEATTRIBUTES;
            attributes = inferItemType is FileSystemItemType.Directory or FileSystemItemType.Drive
                ? FILE_ATTRIBUTE_DIRECTORY
                : LooksLikeDirectoryPath(path)
                    ? FILE_ATTRIBUTE_DIRECTORY
                    : FILE_ATTRIBUTE_NORMAL;
        }

        var result = SHGetFileInfo(
            path,
            attributes,
            ref shellInfo,
            (uint)Marshal.SizeOf<SHFILEINFO>(),
            actualFlags);

        return result == IntPtr.Zero
            ? ShellFileInfo.Empty
            : new ShellFileInfo(NullIfWhiteSpace(shellInfo.szDisplayName), NullIfWhiteSpace(shellInfo.szTypeName));
    }

    private static string? NullIfWhiteSpace(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value;

    private static bool PathExists(string path) => File.Exists(path) || Directory.Exists(path);

    private static bool LooksLikeDirectoryPath(string path)
    {
        if (path.EndsWith('\\') || path.EndsWith('/'))
            return true;

        return string.IsNullOrWhiteSpace(Path.GetExtension(path));
    }

    private readonly record struct ShellFileInfo(string? DisplayName, string? TypeName)
    {
        public static ShellFileInfo Empty => new(null, null);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(
        string pszPath,
        uint dwFileAttributes,
        ref SHFILEINFO psfi,
        uint cbFileInfo,
        uint uFlags);
}
