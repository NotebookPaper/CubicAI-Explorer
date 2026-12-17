using CubicAIExplorer.Models;

namespace CubicAIExplorer.Services;

public sealed record ArchiveEntryInfo(string FullName, long Length, bool IsDirectory);

public enum FileTransferCollisionResolution
{
    KeepBoth,
    Replace,
    Skip,
    Rename
}

public enum FileTransferStatus
{
    Success,
    Skipped,
    Failed,

    /// <summary>Cancel was pressed before this item was finished (or started). ErrorMessage says what was left behind.</summary>
    Canceled
}

public sealed record FileTransferResult(
    string SourcePath,
    string DestinationPath,
    bool IsDirectory,
    FileTransferStatus Status = FileTransferStatus.Success,
    string? ErrorMessage = null);

public interface IFileSystemService
{
    IReadOnlyList<FileSystemItem> GetDrives();
    IReadOnlyList<FileSystemItem> GetDirectoryContents(string path, bool showHidden = false);
    IReadOnlyList<FileSystemItem> GetSubDirectories(string path, bool showHidden = false);
    bool HasSubDirectories(string path, bool showHidden = false);
    IReadOnlyList<string> GetFiles(string path, bool showHidden = false);
    string GetDisplayName(string path);
    string? ResolveDirectoryPath(string path);
    bool DirectoryExists(string path);
    bool FileExists(string path);
    string GetParentPath(string path);
    void OpenFile(string path);
    void RevealInExplorer(string path);
    void RevealInExplorer(IEnumerable<string> paths);
    void OpenInDefaultApp(string path);
    void OpenZipInExplorer(string path);
    void LaunchExternalTool(string toolPath, string? arguments, string? workingDirectory = null);
    void ExecuteShellVerb(string path, string verb);
    void EmptyRecycleBin();
    void ShowNativeProperties(string path);
    void ShowNativeProperties(IEnumerable<string> paths);
    IReadOnlyList<FileTransferResult> CopyFiles(
        IEnumerable<string> sourcePaths,
        string destinationDirectory,
        FileTransferCollisionResolution collisionResolution = FileTransferCollisionResolution.KeepBoth,
        IFileOperationContext? operationContext = null);
    IReadOnlyList<FileTransferResult> MoveFiles(
        IEnumerable<string> sourcePaths,
        string destinationDirectory,
        FileTransferCollisionResolution collisionResolution = FileTransferCollisionResolution.KeepBoth,
        IFileOperationContext? operationContext = null);
    void DeleteFiles(IEnumerable<string> paths, bool permanentDelete = false, IFileOperationContext? operationContext = null);
    string RenameFile(string path, string newName);
    string CreateFolder(string parentPath, string folderName);
    string CreateFile(string parentPath, string fileName);
    string CreateFileFromTemplate(string parentPath, string templatePath, string? fileName = null);
    void CreateSymbolicLink(string linkPath, string targetPath);
    IReadOnlyList<string> SplitFile(string sourcePath, long chunkSizeBytes, string? outputDirectory = null, IFileOperationContext? operationContext = null);
    string JoinFile(string firstChunkPath, string outputPath, IFileOperationContext? operationContext = null);
    FileChecksumSet ComputeChecksums(string path, IFileOperationContext? operationContext = null);
    string? EnsureDirectoryExists(string path);
    IReadOnlyList<ArchiveEntryInfo> GetArchiveEntries(string archivePath, int maxEntries = 100);
    void ExtractArchive(string archivePath, string destinationDirectory, IFileOperationContext? operationContext = null);
    void ExtractArchiveEntries(
        string archivePath,
        string destinationDirectory,
        IEnumerable<string> entryPaths,
        IFileOperationContext? operationContext = null);
}
