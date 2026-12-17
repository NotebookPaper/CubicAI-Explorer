using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows;
using ComDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;
using WpfDataObject = System.Windows.IDataObject;

namespace CubicAIExplorer.Services;

/// <summary>What staging a virtual-file drop produced.</summary>
/// <param name="StagingFolder">The temp folder holding the content.</param>
/// <param name="TopLevelPaths">The files and folders directly in it - what is then moved to the drop target.</param>
/// <param name="Errors">One line per item that could not be read.</param>
public sealed record VirtualFileDropResult(string StagingFolder, IReadOnlyList<string> TopLevelPaths, IReadOnlyList<string> Errors);

/// <summary>
/// The COM half of a virtual-file drop: asks the drag's data object for each file's content
/// (FileContents, by index - which WPF's own GetData cannot do) and writes it to a staging
/// folder. Has to run on the thread that received the drop, while the drop is being
/// handled: the data object belongs to the program the files are dragged from.
/// </summary>
public static class VirtualFileDropReader
{
    public static bool HasVirtualFiles(WpfDataObject? data)
    {
        if (data == null)
            return false;

        try
        {
            return data.GetDataPresent(VirtualFileDrop.ContentsFormat)
                && (data.GetDataPresent(VirtualFileDrop.DescriptorFormatW) || data.GetDataPresent(VirtualFileDrop.DescriptorFormatA));
        }
        catch (COMException)
        {
            return false;
        }
    }

    public static IReadOnlyList<VirtualFileDescriptor> ReadDescriptors(WpfDataObject data)
    {
        foreach (var (format, unicode) in new[] { (VirtualFileDrop.DescriptorFormatW, true), (VirtualFileDrop.DescriptorFormatA, false) })
        {
            try
            {
                if (!data.GetDataPresent(format))
                    continue;

                var bytes = data.GetData(format) switch
                {
                    MemoryStream memory => memory.ToArray(),
                    byte[] array => array,
                    _ => null
                };
                var descriptors = VirtualFileDrop.ParseFileGroupDescriptor(bytes, unicode);
                if (descriptors.Count > 0)
                    return descriptors;
            }
            catch (COMException)
            {
            }
        }

        return [];
    }

    public static VirtualFileDropResult Stage(WpfDataObject data)
    {
        var descriptors = ReadDescriptors(data);
        var stagingFolder = VirtualFileDrop.CreateStagingFolder();
        var errors = new List<string>();
        var comData = data as ComDataObject;

        foreach (var descriptor in descriptors)
        {
            try
            {
                VirtualFileDrop.StageFile(stagingFolder, descriptor, output =>
                {
                    if (comData == null)
                        throw new NotSupportedException("The drag does not give access to its file contents.");

                    CopyContents(comData, descriptor, output);
                });
            }
            catch (Exception ex)
            {
                errors.Add($"{descriptor.RelativePath}: {ex.Message}");
            }
        }

        var topLevel = VirtualFileDrop.GetTopLevelNames(descriptors)
            .Select(name => Path.Combine(stagingFolder, name))
            .Where(static path => File.Exists(path) || Directory.Exists(path))
            .ToArray();
        return new VirtualFileDropResult(stagingFolder, topLevel, errors);
    }

    private static void CopyContents(ComDataObject data, VirtualFileDescriptor descriptor, Stream output)
    {
        var format = new FORMATETC
        {
            cfFormat = unchecked((short)DataFormats.GetDataFormat(VirtualFileDrop.ContentsFormat).Id),
            dwAspect = DVASPECT.DVASPECT_CONTENT,
            lindex = descriptor.Index,
            ptd = IntPtr.Zero,
            tymed = TYMED.TYMED_ISTREAM | TYMED.TYMED_HGLOBAL
        };

        data.GetData(ref format, out var medium);
        try
        {
            switch (medium.tymed)
            {
                case TYMED.TYMED_ISTREAM:
                    CopyFromComStream(medium.unionmember, output);
                    break;
                case TYMED.TYMED_HGLOBAL:
                    CopyFromGlobalMemory(medium.unionmember, descriptor.Size, output);
                    break;
                default:
                    // TYMED_ISTORAGE: a whole Outlook message rather than an attachment.
                    throw new NotSupportedException($"Content is offered as {medium.tymed}, which is not supported.");
            }
        }
        finally
        {
            ReleaseStgMedium(ref medium);
        }
    }

    private static void CopyFromComStream(IntPtr streamPointer, Stream output)
    {
        if (streamPointer == IntPtr.Zero)
            throw new IOException("The source returned no content stream.");

        var stream = (IStream)Marshal.GetObjectForIUnknown(streamPointer);
        var bytesReadPointer = Marshal.AllocCoTaskMem(sizeof(int));
        try
        {
            try
            {
                // Some sources hand the stream over positioned at its end.
                stream.Seek(0, 0 /* STREAM_SEEK_SET */, IntPtr.Zero);
            }
            catch (COMException)
            {
            }
            catch (NotImplementedException)
            {
            }

            var buffer = new byte[81920];
            while (true)
            {
                Marshal.WriteInt32(bytesReadPointer, 0);
                stream.Read(buffer, buffer.Length, bytesReadPointer);
                var read = Marshal.ReadInt32(bytesReadPointer);
                if (read <= 0)
                    break;

                output.Write(buffer, 0, read);
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(bytesReadPointer);
            Marshal.ReleaseComObject(stream);
        }
    }

    private static void CopyFromGlobalMemory(IntPtr handle, long? expectedSize, Stream output)
    {
        if (handle == IntPtr.Zero)
            throw new IOException("The source returned no content.");

        // GlobalSize may be rounded up past the file's real size.
        var size = (long)GlobalSize(handle).ToUInt64();
        if (expectedSize is { } expected && expected >= 0 && expected < size)
            size = expected;

        var pointer = GlobalLock(handle);
        if (pointer == IntPtr.Zero)
            throw new IOException("The content could not be read from memory.");

        try
        {
            var buffer = new byte[81920];
            long offset = 0;
            while (offset < size)
            {
                var chunk = (int)Math.Min(buffer.Length, size - offset);
                Marshal.Copy(new IntPtr(pointer.ToInt64() + offset), buffer, 0, chunk);
                output.Write(buffer, 0, chunk);
                offset += chunk;
            }
        }
        finally
        {
            GlobalUnlock(handle);
        }
    }

    [DllImport("ole32.dll")]
    private static extern void ReleaseStgMedium(ref STGMEDIUM medium);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr GlobalSize(IntPtr handle);
}
