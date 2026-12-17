using System.IO;
using System.Text;

namespace CubicAIExplorer.Services;

/// <summary>One entry of a FileGroupDescriptor: a file or folder that exists only inside the drag.</summary>
/// <param name="Index">Position in the descriptor - the index its content is asked for with.</param>
/// <param name="RelativePath">Checked path below the drop target, with '\' between sub-folders.</param>
public sealed record VirtualFileDescriptor(
    int Index,
    string RelativePath,
    bool IsDirectory,
    long? Size,
    DateTime? LastWriteTimeUtc);

/// <summary>
/// Drags that carry no real files: items of a zip folder shown in Explorer, Outlook
/// attachments, files dragged from a browser. They come as a list of names
/// (FileGroupDescriptorW, or the ANSI FileGroupDescriptor) plus one FileContents per name.
/// This class is the part that needs no COM: reading the list and checking the names.
/// The names come from another program and are joined to the drop target, so nothing
/// that could leave the target folder is let through.
/// </summary>
public static class VirtualFileDrop
{
    public const string DescriptorFormatW = "FileGroupDescriptorW";
    public const string DescriptorFormatA = "FileGroupDescriptor";
    public const string ContentsFormat = "FileContents";

    // FILEDESCRIPTOR layout (shlobj_core.h), the same for A and W up to the name.
    private const int FlagsOffset = 0;
    private const int AttributesOffset = 36;
    private const int LastWriteTimeOffset = 56;
    private const int SizeHighOffset = 64;
    private const int SizeLowOffset = 68;
    private const int NameOffset = 72;
    private const int NameLength = 260;
    private const int DescriptorSizeW = NameOffset + NameLength * 2;
    private const int DescriptorSizeA = NameOffset + NameLength;

    private const uint FD_ATTRIBUTES = 0x4;
    private const uint FD_WRITESTIME = 0x20;
    private const uint FD_FILESIZE = 0x40;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;

    /// <summary>More entries than any real drag has; a count beyond it is a broken or hostile descriptor.</summary>
    public const int MaxEntries = 100_000;

    /// <summary>
    /// Reads a FILEGROUPDESCRIPTOR. Entries with a name that cannot be used safely are left
    /// out; the others keep their original index. Never throws on malformed data.
    /// </summary>
    public static IReadOnlyList<VirtualFileDescriptor> ParseFileGroupDescriptor(byte[]? data, bool unicode)
    {
        var result = new List<VirtualFileDescriptor>();
        if (data == null || data.Length < 4)
            return result;

        var count = BitConverter.ToUInt32(data, 0);
        var entrySize = unicode ? DescriptorSizeW : DescriptorSizeA;
        if (count > MaxEntries)
            return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < count; i++)
        {
            var offset = 4 + i * entrySize;
            if (offset + entrySize > data.Length)
                break;

            var flags = BitConverter.ToUInt32(data, offset + FlagsOffset);
            var rawName = ReadName(data, offset + NameOffset, unicode);

            var relativePath = SanitizeRelativePath(rawName);
            // The same name twice (two attachments called image.png) would overwrite each other.
            if (relativePath == null || !seen.Add(relativePath))
                continue;

            var isDirectory = (flags & FD_ATTRIBUTES) != 0
                && (BitConverter.ToUInt32(data, offset + AttributesOffset) & FILE_ATTRIBUTE_DIRECTORY) != 0;

            long? size = null;
            if ((flags & FD_FILESIZE) != 0)
            {
                size = ((long)BitConverter.ToUInt32(data, offset + SizeHighOffset) << 32)
                    | BitConverter.ToUInt32(data, offset + SizeLowOffset);
            }

            DateTime? lastWrite = null;
            if ((flags & FD_WRITESTIME) != 0)
            {
                var fileTime = BitConverter.ToInt64(data, offset + LastWriteTimeOffset);
                try
                {
                    if (fileTime > 0)
                        lastWrite = DateTime.FromFileTimeUtc(fileTime);
                }
                catch (ArgumentOutOfRangeException)
                {
                }
            }

            result.Add(new VirtualFileDescriptor(i, relativePath, isDirectory, size, lastWrite));
        }

        return result;
    }

    // The name up to its terminator. ANSI names are in the system code page, which
    // Marshal knows (Encoding.Default is UTF-8 on .NET).
    private static string ReadName(byte[] data, int offset, bool unicode)
    {
        if (unicode)
        {
            var chars = 0;
            while (chars < NameLength && (data[offset + chars * 2] != 0 || data[offset + chars * 2 + 1] != 0))
                chars++;
            return Encoding.Unicode.GetString(data, offset, chars * 2);
        }

        var length = 0;
        while (length < NameLength && data[offset + length] != 0)
            length++;
        if (length == 0)
            return string.Empty;

        var handle = System.Runtime.InteropServices.GCHandle.Alloc(data, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            return System.Runtime.InteropServices.Marshal.PtrToStringAnsi(handle.AddrOfPinnedObject() + offset, length) ?? string.Empty;
        }
        finally
        {
            handle.Free();
        }
    }

    private static readonly char[] ForbiddenNameChars = ['<', '>', ':', '"', '|', '?', '*'];

    /// <summary>
    /// A descriptor name as a path below the drop target, or null when it must not be used:
    /// empty, rooted ("C:\x", "\\server\x", "\x"), climbing ("..\x"), or with characters a
    /// file name cannot have (':' also rules out drive letters and alternate data streams).
    /// </summary>
    public static string? SanitizeRelativePath(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        if (name[0] is '\\' or '/')
            return null;

        // A folder entry may end in a separator.
        var segments = new List<string>();
        foreach (var rawSegment in name.TrimEnd('\\', '/').Split('\\', '/'))
        {
            // Windows drops trailing dots and spaces itself; "." and ".." end up empty here.
            var segment = rawSegment.TrimEnd(' ', '.');
            if (rawSegment == ".")
                continue;
            if (segment.Length == 0)
                return null;
            if (segment.IndexOfAny(ForbiddenNameChars) >= 0 || segment.Any(static c => c < ' '))
                return null;

            segments.Add(segment);
        }

        return segments.Count == 0 ? null : string.Join('\\', segments);
    }

    /// <summary>The first path segments: what ends up directly in the drop target.</summary>
    public static IReadOnlyList<string> GetTopLevelNames(IEnumerable<VirtualFileDescriptor> descriptors)
    {
        return descriptors
            .Select(static descriptor => descriptor.RelativePath.Split('\\')[0])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>A new, empty folder under the user's temp folder for the content of one drop.</summary>
    public static string CreateStagingFolder()
    {
        var path = Path.Combine(Path.GetTempPath(), "CubicAIExplorer", "DropStaging", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Where a descriptor's content goes below the staging folder. Checked once more
    /// against the folder itself: the result must stay inside it.
    /// </summary>
    public static string GetStagedPath(string stagingFolder, VirtualFileDescriptor descriptor)
    {
        var root = Path.GetFullPath(stagingFolder).TrimEnd(Path.DirectorySeparatorChar);
        var relative = descriptor.RelativePath.Replace('\\', Path.DirectorySeparatorChar);
        var full = Path.GetFullPath(Path.Combine(root, relative));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"'{descriptor.RelativePath}' would be written outside the drop folder.");

        return full;
    }

    /// <summary>
    /// Writes one virtual file into the staging folder. A file that cannot be written
    /// completely is removed again - nothing half-written is left to be copied on.
    /// </summary>
    public static string StageFile(string stagingFolder, VirtualFileDescriptor descriptor, Action<Stream> writeContent)
    {
        var path = GetStagedPath(stagingFolder, descriptor);
        if (descriptor.IsDirectory)
        {
            Directory.CreateDirectory(path);
            return path;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                writeContent(output);

            if (descriptor.LastWriteTimeUtc is { } lastWrite)
                File.SetLastWriteTimeUtc(path, lastWrite);
        }
        catch
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            throw;
        }

        return path;
    }
}
