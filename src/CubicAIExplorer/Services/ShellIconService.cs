using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using CubicAIExplorer.Models;

namespace CubicAIExplorer.Services;

public sealed class ShellIconService : IShellIconService
{
    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_OPENICON = 0x000000002;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    private const uint SHGFI_LINKOVERLAY = 0x000008000;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;
    private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

    private readonly ConcurrentDictionary<string, BitmapSource?> _cache = new(StringComparer.OrdinalIgnoreCase);

    private int _shellLookups;

    /// <summary>Number of icons fetched from the shell so far, i.e. cache misses (diagnostics / smoke tests).</summary>
    public int ShellLookups => Volatile.Read(ref _shellLookups);

    public BitmapSource? GetIcon(string path, FileSystemItemType itemType, bool smallIcon = true, bool openFolder = false,
        bool plainFolder = false)
    {
        // An ordinary folder always gets the generic folder icon, so all of them share one
        // cache entry and none is looked at on disk. Looking each one up by path meant a
        // Directory.Exists plus a shell query per folder, on the UI thread - with a
        // thousand folders on a network share that is what froze the list and the tree.
        plainFolder = plainFolder && itemType == FileSystemItemType.Directory;
        var cacheKey = BuildCacheKey(path, itemType, smallIcon, openFolder, plainFolder);
        return _cache.GetOrAdd(cacheKey, _ =>
        {
            Interlocked.Increment(ref _shellLookups);
            return LoadIcon(path, itemType, smallIcon, openFolder, plainFolder);
        });
    }

    private static string BuildCacheKey(string path, FileSystemItemType itemType, bool smallIcon, bool openFolder,
        bool plainFolder)
    {
        var sizeKey = smallIcon ? "sm" : "lg";
        // Only folder-like items have a distinct open state; keep the flag off
        // the key for files so their extension-keyed cache stays deduplicated.
        var openKey = openFolder && itemType != FileSystemItemType.File ? ":open" : string.Empty;
        if (itemType == FileSystemItemType.File)
        {
            var extension = Path.GetExtension(path);
            return $"file:{extension}:{sizeKey}";
        }

        if (itemType == FileSystemItemType.Bookmark)
        {
            return $"bookmark:{path}:{sizeKey}{openKey}";
        }

        if (plainFolder)
        {
            // '|' cannot occur in a path, so this never collides with a path key.
            return $"path:|folder|:{sizeKey}{openKey}";
        }

        return $"path:{path}:{sizeKey}{openKey}";
    }

    private static BitmapSource? LoadIcon(string path, FileSystemItemType itemType, bool smallIcon, bool openFolder,
        bool plainFolder)
    {
        try
        {
            var flags = SHGFI_ICON | (smallIcon ? SHGFI_SMALLICON : SHGFI_LARGEICON);
            if (openFolder && itemType != FileSystemItemType.File)
                flags |= SHGFI_OPENICON;
            var fileAttributes = FILE_ATTRIBUTE_NORMAL;
            var shellPath = path;

            if (itemType == FileSystemItemType.File)
            {
                shellPath = string.IsNullOrWhiteSpace(Path.GetExtension(path)) ? ".txt" : Path.GetExtension(path);
                flags |= SHGFI_USEFILEATTRIBUTES;
            }
            else if (itemType == FileSystemItemType.Directory || itemType == FileSystemItemType.Drive || itemType == FileSystemItemType.Bookmark)
            {
                fileAttributes = FILE_ATTRIBUTE_DIRECTORY;

                if (itemType == FileSystemItemType.Bookmark)
                    flags |= SHGFI_LINKOVERLAY;

                if (plainFolder || itemType == FileSystemItemType.Bookmark || !Directory.Exists(path))
                {
                    flags |= SHGFI_USEFILEATTRIBUTES;
                    shellPath = "C:\\dummy_folder";
                }
            }

            var fileInfo = new SHFILEINFO();
            var result = SHGetFileInfo(
                shellPath,
                fileAttributes,
                ref fileInfo,
                (uint)Marshal.SizeOf<SHFILEINFO>(),
                flags);

            if ((result == IntPtr.Zero || fileInfo.hIcon == IntPtr.Zero) && (flags & SHGFI_USEFILEATTRIBUTES) == 0)
            {
                flags |= SHGFI_USEFILEATTRIBUTES;
                result = SHGetFileInfo(
                    "C:\\dummy_folder",
                    FILE_ATTRIBUTE_DIRECTORY,
                    ref fileInfo,
                    (uint)Marshal.SizeOf<SHFILEINFO>(),
                    flags);
            }

            if (result == IntPtr.Zero || fileInfo.hIcon == IntPtr.Zero)
                return null;

            try
            {
                var image = Imaging.CreateBitmapSourceFromHIcon(
                    fileInfo.hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally
            {
                DestroyIcon(fileInfo.hIcon);
            }
        }
        catch
        {
            return null;
        }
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

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
