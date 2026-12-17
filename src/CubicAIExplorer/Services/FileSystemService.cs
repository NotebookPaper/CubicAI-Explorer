using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.VisualBasic.FileIO;
using CubicAIExplorer.Models;

namespace CubicAIExplorer.Services;

public sealed class FileSystemService : IFileSystemService
{
    public IReadOnlyList<FileSystemItem> GetDrives()
    {
        return DriveInfo.GetDrives()
            .Where(d => d.IsReady)
            .Select(d => new FileSystemItem
            {
                Name = $"{d.Name.TrimEnd('\\')} ({d.VolumeLabel})",
                FullPath = d.RootDirectory.FullName,
                ItemType = FileSystemItemType.Drive,
                Size = d.TotalSize,
                DateModified = DateTime.MinValue,
                DateCreated = DateTime.MinValue,
                ShellTypeName = ShellFileInfoHelper.TryGetTypeName(d.RootDirectory.FullName, FileSystemItemType.Drive) ?? string.Empty
            })
            .ToList();
    }

    public string GetDisplayName(string path)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null)
            return path;

        var displayName = ShellFileInfoHelper.TryGetDisplayName(sanitized);
        if (!string.IsNullOrWhiteSpace(displayName))
            return displayName;

        var trimmed = sanitized.TrimEnd('\\');
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(name) ? sanitized : name;
    }

    public string? ResolveDirectoryPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var rawPath = path.Trim();
        var knownFolderPath = ResolveKnownFolderAlias(rawPath);
        if (!string.IsNullOrWhiteSpace(knownFolderPath))
            return knownFolderPath;

        var sanitized = SanitizePath(rawPath);
        return sanitized != null && Directory.Exists(sanitized) ? sanitized : null;
    }

    public IReadOnlyList<FileSystemItem> GetDirectoryContents(string path, bool showHidden = false)
        => ListDirectory(path, showHidden).Items;

    private const string FolderUnreachableMessage = "The folder does not exist or cannot be reached.";

    public DirectoryListing ListDirectory(string path, bool showHidden = false)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return new DirectoryListing([], "The path is not valid.");

        var items = new List<FileSystemItem>();
        var files = new List<FileSystemItem>();
        string? error = null;

        try
        {
            var dirInfo = new DirectoryInfo(sanitized);
            if (!dirInfo.Exists) return new DirectoryListing([], FolderUnreachableMessage);

            // One pass over the folder (it used to be read twice, once for folders and once
            // for files - two full listings over the network); folders still come first.
            foreach (var entry in dirInfo.EnumerateFileSystemInfos())
            {
                var attributes = entry.Attributes;
                if (!showHidden && attributes.HasFlag(FileAttributes.Hidden)) continue;
                if (attributes.HasFlag(FileAttributes.System)) continue;

                if (entry is DirectoryInfo dir)
                    items.Add(CreateItem(dir));
                else if (entry is FileInfo file)
                    files.Add(CreateItem(file));
            }
        }
        catch (UnauthorizedAccessException ex) { error = ex.Message; }
        catch (IOException ex) { error = ex.Message; }

        // After a failure this is whatever was read before it (a share that dropped mid-listing).
        items.AddRange(files);
        return new DirectoryListing(items, error);
    }

    public IReadOnlyList<FileSystemItem> GetSubDirectories(string path, bool showHidden = false)
        => TryGetSubDirectories(path, showHidden) ?? [];

    public IReadOnlyList<FileSystemItem>? TryGetSubDirectories(string path, bool showHidden = false)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return null;

        try
        {
            var dirInfo = new DirectoryInfo(sanitized);
            if (!dirInfo.Exists) return null;

            return dirInfo.EnumerateDirectories()
                .Where(d => !d.Attributes.HasFlag(FileAttributes.System)
                    && (showHidden || !d.Attributes.HasFlag(FileAttributes.Hidden)))
                .Select(CreateItem)
                .OrderBy(static item => item.Name, NaturalStringComparer.Instance)
                .ToList();
        }
        catch (UnauthorizedAccessException) { return null; }
        catch (IOException) { return null; }
    }

    public bool HasSubDirectories(string path, bool showHidden = false)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return false;

        try
        {
            // No separate existence check: a missing folder throws an IOException below, and
            // this runs once per folder-tree child (one network round trip less for each).
            return new DirectoryInfo(sanitized).EnumerateDirectories()
                .Any(d => !d.Attributes.HasFlag(FileAttributes.System)
                    && (showHidden || !d.Attributes.HasFlag(FileAttributes.Hidden)));
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }

    public IReadOnlyList<string> GetFiles(string path, bool showHidden = false)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return [];

        try
        {
            var dirInfo = new DirectoryInfo(sanitized);
            if (!dirInfo.Exists) return [];

            return dirInfo.EnumerateFiles()
                .Where(file => !file.Attributes.HasFlag(FileAttributes.System)
                    && (showHidden || !file.Attributes.HasFlag(FileAttributes.Hidden)))
                .Select(static file => file.FullName)
                .ToList();
        }
        catch (UnauthorizedAccessException) { return []; }
        catch (IOException) { return []; }
    }

    public bool DirectoryExists(string path)
    {
        var sanitized = SanitizePath(path);
        return sanitized != null && Directory.Exists(sanitized);
    }

    public bool FileExists(string path)
    {
        var sanitized = SanitizePath(path);
        return sanitized != null && File.Exists(sanitized);
    }

    public string GetParentPath(string path)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return path;
        return Directory.GetParent(sanitized)?.FullName ?? sanitized;
    }

    public void OpenFile(string path)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return;
        if (!File.Exists(sanitized)) return;

        var psi = new ProcessStartInfo
        {
            FileName = sanitized,
            UseShellExecute = true
        };
        Process.Start(psi);
    }

    public void RevealInExplorer(string path)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return;
        if (!File.Exists(sanitized) && !Directory.Exists(sanitized)) return;

        if (!TryRevealMultipleInExplorer([sanitized]))
        {
            var psi = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{sanitized}\"",
                UseShellExecute = true
            };
            Process.Start(psi);
        }
    }

    public void RevealInExplorer(IEnumerable<string> paths)
    {
        var sanitizedPaths = paths
            .Select(SanitizePath)
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Cast<string>()
            .Where(path => File.Exists(path) || Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (sanitizedPaths.Length == 0)
            return;

        if (!TryRevealMultipleInExplorer(sanitizedPaths))
            RevealInExplorer(sanitizedPaths[0]);
    }

    // A zip opens as a folder in Windows Explorer (its compressed-folder view).
    // Explorer is started on the file itself rather than through the .zip association,
    // which may belong to another archiver.
    public void OpenZipInExplorer(string path)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return;
        if (!File.Exists(sanitized)) return;

        Process.Start(CreateExplorerOpenStartInfo(sanitized));
    }

    // The path is quoted: it may contain spaces, and a share path starts with two backslashes.
    public static ProcessStartInfo CreateExplorerOpenStartInfo(string path)
    {
        return new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{path}\"",
            UseShellExecute = true
        };
    }

    public void OpenInDefaultApp(string path)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return;

        var psi = new ProcessStartInfo
        {
            FileName = sanitized,
            UseShellExecute = true
        };
        try
        {
            Process.Start(psi);
        }
        catch
        {
            // Fallback for directories if ShellExecute on path directly fails
            psi.FileName = "explorer.exe";
            psi.Arguments = $"\"{sanitized}\"";
            Process.Start(psi);
        }
    }

    public void LaunchExternalTool(string toolPath, string? arguments, string? workingDirectory = null)
    {
        var sanitizedToolPath = SanitizePath(toolPath);
        if (sanitizedToolPath == null)
            throw new ArgumentException("The tool path is invalid.", nameof(toolPath));

        if (!File.Exists(sanitizedToolPath))
            throw new FileNotFoundException("The external tool does not exist.", sanitizedToolPath);

        var sanitizedWorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory)
            ? null
            : SanitizePath(workingDirectory);
        if (sanitizedWorkingDirectory != null && !Directory.Exists(sanitizedWorkingDirectory))
            sanitizedWorkingDirectory = null;

        var processStartInfo = new ProcessStartInfo
        {
            FileName = sanitizedToolPath,
            Arguments = arguments?.Trim() ?? string.Empty,
            UseShellExecute = true,
            WorkingDirectory = sanitizedWorkingDirectory
                ?? Path.GetDirectoryName(sanitizedToolPath)
                ?? string.Empty
        };

        Process.Start(processStartInfo);
    }

    public void ExecuteShellVerb(string path, string verb)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null)
            throw new ArgumentException("The path is invalid.", nameof(path));

        if (!File.Exists(sanitized) && !Directory.Exists(sanitized))
            throw new FileNotFoundException("The target path does not exist.", sanitized);

        if (string.IsNullOrWhiteSpace(verb))
            throw new ArgumentException("The shell verb is required.", nameof(verb));

        var info = new SHELLEXECUTEINFO
        {
            cbSize = Marshal.SizeOf<SHELLEXECUTEINFO>(),
            lpVerb = verb.Trim(),
            lpFile = sanitized,
            nShow = 5,
            fMask = 0x0000000C
        };

        if (!ShellExecuteEx(ref info))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    public void EmptyRecycleBin()
    {
        const uint flags = (uint)(ShEmptyRecycleBinFlags.NoProgressUi | ShEmptyRecycleBinFlags.NoSound);
        var result = SHEmptyRecycleBin(IntPtr.Zero, null, flags);
        if (result != 0)
            Marshal.ThrowExceptionForHR(result);
    }

    public void ShowNativeProperties(string path)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null) return;

        var info = new SHELLEXECUTEINFO();
        info.cbSize = Marshal.SizeOf(info);
        info.lpVerb = "properties";
        info.lpFile = sanitized;
        info.nShow = 5; // SW_SHOW
        info.fMask = 0x0000000C; // SEE_MASK_INVOKEIDLIST

        ShellExecuteEx(ref info);
    }

    public void ShowNativeProperties(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            ShowNativeProperties(path);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO lpExecInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHEmptyRecycleBinW")]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    [Flags]
    private enum ShEmptyRecycleBinFlags : uint
    {
        NoConfirmation = 0x00000001,
        NoProgressUi = 0x00000002,
        NoSound = 0x00000004
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHELLEXECUTEINFO
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public string lpVerb;
        public string lpFile;
        public string lpParameters;
        public string lpDirectory;
        public int nShow;
        public IntPtr hInstApp;
        public IntPtr lpIDList;
        public string lpClass;
        public IntPtr hkeyClass;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr hProcess;
    }

    public IReadOnlyList<FileTransferResult> CopyFiles(
        IEnumerable<string> sourcePaths,
        string destinationDirectory,
        FileTransferCollisionResolution collisionResolution = FileTransferCollisionResolution.KeepBoth,
        IFileOperationContext? operationContext = null)
    {
        var results = new List<FileTransferResult>();
        var destination = SanitizePath(destinationDirectory);
        if (destination == null || !Directory.Exists(destination)) return results;

        var sanitizedSources = sourcePaths
            .Select(SanitizePath)
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Cast<string>()
            .ToArray();

        // Progress counts files, not top-level items: one big folder is one item.
        // Without a context (undo, tests) nobody watches, so nothing is counted.
        var progress = new TransferProgress(operationContext, countsFiles: operationContext != null);
        if (operationContext != null)
        {
            try
            {
                progress.Total = CountFilesToCopy(sanitizedSources, progress);
            }
            catch (OperationCanceledException)
            {
                // Cancelled while counting: nothing was copied yet.
            }
        }

        foreach (var source in sanitizedSources)
        {
            // A cancelled copy returns what it did instead of throwing it away: the items
            // already copied stay in the results (and in undo), the rest are marked Canceled
            // without another look at the disk.
            if (progress.IsCancellationRequested)
            {
                results.Add(new FileTransferResult(source, string.Empty, IsDirectory: false, FileTransferStatus.Canceled));
                continue;
            }

            if (File.Exists(source))
            {
                results.Add(CopyFile(source, destination, collisionResolution));
                progress.FileDone(source);
            }
            else if (Directory.Exists(source))
            {
                results.Add(CopyDirectory(source, destination, collisionResolution, progress));
            }
        }

        progress.ReportNow();
        return results;
    }

    public IReadOnlyList<FileTransferResult> MoveFiles(
        IEnumerable<string> sourcePaths,
        string destinationDirectory,
        FileTransferCollisionResolution collisionResolution = FileTransferCollisionResolution.KeepBoth,
        IFileOperationContext? operationContext = null)
    {
        var results = new List<FileTransferResult>();
        var destination = SanitizePath(destinationDirectory);
        if (destination == null || !Directory.Exists(destination)) return results;

        var sanitizedSources = sourcePaths
            .Select(SanitizePath)
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Cast<string>()
            .ToArray();

        // Steps are top-level items (a move on one volume is a rename, there is nothing to
        // count); a folder that has to be copied to another volume shows its files as detail.
        var progress = new TransferProgress(operationContext, countsFiles: false) { Total = sanitizedSources.Length };
        foreach (var source in sanitizedSources)
        {
            if (progress.IsCancellationRequested)
            {
                results.Add(new FileTransferResult(source, string.Empty, IsDirectory: false, FileTransferStatus.Canceled));
                continue;
            }

            if (File.Exists(source))
            {
                var sourceDir = Path.GetDirectoryName(source);
                if (!string.IsNullOrWhiteSpace(sourceDir)
                    && string.Equals(sourceDir.TrimEnd('\\'), destination.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    progress.StepDone(source);
                    continue;
                }

                results.Add(MoveFile(source, destination, collisionResolution));
            }
            else if (Directory.Exists(source))
            {
                var sourceParent = Path.GetDirectoryName(source.TrimEnd('\\'));
                if (!string.IsNullOrWhiteSpace(sourceParent)
                    && string.Equals(sourceParent.TrimEnd('\\'), destination.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    progress.StepDone(source);
                    continue;
                }

                results.Add(MoveDirectoryEntry(source, destination, collisionResolution, progress));
            }

            progress.StepDone(source);
        }

        progress.ReportNow();
        return results;
    }

    public void DeleteFiles(IEnumerable<string> paths, bool permanentDelete = false, IFileOperationContext? operationContext = null)
    {
        var sanitizedPaths = paths
            .Select(SanitizePath)
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Cast<string>()
            .ToArray();

        for (var i = 0; i < sanitizedPaths.Length; i++)
        {
            operationContext?.CancellationToken.ThrowIfCancellationRequested();
            var sanitized = sanitizedPaths[i];

            if (File.Exists(sanitized))
            {
                FileSystem.DeleteFile(
                    sanitized,
                    UIOption.OnlyErrorDialogs,
                    permanentDelete ? RecycleOption.DeletePermanently : RecycleOption.SendToRecycleBin);
            }
            else if (Directory.Exists(sanitized))
            {
                FileSystem.DeleteDirectory(
                    sanitized,
                    UIOption.OnlyErrorDialogs,
                    permanentDelete ? RecycleOption.DeletePermanently : RecycleOption.SendToRecycleBin);
            }

            operationContext?.ReportProgress(i + 1, sanitizedPaths.Length, Path.GetFileName(sanitized.TrimEnd('\\')));
        }
    }

    public string RenameFile(string path, string newName)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null || string.IsNullOrWhiteSpace(newName))
            return path;

        var parent = Path.GetDirectoryName(sanitized);
        if (string.IsNullOrWhiteSpace(parent))
            return sanitized;

        var targetName = newName.Trim();
        var targetPath = SanitizePath(Path.Combine(parent, targetName));
        if (targetPath == null)
            return sanitized;

        if (File.Exists(sanitized))
        {
            if (string.Equals(sanitized, targetPath, StringComparison.OrdinalIgnoreCase))
                return sanitized;

            var uniquePath = GetUniquePath(parent, Path.GetFileName(targetPath), isDirectory: false, sanitized);
            File.Move(sanitized, uniquePath);
            return uniquePath;
        }

        if (Directory.Exists(sanitized))
        {
            if (string.Equals(sanitized, targetPath, StringComparison.OrdinalIgnoreCase))
                return sanitized;

            var uniquePath = GetUniquePath(parent, Path.GetFileName(targetPath), isDirectory: true, sanitized);
            MoveDirectory(sanitized, uniquePath);
            return uniquePath;
        }

        return sanitized;
    }

    public string CreateFolder(string parentPath, string folderName)
    {
        var sanitizedParent = SanitizePath(parentPath);
        if (sanitizedParent == null || !Directory.Exists(sanitizedParent))
            return parentPath;

        var baseName = string.IsNullOrWhiteSpace(folderName) ? "New folder" : folderName.Trim();
        var targetPath = GetUniquePath(sanitizedParent, baseName, isDirectory: true);
        Directory.CreateDirectory(targetPath);
        return targetPath;
    }

    public string CreateFile(string parentPath, string fileName)
    {
        var sanitizedParent = SanitizePath(parentPath);
        if (sanitizedParent == null || !Directory.Exists(sanitizedParent))
            return parentPath;

        var baseName = string.IsNullOrWhiteSpace(fileName) ? "New file.txt" : fileName.Trim();
        var targetPath = GetUniquePath(sanitizedParent, baseName, isDirectory: false);
        File.WriteAllText(targetPath, string.Empty);
        return targetPath;
    }

    public string CreateFileFromTemplate(string parentPath, string templatePath, string? fileName = null)
    {
        var sanitizedParent = SanitizePath(parentPath);
        var sanitizedTemplate = SanitizePath(templatePath);
        if (sanitizedParent == null || sanitizedTemplate == null || !Directory.Exists(sanitizedParent) || !File.Exists(sanitizedTemplate))
            return parentPath;

        var baseName = string.IsNullOrWhiteSpace(fileName)
            ? Path.GetFileName(sanitizedTemplate)
            : fileName.Trim();
        var targetPath = GetUniquePath(sanitizedParent, baseName, isDirectory: false);
        File.Copy(sanitizedTemplate, targetPath, overwrite: false);
        return targetPath;
    }

    public void CreateSymbolicLink(string linkPath, string targetPath)
    {
        var sanitizedLink = SanitizePath(linkPath);
        var sanitizedTarget = SanitizePath(targetPath);
        if (sanitizedLink == null || sanitizedTarget == null) return;

        if (Directory.Exists(sanitizedTarget))
        {
            Directory.CreateSymbolicLink(sanitizedLink, sanitizedTarget);
        }
        else if (File.Exists(sanitizedTarget))
        {
            File.CreateSymbolicLink(sanitizedLink, sanitizedTarget);
        }
    }

    public IReadOnlyList<string> SplitFile(
        string sourcePath,
        long chunkSizeBytes,
        string? outputDirectory = null,
        IFileOperationContext? operationContext = null)
    {
        var sanitizedSource = SanitizePath(sourcePath);
        if (sanitizedSource == null || !File.Exists(sanitizedSource))
            throw new FileNotFoundException("The source file does not exist.", sourcePath);

        if (chunkSizeBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(chunkSizeBytes), "Chunk size must be greater than zero.");

        var sanitizedOutputDirectory = string.IsNullOrWhiteSpace(outputDirectory)
            ? Path.GetDirectoryName(sanitizedSource)
            : SanitizePath(outputDirectory);
        if (string.IsNullOrWhiteSpace(sanitizedOutputDirectory))
            throw new InvalidOperationException("The output directory is invalid.");

        Directory.CreateDirectory(sanitizedOutputDirectory);

        var sourceInfo = new FileInfo(sanitizedSource);
        var totalChunks = Math.Max(1, (int)((sourceInfo.Length + chunkSizeBytes - 1) / chunkSizeBytes));
        var suffixWidth = Math.Max(3, totalChunks.ToString().Length);
        var chunkPaths = Enumerable.Range(1, totalChunks)
            .Select(index => Path.Combine(
                sanitizedOutputDirectory,
                $"{Path.GetFileName(sanitizedSource)}.{index.ToString($"D{suffixWidth}")}"))
            .ToArray();

        var conflictingChunk = chunkPaths.FirstOrDefault(File.Exists);
        if (!string.IsNullOrWhiteSpace(conflictingChunk))
            throw new IOException($"The chunk file already exists: {Path.GetFileName(conflictingChunk)}");

        var createdChunks = new List<string>();
        try
        {
            using var input = new FileStream(sanitizedSource, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buffer = new byte[81920];

            for (var chunkIndex = 0; chunkIndex < chunkPaths.Length; chunkIndex++)
            {
                operationContext?.CancellationToken.ThrowIfCancellationRequested();

                var chunkPath = chunkPaths[chunkIndex];
                using var output = new FileStream(chunkPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                long remaining = Math.Min(chunkSizeBytes, input.Length - input.Position);
                while (remaining > 0)
                {
                    operationContext?.CancellationToken.ThrowIfCancellationRequested();
                    var bytesToRead = (int)Math.Min(buffer.Length, remaining);
                    var bytesRead = input.Read(buffer, 0, bytesToRead);
                    if (bytesRead <= 0)
                        break;

                    output.Write(buffer, 0, bytesRead);
                    remaining -= bytesRead;
                }

                createdChunks.Add(chunkPath);
                operationContext?.ReportProgress(chunkIndex + 1, chunkPaths.Length, Path.GetFileName(chunkPath));
            }

            return createdChunks;
        }
        catch
        {
            foreach (var chunkPath in createdChunks)
            {
                try
                {
                    if (File.Exists(chunkPath))
                        File.Delete(chunkPath);
                }
                catch
                {
                    // Best effort cleanup for partially-created chunk files.
                }
            }

            throw;
        }
    }

    public string JoinFile(string firstChunkPath, string outputPath, IFileOperationContext? operationContext = null)
    {
        var sanitizedFirstChunk = SanitizePath(firstChunkPath);
        var sanitizedOutput = SanitizePath(outputPath);
        if (sanitizedFirstChunk == null || !File.Exists(sanitizedFirstChunk))
            throw new FileNotFoundException("The first chunk file does not exist.", firstChunkPath);
        if (sanitizedOutput == null)
            throw new InvalidOperationException("The output path is invalid.");
        if (File.Exists(sanitizedOutput) || Directory.Exists(sanitizedOutput))
            throw new IOException("The output path already exists.");

        var chunkDirectory = Path.GetDirectoryName(sanitizedFirstChunk);
        var chunkSuffix = Path.GetExtension(sanitizedFirstChunk);
        if (string.IsNullOrWhiteSpace(chunkDirectory)
            || string.IsNullOrWhiteSpace(chunkSuffix)
            || !IsNumericChunkExtension(chunkSuffix))
        {
            throw new InvalidOperationException("The selected file is not a numbered chunk.");
        }

        var chunkBaseName = Path.GetFileNameWithoutExtension(sanitizedFirstChunk);
        var startIndex = int.Parse(chunkSuffix[1..]);
        if (startIndex != 1)
            throw new InvalidOperationException("Select the first chunk file (for example, .001).");

        var chunkWidth = chunkSuffix.Length - 1;
        var chunkFiles = Directory.EnumerateFiles(chunkDirectory, $"{chunkBaseName}.*")
            .Select(path => new
            {
                Path = path,
                Extension = Path.GetExtension(path)
            })
            .Where(static item => !string.IsNullOrWhiteSpace(item.Extension)
                && IsNumericChunkExtension(item.Extension))
            .Select(item => new
            {
                item.Path,
                Index = int.Parse(item.Extension[1..])
            })
            .OrderBy(static item => item.Index)
            .ToArray();

        if (chunkFiles.Length == 0 || chunkFiles[0].Index != 1)
            throw new InvalidOperationException("No valid chunk sequence was found.");

        for (var i = 0; i < chunkFiles.Length; i++)
        {
            if (chunkFiles[i].Index != i + 1)
                throw new InvalidOperationException("The chunk sequence is incomplete.");
        }

        var outputDirectory = Path.GetDirectoryName(sanitizedOutput);
        if (!string.IsNullOrWhiteSpace(outputDirectory))
            Directory.CreateDirectory(outputDirectory);

        try
        {
            using var output = new FileStream(sanitizedOutput, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var buffer = new byte[81920];

            for (var i = 0; i < chunkFiles.Length; i++)
            {
                operationContext?.CancellationToken.ThrowIfCancellationRequested();

                using var input = new FileStream(chunkFiles[i].Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                int bytesRead;
                while ((bytesRead = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    operationContext?.CancellationToken.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, bytesRead);
                }

                operationContext?.ReportProgress(
                    i + 1,
                    chunkFiles.Length,
                    $"{chunkBaseName}.{chunkFiles[i].Index.ToString($"D{chunkWidth}")}");
            }

            return sanitizedOutput;
        }
        catch
        {
            try
            {
                if (File.Exists(sanitizedOutput))
                    File.Delete(sanitizedOutput);
            }
            catch
            {
                // Best effort cleanup for partially-written join output.
            }

            throw;
        }
    }

    public FileChecksumSet ComputeChecksums(string path, IFileOperationContext? operationContext = null)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null || !File.Exists(sanitized))
            throw new FileNotFoundException("The file does not exist.", path);

        using var stream = new FileStream(sanitized, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        using var sha1 = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        var totalBytes = stream.Length;
        var buffer = new byte[81920];
        long bytesProcessed = 0;

        while (true)
        {
            operationContext?.CancellationToken.ThrowIfCancellationRequested();

            var bytesRead = stream.Read(buffer, 0, buffer.Length);
            if (bytesRead <= 0)
                break;

            var span = buffer.AsSpan(0, bytesRead);
            md5.AppendData(span);
            sha1.AppendData(span);
            sha256.AppendData(span);

            bytesProcessed += bytesRead;
            var completedSteps = totalBytes <= 0 ? 1 : (int)Math.Min(1000, (bytesProcessed * 1000) / totalBytes);
            operationContext?.ReportProgress(completedSteps, 1000, Path.GetFileName(sanitized));
        }

        return new FileChecksumSet(
            ConvertToHex(md5.GetHashAndReset()),
            ConvertToHex(sha1.GetHashAndReset()),
            ConvertToHex(sha256.GetHashAndReset()));
    }

    public string? EnsureDirectoryExists(string path)
    {
        var sanitized = SanitizePath(path);
        if (sanitized == null)
            return null;

        Directory.CreateDirectory(sanitized);
        return sanitized;
    }

    public IReadOnlyList<ArchiveEntryInfo> GetArchiveEntries(string archivePath, int maxEntries = 100)
    {
        var sanitized = SanitizePath(archivePath);
        if (sanitized == null || !File.Exists(sanitized))
            return [];

        using var stream = new FileStream(sanitized, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);

        return archive.Entries
            .Take(Math.Max(1, maxEntries))
            .Select(static entry => new ArchiveEntryInfo(
                entry.FullName,
                entry.Length,
                entry.FullName.EndsWith("/", StringComparison.Ordinal) || string.IsNullOrEmpty(entry.Name)))
            .ToList();
    }

    public void ExtractArchive(string archivePath, string destinationDirectory, IFileOperationContext? operationContext = null)
    {
        var sanitizedArchive = SanitizePath(archivePath);
        var sanitizedDestination = SanitizePath(destinationDirectory);
        if (sanitizedArchive == null || sanitizedDestination == null)
            return;
        if (!File.Exists(sanitizedArchive))
            return;

        Directory.CreateDirectory(sanitizedDestination);

        using var stream = new FileStream(sanitizedArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);

        for (var i = 0; i < archive.Entries.Count; i++)
        {
            operationContext?.CancellationToken.ThrowIfCancellationRequested();
            var entry = archive.Entries[i];
            var targetPath = SanitizePath(Path.Combine(sanitizedDestination, entry.FullName));
            if (!IsPathWithinDirectory(targetPath, sanitizedDestination))
                continue;

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(targetPath!);
                continue;
            }

            var targetDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(targetDir))
                Directory.CreateDirectory(targetDir);

            entry.ExtractToFile(targetPath!, overwrite: false);
            operationContext?.ReportProgress(i + 1, archive.Entries.Count, entry.FullName);
        }
    }

    public void ExtractArchiveEntries(
        string archivePath,
        string destinationDirectory,
        IEnumerable<string> entryPaths,
        IFileOperationContext? operationContext = null)
    {
        var sanitizedArchive = SanitizePath(archivePath);
        var sanitizedDestination = SanitizePath(destinationDirectory);
        if (sanitizedArchive == null || sanitizedDestination == null)
            return;
        if (!File.Exists(sanitizedArchive))
            return;

        Directory.CreateDirectory(sanitizedDestination);

        var requestedEntries = entryPaths
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (requestedEntries.Length == 0)
            return;

        using var stream = new FileStream(sanitizedArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);

        var matchingEntries = archive.Entries
            .Where(entry => requestedEntries.Any(requested =>
                string.Equals(entry.FullName, requested, StringComparison.OrdinalIgnoreCase)
                || entry.FullName.StartsWith(requested.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        for (var i = 0; i < matchingEntries.Count; i++)
        {
            operationContext?.CancellationToken.ThrowIfCancellationRequested();
            var entry = matchingEntries[i];
            var targetPath = SanitizePath(Path.Combine(sanitizedDestination, entry.FullName));
            if (!IsPathWithinDirectory(targetPath, sanitizedDestination))
                continue;

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(targetPath!);
                continue;
            }

            var targetDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(targetDir))
                Directory.CreateDirectory(targetDir);

            entry.ExtractToFile(targetPath!, overwrite: false);
            operationContext?.ReportProgress(i + 1, matchingEntries.Count, entry.FullName);
        }
    }

    /// <summary>
    /// Validates and normalizes a file path to prevent path traversal attacks.
    /// Returns null if the path is invalid or suspicious.
    /// </summary>
    private static string? SanitizePath(string path) => PathSecurityHelper.SanitizePath(path);

    private static bool IsPathWithinDirectory(string? candidatePath, string directoryPath)
    {
        if (candidatePath == null)
            return false;

        var normalizedDirectory = directoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedCandidate = candidatePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (string.Equals(normalizedDirectory, normalizedCandidate, StringComparison.OrdinalIgnoreCase))
            return true;

        return normalizedCandidate.StartsWith(
            normalizedDirectory + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
    }

    private static FileSystemItem CreateItem(DirectoryInfo dir) => new()
    {
        Name = dir.Name,
        FullPath = dir.FullName,
        ItemType = FileSystemItemType.Directory,
        DateModified = dir.LastWriteTime,
        DateCreated = dir.CreationTime,
        ShellTypeName = ShellFileInfoHelper.GetListingTypeName(dir.FullName, FileSystemItemType.Directory, dir.Attributes) ?? string.Empty,
        Attributes = dir.Attributes
    };

    private static FileSystemItem CreateItem(FileInfo file) => new()
    {
        Name = file.Name,
        FullPath = file.FullName,
        ItemType = FileSystemItemType.File,
        Size = file.Length,
        Extension = file.Extension,
        DateModified = file.LastWriteTime,
        DateCreated = file.CreationTime,
        ShellTypeName = ShellFileInfoHelper.GetListingTypeName(file.FullName, FileSystemItemType.File, file.Attributes) ?? string.Empty,
        Attributes = file.Attributes
    };

    private static string GetUniquePath(string directory, string fileName, bool isDirectory, string? existingPath = null)
    {
        var nameWithoutExtension = isDirectory ? fileName : Path.GetFileNameWithoutExtension(fileName);
        var extension = isDirectory ? string.Empty : Path.GetExtension(fileName);

        var candidate = Path.Combine(directory, $"{nameWithoutExtension}{extension}");
        var index = 2;

        while (PathExists(candidate, isDirectory)
            && !string.Equals(candidate, existingPath, StringComparison.OrdinalIgnoreCase))
        {
            candidate = Path.Combine(directory, $"{nameWithoutExtension} ({index}){extension}");
            index++;
        }

        return candidate;
    }

    private static bool PathExists(string path, bool isDirectory)
        => isDirectory ? Directory.Exists(path) : File.Exists(path);

    private static string? ResolveKnownFolderAlias(string rawPath)
    {
        var normalized = rawPath
            .Trim()
            .TrimEnd('\\', '/')
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(normalized))
            return null;

        return normalized switch
        {
            "desktop" => GetExistingKnownFolder(Environment.SpecialFolder.Desktop),
            "documents" or "document" or "mydocuments" => GetExistingKnownFolder(Environment.SpecialFolder.MyDocuments),
            "downloads" or "download" => GetExistingPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads")),
            "pictures" or "picture" or "mypictures" => GetExistingKnownFolder(Environment.SpecialFolder.MyPictures),
            "music" or "mymusic" => GetExistingKnownFolder(Environment.SpecialFolder.MyMusic),
            "videos" or "video" or "myvideos" => GetExistingKnownFolder(Environment.SpecialFolder.MyVideos),
            "home" or "profile" or "userprofile" => GetExistingKnownFolder(Environment.SpecialFolder.UserProfile),
            _ => null
        };
    }

    private static string? GetExistingKnownFolder(Environment.SpecialFolder specialFolder)
        => GetExistingPath(Environment.GetFolderPath(specialFolder));

    private static string? GetExistingPath(string? path)
        => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path) ? path : null;

    // Cancel is checked before every file and every folder, so a cancelled copy stops
    // between two files: File.Copy either finishes a file or removes what it wrote.
    private static void CopyDirectoryRecursive(string sourcePath, string destinationPath, TransferProgress? progress = null)
    {
        progress?.ThrowIfCancellationRequested();
        Directory.CreateDirectory(destinationPath);

        foreach (var file in Directory.EnumerateFiles(sourcePath))
        {
            progress?.ThrowIfCancellationRequested();
            var fileName = Path.GetFileName(file);
            var targetFile = Path.Combine(destinationPath, fileName);
            File.Copy(file, targetFile, overwrite: false);
            progress?.FileDone(file);
        }

        foreach (var directory in Directory.EnumerateDirectories(sourcePath))
        {
            var dirName = Path.GetFileName(directory);
            var targetDirectory = Path.Combine(destinationPath, dirName);
            CopyDirectoryRecursive(directory, targetDirectory, progress);
        }
    }

    // The same walk as CopyDirectoryRecursive, listing only. A folder that cannot be read
    // is counted as far as it goes; the copy itself reports the error.
    private static int CountFilesToCopy(IEnumerable<string> sources, TransferProgress progress)
    {
        var count = 0;
        foreach (var source in sources)
        {
            if (File.Exists(source))
                count++;
            else if (Directory.Exists(source))
                count += CountFilesRecursive(source, progress);
        }

        return count;
    }

    private static int CountFilesRecursive(string path, TransferProgress progress)
    {
        progress.ThrowIfCancellationRequested();
        var count = 0;
        try
        {
            count += Directory.EnumerateFiles(path).Count();
            foreach (var directory in Directory.EnumerateDirectories(path))
                count += CountFilesRecursive(directory, progress);
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }

        return count;
    }

    private static void MoveDirectory(string sourcePath, string destinationPath, TransferProgress? progress = null)
    {
        try
        {
            Directory.Move(sourcePath, destinationPath);
        }
        catch (IOException)
        {
            // Cross-volume moves can fail; fallback to copy + delete.
            // The source is deleted only after the whole copy went through, so a
            // cancelled or failed move leaves it complete.
            CopyDirectoryRecursive(sourcePath, destinationPath, progress);
            Directory.Delete(sourcePath, recursive: true);
        }
    }

    /// <summary>
    /// Progress and cancellation of one copy / move. Reports reach the UI through a
    /// blocking dispatcher call, so they are throttled: at most one every 100 ms,
    /// plus the first and the last.
    /// </summary>
    private sealed class TransferProgress
    {
        private const int MinReportIntervalMs = 100;
        private readonly IFileOperationContext? _context;
        private readonly bool _countsFiles;
        private readonly Stopwatch _sinceLastReport = new();
        private string _lastDetail = string.Empty;

        public TransferProgress(IFileOperationContext? context, bool countsFiles)
        {
            _context = context;
            _countsFiles = countsFiles;
        }

        public int Completed { get; set; }
        public int Total { get; set; }

        /// <summary>Files copied so far, whether or not they count as steps.</summary>
        public int FilesCopied { get; private set; }

        public bool IsCancellationRequested => _context?.CancellationToken.IsCancellationRequested == true;

        public void ThrowIfCancellationRequested() => _context?.CancellationToken.ThrowIfCancellationRequested();

        /// <summary>One file was copied (on its own or inside a folder).</summary>
        public void FileDone(string path)
        {
            FilesCopied++;
            if (_countsFiles)
                Completed++;
            ReportThrottled(path);
        }

        /// <summary>One top-level item of a move is finished.</summary>
        public void StepDone(string path)
        {
            Completed++;
            ReportThrottled(path);
        }

        private void ReportThrottled(string path)
        {
            _lastDetail = Path.GetFileName(path.TrimEnd('\\'));
            if (_context == null)
                return;
            if (_sinceLastReport.IsRunning && _sinceLastReport.ElapsedMilliseconds < MinReportIntervalMs)
                return;

            ReportNow();
        }

        public void ReportNow()
        {
            if (_context == null)
                return;

            _sinceLastReport.Restart();
            _context.ReportProgress(Completed, Math.Max(Total, Completed), _lastDetail);
        }
    }

    private FileTransferResult CopyFile(string source, string destinationDirectory, FileTransferCollisionResolution collisionResolution)
    {
        var targetPath = ResolveTargetPath(destinationDirectory, source, isDirectory: false, collisionResolution, out var skipped);
        if (skipped)
            return new FileTransferResult(source, string.Empty, IsDirectory: false, FileTransferStatus.Skipped);

        if (collisionResolution == FileTransferCollisionResolution.Replace && File.Exists(targetPath))
        {
            return PerformStageAndRename(source, targetPath, isDirectory: false, 
                (src, dst) => File.Copy(src, dst, overwrite: false),
                DeleteBackup);
        }

        try
        {
            File.Copy(source, targetPath, overwrite: false);
            return new FileTransferResult(source, targetPath, IsDirectory: false);
        }
        catch (Exception ex)
        {
            return new FileTransferResult(source, targetPath, IsDirectory: false, FileTransferStatus.Failed, ex.Message);
        }
    }

    private const string DestinationInsideSourceMessage = "The destination folder is the source folder or one of its subfolders.";

    private FileTransferResult CopyDirectory(string source, string destinationDirectory, FileTransferCollisionResolution collisionResolution,
        TransferProgress? progress = null)
    {
        // Copying a folder into itself never ends: every pass finds the copy it just made.
        if (IsPathWithinDirectory(destinationDirectory, source))
            return new FileTransferResult(source, string.Empty, IsDirectory: true, FileTransferStatus.Failed, DestinationInsideSourceMessage);

        var targetPath = ResolveTargetPath(destinationDirectory, source, isDirectory: true, collisionResolution, out var skipped);
        if (skipped)
            return new FileTransferResult(source, string.Empty, IsDirectory: true, FileTransferStatus.Skipped);

        if (collisionResolution == FileTransferCollisionResolution.Replace && Directory.Exists(targetPath))
        {
            return PerformStageAndRename(source, targetPath, isDirectory: true,
                (src, dst) => CopyDirectoryRecursive(src, dst, progress),
                DeleteBackup);
        }

        var filesBefore = progress?.FilesCopied ?? 0;
        try
        {
            CopyDirectoryRecursive(source, targetPath, progress);
            return new FileTransferResult(source, targetPath, IsDirectory: true);
        }
        catch (OperationCanceledException)
        {
            // Stopped between two files: what is there is whole, but the folder is not.
            var copied = (progress?.FilesCopied ?? 0) - filesBefore;
            var message = Directory.Exists(targetPath)
                ? $"Canceled after {copied} file(s); the destination folder is incomplete: {targetPath}"
                : "Canceled before anything was copied.";
            return new FileTransferResult(source, targetPath, IsDirectory: true, FileTransferStatus.Canceled, message);
        }
        catch (Exception ex)
        {
            // What was copied before the failure stays behind: say so, the folder looks complete otherwise.
            var message = Directory.Exists(targetPath)
                ? $"Copy stopped part-way, the destination folder is incomplete. {ex.Message}"
                : ex.Message;
            return new FileTransferResult(source, targetPath, IsDirectory: true, FileTransferStatus.Failed, message);
        }
    }

    private FileTransferResult MoveFile(string source, string destinationDirectory, FileTransferCollisionResolution collisionResolution)
    {
        var targetPath = ResolveTargetPath(destinationDirectory, source, isDirectory: false, collisionResolution, out var skipped);
        if (skipped)
            return new FileTransferResult(source, string.Empty, IsDirectory: false, FileTransferStatus.Skipped);

        if (collisionResolution == FileTransferCollisionResolution.Replace && File.Exists(targetPath))
        {
            return PerformStageAndRename(source, targetPath, isDirectory: false,
                (src, dst) => File.Move(src, dst, overwrite: false),
                DeleteBackup);
        }

        try
        {
            File.Move(source, targetPath, overwrite: false);
            return new FileTransferResult(source, targetPath, IsDirectory: false);
        }
        catch (Exception ex)
        {
            return new FileTransferResult(source, targetPath, IsDirectory: false, FileTransferStatus.Failed, ex.Message);
        }
    }

    private FileTransferResult MoveDirectoryEntry(string source, string destinationDirectory, FileTransferCollisionResolution collisionResolution,
        TransferProgress? progress = null)
    {
        // Directory.Move refuses this, and the copy + delete fallback would copy without end.
        if (IsPathWithinDirectory(destinationDirectory, source))
            return new FileTransferResult(source, string.Empty, IsDirectory: true, FileTransferStatus.Failed, DestinationInsideSourceMessage);

        var targetPath = ResolveTargetPath(destinationDirectory, source, isDirectory: true, collisionResolution, out var skipped);
        if (skipped)
            return new FileTransferResult(source, string.Empty, IsDirectory: true, FileTransferStatus.Skipped);

        if (collisionResolution == FileTransferCollisionResolution.Replace && Directory.Exists(targetPath))
        {
            return PerformStageAndRename(source, targetPath, isDirectory: true,
                (src, dst) => MoveDirectory(src, dst, progress),
                DeleteBackup);
        }

        var filesBefore = progress?.FilesCopied ?? 0;
        try
        {
            MoveDirectory(source, targetPath, progress);
            return new FileTransferResult(source, targetPath, IsDirectory: true);
        }
        catch (OperationCanceledException)
        {
            // Only the copy to another volume can be cancelled; the source is still complete.
            var copied = (progress?.FilesCopied ?? 0) - filesBefore;
            var message = Directory.Exists(targetPath)
                ? $"Canceled after {copied} file(s). Nothing was removed from the source; the destination folder is incomplete: {targetPath}"
                : "Canceled before anything was moved.";
            return new FileTransferResult(source, targetPath, IsDirectory: true, FileTransferStatus.Canceled, message);
        }
        catch (Exception ex)
        {
            return new FileTransferResult(source, targetPath, IsDirectory: true, FileTransferStatus.Failed, ex.Message);
        }
    }

    private FileTransferResult PerformStageAndRename(
        string source,
        string targetPath,
        bool isDirectory,
        Action<string, string> transferAction,
        Action<string> cleanupAction)
    {
        var tempPath = targetPath + ".tmp_" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            transferAction(source, tempPath);

            var backupPath = MoveTargetToBackupIfPresent(targetPath, isDirectory);

            try
            {
                if (isDirectory)
                {
                    DeleteDirectoryIfPresent(targetPath);
                    Directory.Move(tempPath, targetPath);
                }
                else
                {
                    DeleteFileIfPresent(targetPath);
                    File.Move(tempPath, targetPath);
                }

                if (!string.IsNullOrWhiteSpace(backupPath))
                    DeleteBackup(backupPath);
                return new FileTransferResult(source, targetPath, isDirectory);
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrWhiteSpace(backupPath))
                    RestoreBackup(backupPath, targetPath);
                cleanupAction(tempPath);
                return new FileTransferResult(source, targetPath, isDirectory, FileTransferStatus.Failed, "Final swap failed: " + ex.Message);
            }
        }
        catch (OperationCanceledException)
        {
            cleanupAction(tempPath);
            return new FileTransferResult(source, targetPath, isDirectory, FileTransferStatus.Canceled,
                "Canceled; the existing item was left as it was.");
        }
        catch (Exception ex)
        {
            cleanupAction(tempPath);
            return new FileTransferResult(source, targetPath, isDirectory, FileTransferStatus.Failed, ex.Message);
        }
    }

    private string ResolveTargetPath(
        string destinationDirectory,
        string sourcePath,
        bool isDirectory,
        FileTransferCollisionResolution collisionResolution,
        out bool skipped)
    {
        skipped = false;
        var entryName = isDirectory
            ? Path.GetFileName(sourcePath.TrimEnd('\\'))
            : Path.GetFileName(sourcePath);
        var preferredPath = Path.Combine(destinationDirectory, entryName);

        if (!PathExists(preferredPath))
            return preferredPath;

        switch (collisionResolution)
        {
            case FileTransferCollisionResolution.Skip:
                skipped = true;
                return preferredPath;
            case FileTransferCollisionResolution.Replace:
                // We return the preferred path but the caller must handle the Replace backup
                return preferredPath;
            default:
                return GetUniquePath(destinationDirectory, entryName, isDirectory);
        }
    }

    private string? MoveTargetToBackupIfPresent(string path, bool isDirectory)
    {
        try
        {
            var backupPath = path + ".bak_" + Guid.NewGuid().ToString("N")[..8];
            if (!isDirectory)
            {
                File.Move(path, backupPath);
                return backupPath;
            }

            try
            {
                Directory.Move(path, backupPath);
                return backupPath;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
        catch { return null; }
    }

    private static void DeleteFileIfPresent(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (FileNotFoundException)
        {
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    private static void DeleteDirectoryIfPresent(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    private void RestoreBackup(string backupPath, string originalPath)
    {
        try
        {
            if (File.Exists(backupPath))
            {
                File.Move(backupPath, originalPath, overwrite: true);
            }
            else if (Directory.Exists(backupPath))
            {
                // For directories, if we had a failure midway, a partial directory 
                // might have been created at originalPath. Directory.Move will fail 
                // if it exists.
                if (Directory.Exists(originalPath))
                {
                    Directory.Delete(originalPath, recursive: true);
                }
                Directory.Move(backupPath, originalPath);
            }
        }
        catch { /* Best effort */ }
    }

    private void DeleteBackup(string backupPath)
    {
        try
        {
            if (File.Exists(backupPath))
                File.Delete(backupPath);
            else if (Directory.Exists(backupPath))
                Directory.Delete(backupPath, recursive: true);
        }
        catch { /* Best effort */ }
    }

    private static bool PathExists(string path) => File.Exists(path) || Directory.Exists(path);

    private static string ConvertToHex(byte[] bytes)
        => Convert.ToHexString(bytes).ToLowerInvariant();

    private static bool IsNumericChunkExtension(string extension)
        => extension.Length > 1 && extension[1..].All(char.IsDigit);

    private static bool TryRevealMultipleInExplorer(IReadOnlyList<string> paths)
    {
        var parentPath = GetCommonExplorerSelectionParent(paths);
        if (string.IsNullOrWhiteSpace(parentPath))
            return false;

        if (SHParseDisplayName(parentPath, IntPtr.Zero, out var parentPidl, 0, out _) != 0 || parentPidl == IntPtr.Zero)
            return false;

        var childPidls = new List<IntPtr>();
        try
        {
            foreach (var path in paths)
            {
                if (SHParseDisplayName(path, IntPtr.Zero, out var itemPidl, 0, out _) != 0 || itemPidl == IntPtr.Zero)
                    return false;

                childPidls.Add(itemPidl);
            }

            var relativePidls = childPidls
                .Select(ILFindLastID)
                .Where(static pidl => pidl != IntPtr.Zero)
                .ToArray();

            if (relativePidls.Length != childPidls.Count)
                return false;

            return SHOpenFolderAndSelectItems(parentPidl, (uint)relativePidls.Length, relativePidls, 0) == 0;
        }
        finally
        {
            foreach (var childPidl in childPidls)
                Marshal.FreeCoTaskMem(childPidl);

            Marshal.FreeCoTaskMem(parentPidl);
        }
    }

    private static string? GetCommonExplorerSelectionParent(IReadOnlyList<string> paths)
    {
        string? parent = null;
        foreach (var path in paths)
        {
            var currentParent = Path.GetDirectoryName(path.TrimEnd('\\'));
            if (string.IsNullOrWhiteSpace(currentParent))
                return null;

            if (parent == null)
            {
                parent = currentParent;
                continue;
            }

            if (!string.Equals(parent.TrimEnd('\\'), currentParent.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                return null;
        }

        return parent;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(
        string name,
        IntPtr bindingContext,
        out IntPtr pidl,
        uint sfgaoIn,
        out uint psfgaoOut);

    [DllImport("shell32.dll")]
    private static extern IntPtr ILFindLastID(IntPtr pidl);

    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(
        IntPtr pidlFolder,
        uint cidl,
        [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl,
        uint dwFlags);

}
