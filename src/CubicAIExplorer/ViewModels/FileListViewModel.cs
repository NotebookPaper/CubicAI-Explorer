using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CubicAIExplorer.Models;
using CubicAIExplorer.Services;
using CubicAIExplorer.Views;

namespace CubicAIExplorer.ViewModels;

public partial class FileListViewModel : ObservableObject, IDisposable
{
    private const long MaxContentSearchFileSizeBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> SearchableTextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".bat", ".cmd", ".config", ".cs", ".css", ".csv", ".json", ".log", ".md", ".ps1", ".py",
        ".txt", ".xml", ".xaml", ".yml", ".yaml"
    };

    private readonly BatchRenameService _batchRenameService = new();
    private readonly IFileSystemService _fileSystemService;
    private readonly IClipboardService _clipboardService;
    private readonly IFileOperationQueueService _fileOperationQueueService;
    private readonly IDialogService _dialogService;
    private readonly PropertyChangedEventHandler _fileOperationQueuePropertyChangedHandler;
    private readonly Stack<HistoryOperation> _undoStack = [];
    private readonly Stack<HistoryOperation> _redoStack = [];
    private bool _isApplyingHistory;
    private int _historyVersion;
    private readonly string _undoStagingPath;
    private CancellationTokenSource? _loadDirectoryCts;
    private int _loadDirectoryVersion;
    private Task _currentLoadTask = Task.CompletedTask;

    [ObservableProperty]
    private string _currentPath = string.Empty;

    [ObservableProperty]
    private bool _showHiddenFiles;

    [ObservableProperty]
    private FileSystemItem? _selectedItem;

    [ObservableProperty]
    private string _statusText = "Ready";

    [ObservableProperty]
    private string _transferSummary = string.Empty;

    /// <summary>Why the folder shown could not be read (completely); empty when the list is a full listing.</summary>
    [ObservableProperty]
    private string _listingError = string.Empty;

    public const string FolderGoneMessage = "The folder does not exist or cannot be reached. The list shows what was read before.";

    [ObservableProperty]
    private int _itemCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    private bool _canUndo;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RedoCommand))]
    private bool _canRedo;

    [ObservableProperty]
    private string _undoDescription = "Undo";

    [ObservableProperty]
    private string _redoDescription = "Redo";

    [ObservableProperty]
    private string _viewMode = "Details";

    [ObservableProperty]
    private FileListSortMode _sortMode = FileListSortMode.Name;

    [ObservableProperty]
    private bool _isSortDescending;

    [ObservableProperty]
    private FileListGroupMode _groupByMode;

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private NameMatchMode _filterMatchMode = NameMatchMode.Contains;

    [ObservableProperty]
    private bool _clearFilterOnFolderChange;

    [ObservableProperty]
    private bool _isSearchVisible;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private NameMatchMode _searchMatchMode = NameMatchMode.Contains;

    [ObservableProperty]
    private bool _includeContentSearch;

    [ObservableProperty]
    private string _contentSearchText = string.Empty;

    [ObservableProperty]
    private bool _isShowingSearchResults;

    [ObservableProperty]
    private string _searchResultsText = string.Empty;

    [ObservableProperty]
    private bool _isSearching;

    [ObservableProperty]
    private bool _isAdvancedSearchVisible;

    [ObservableProperty]
    private bool _searchIncludeHidden;

    [ObservableProperty]
    private bool _searchIncludeSystem;

    [ObservableProperty]
    private bool _searchReadOnlyOnly;

    [ObservableProperty]
    private bool _searchArchiveOnly;

    [ObservableProperty]
    private string _searchMinSizeText = string.Empty;

    [ObservableProperty]
    private string _searchMaxSizeText = string.Empty;

    [ObservableProperty]
    private DateTime? _searchMinDate;

    [ObservableProperty]
    private DateTime? _searchMaxDate;

    public bool IsFileOperationQueueBusy => _fileOperationQueueService.IsBusy;
    public string FileOperationQueueStatus => _fileOperationQueueService.StatusText;
    public RangeObservableCollection<FileSystemItem> Items { get; } = [];
    public ObservableCollection<FileSystemItem> SelectedItems { get; } = [];
    public ObservableCollection<string> FilterHistory { get; } = [];
    public IReadOnlyList<NameMatchMode> AvailableMatchModes { get; } = Enum.GetValues<NameMatchMode>();
    public IReadOnlyList<FileListGroupMode> AvailableGroupModes { get; } = Enum.GetValues<FileListGroupMode>();
    public Func<IReadOnlyList<FileSystemItem>, IReadOnlyList<string>, IReadOnlyList<BatchRenamePreviewItem>?>? BatchRenameDialogFactory { get; set; }
    public Func<string, IReadOnlyList<string>>? LoadManualSortOrder { get; set; }
    public Action<string, IReadOnlyList<string>>? SaveManualSortOrder { get; set; }
    public Task CurrentLoadTask => _currentLoadTask;

    public event EventHandler<string>? NavigateRequested;
    public event EventHandler? SelectAllRequested;
    public event EventHandler? InvertSelectionRequested;
    public event EventHandler<FileSystemItem>? InlineRenameRequested;
    public event EventHandler<FileSystemItem>? RevealItemRequested;
    public event EventHandler<string>? ViewModeChanged;
    public event EventHandler<FileSystemItem>? PropertiesRequested;
    public event EventHandler? SearchPanelOpened;
    public event EventHandler<ArchiveBrowseRequest>? ArchiveBrowseRequested;
    public event EventHandler<string>? FilterHistoryEntryAdded;

    /// <summary>The folder was just read from disk; carries its sub-folders (for the folder tree).</summary>
    public event EventHandler<DirectoryListedEventArgs>? DirectoryListed;

    /// <summary>A file operation changed folders other than the one shown here.</summary>
    public event EventHandler<IReadOnlyList<string>>? OtherFoldersChanged;

    /// <summary>
    /// A file operation of this list changed these folders - the one shown here included.
    /// For the window: other tabs and the other pane showing one of them have to re-list.
    /// </summary>
    public event EventHandler<IReadOnlyList<string>>? FoldersChanged;

    public FileListViewModel(
        IFileSystemService fileSystemService,
        IClipboardService clipboardService,
        IFileOperationQueueService? fileOperationQueueService = null,
        IDialogService? dialogService = null)
    {
        _fileSystemService = fileSystemService;
        _clipboardService = clipboardService;
        _fileOperationQueueService = fileOperationQueueService ?? new FileOperationQueueService();
        _dialogService = dialogService ?? HeadlessDialogService.Instance;
        _undoStagingPath = Path.Combine(
            Path.GetTempPath(),
            "CubicAIExplorer",
            "UndoStaging",
            Environment.ProcessId.ToString());
        Directory.CreateDirectory(_undoStagingPath);
        _fileOperationQueuePropertyChangedHandler = (_, e) =>
        {
            if (e.PropertyName == nameof(IFileOperationQueueService.IsBusy))
                OnPropertyChanged(nameof(IsFileOperationQueueBusy));
            if (e.PropertyName == nameof(IFileOperationQueueService.StatusText)
                || e.PropertyName == nameof(IFileOperationQueueService.IsBusy)
                || e.PropertyName == nameof(IFileOperationQueueService.PendingCount)
                || e.PropertyName == nameof(IFileOperationQueueService.CurrentOperationText))
                OnPropertyChanged(nameof(FileOperationQueueStatus));
        };
        _fileOperationQueueService.PropertyChanged += _fileOperationQueuePropertyChangedHandler;
    }

    [RelayCommand]
    private void ToggleAdvancedSearch()
    {
        IsAdvancedSearchVisible = !IsAdvancedSearchVisible;
    }

    [RelayCommand]
    private void InvertSelection()
    {
        InvertSelectionRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void AddCurrentFilterToHistory()
    {
        AddFilterHistoryEntry(FilterText);
    }

    [RelayCommand]
    private async Task Duplicate()
    {
        var paths = GetSelectedPaths();
        if (paths.Count == 0) return;

        var transferResults = await TransferFilesAsync(
            paths,
            CurrentPath,
            moveFiles: false,
            "Duplicate Error",
            FileTransferCollisionResolution.Rename);

        if (transferResults.Any())
        {
            var successfulTransfers = GetSuccessfulTransfers(transferResults);
            RegisterCopyUndo(successfulTransfers);
        }
    }

    [RelayCommand]
    private void CopyPath()
    {
        var item = GetSingleSelectedItem();
        if (item == null) return;
        Clipboard.SetText(item.FullPath);
    }

    [RelayCommand]
    private void CopyName()
    {
        var item = GetSingleSelectedItem();
        if (item == null) return;
        Clipboard.SetText(item.Name);
    }

    public void NewFileWithHistory(string fileName)
    {
        if (string.IsNullOrWhiteSpace(CurrentPath)) return;

        try
        {
            var createdPath = _fileSystemService.CreateFile(CurrentPath, fileName);
            var parentPath = Path.GetDirectoryName(createdPath) ?? CurrentPath;
            var createdFileName = Path.GetFileName(createdPath);
            PushHistory(
                "Undo New File",
                _ => _fileSystemService.DeleteFiles([createdPath], permanentDelete: true),
                "Redo New File",
                _ => _fileSystemService.CreateFile(parentPath, createdFileName));
            RefreshAfterOperation();
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Could not create file: {ex.Message}", "New File Error", System.Windows.MessageBoxImage.Error);
        }
    }

    public void NewFileFromTemplateWithHistory(string templatePath, string defaultFileName)
    {
        if (string.IsNullOrWhiteSpace(CurrentPath)
            || string.IsNullOrWhiteSpace(templatePath)
            || string.IsNullOrWhiteSpace(defaultFileName))
        {
            return;
        }

        try
        {
            var createdPath = _fileSystemService.CreateFileFromTemplate(CurrentPath, templatePath, defaultFileName);
            var parentPath = Path.GetDirectoryName(createdPath) ?? CurrentPath;
            var createdFileName = Path.GetFileName(createdPath);
            PushHistory(
                "Undo New File",
                _ => _fileSystemService.DeleteFiles([createdPath], permanentDelete: true),
                "Redo New File",
                _ => _fileSystemService.CreateFileFromTemplate(parentPath, templatePath, createdFileName));
            RefreshAfterOperation();
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Could not create file from template: {ex.Message}", "New File Template Error", System.Windows.MessageBoxImage.Error);
        }
    }

    public void CreateSymbolicLinkWithHistory(string linkName, string targetPath)
    {
        if (string.IsNullOrWhiteSpace(CurrentPath)) return;

        try
        {
            var linkPath = Path.Combine(CurrentPath, linkName);
            _fileSystemService.CreateSymbolicLink(linkPath, targetPath);
            PushHistory(
                "Undo Create Link",
                _ => _fileSystemService.DeleteFiles([linkPath], permanentDelete: true),
                "Redo Create Link",
                _ => _fileSystemService.CreateSymbolicLink(linkPath, targetPath));
            RefreshAfterOperation();
        }
        catch (Exception ex)
        {
            if (!_dialogService.CanShowDialogs)
            {
                throw;
            }

            _dialogService.ShowMessage($"Could not create symbolic link: {ex.Message}", "Symbolic Link Error", System.Windows.MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void NewFile()
    {
        if (string.IsNullOrWhiteSpace(CurrentPath)) return;

        var dialog = new NewFolderDialog { Title = "New File", Message = "Enter file name:" };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var createdPath = _fileSystemService.CreateFile(CurrentPath, dialog.FolderName);
            var parentPath = Path.GetDirectoryName(createdPath) ?? CurrentPath;
            var fileName = Path.GetFileName(createdPath);
            PushHistory(
                "Undo New File",
                _ => _fileSystemService.DeleteFiles([createdPath], permanentDelete: true),
                "Redo New File",
                _ => _fileSystemService.CreateFile(parentPath, fileName));
            RefreshAfterOperation();
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Create file failed: {ex.Message}", "Error", System.Windows.MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void CreateSymbolicLink()
    {
        var item = GetSingleSelectedItem();
        if (item == null) return;

        var dialog = new NewFolderDialog { Title = "Create Symbolic Link", Message = "Enter link name:", FolderName = item.Name + " - Link" };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var linkPath = Path.Combine(CurrentPath, dialog.FolderName);
            _fileSystemService.CreateSymbolicLink(linkPath, item.FullPath);
            PushHistory(
                "Undo Create Link",
                _ => _fileSystemService.DeleteFiles([linkPath], permanentDelete: true),
                "Redo Create Link",
                _ => _fileSystemService.CreateSymbolicLink(linkPath, item.FullPath));
            RefreshAfterOperation();
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Create link failed: {ex.Message}", "Error", System.Windows.MessageBoxImage.Error);
        }
    }

    public void LoadDirectory(string path)
    {
        _currentLoadTask = Task.CompletedTask;
        LoadDirectoryCore(path);
    }

    public async Task LoadDirectoryAsync(string path)
    {
        var loadTask = LoadDirectoryCoreAsync(path);
        _currentLoadTask = loadTask;
        await loadTask.ConfigureAwait(true);
    }

    private void LoadDirectoryCore(string path)
    {
        if (!PrepareDirectoryLoad(path, out var cancellationToken, out var loadVersion))
            return;

        try
        {
            var listing = _fileSystemService.ListDirectory(path, ShowHiddenFiles);
            if (cancellationToken.IsCancellationRequested || loadVersion != _loadDirectoryVersion)
                return;

            ApplyListing(path, listing);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task LoadDirectoryCoreAsync(string path)
    {
        if (!PrepareDirectoryLoad(path, out var cancellationToken, out var loadVersion))
            return;

        try
        {
            var listing = await Task.Run(() => _fileSystemService.ListDirectory(path, ShowHiddenFiles), cancellationToken);
            if (cancellationToken.IsCancellationRequested || loadVersion != _loadDirectoryVersion)
                return;

            ApplyListing(path, listing);
        }
        catch (OperationCanceledException)
        {
        }
    }

    // A listing that failed (share dropped, access denied) shows what was read plus the
    // error, and is not announced: the folder tree would take "nothing read" for "folder
    // is empty" and drop the node's children.
    private void ApplyListing(string path, DirectoryListing listing)
    {
        _allItems = listing.Items.ToList();
        ListingError = listing.Error ?? string.Empty;
        ApplyFilter();
        SelectFolderJustLeft();
        if (!listing.Failed)
            RaiseDirectoryListed(path);
    }

    private bool PrepareDirectoryLoad(string path, out CancellationToken cancellationToken, out int loadVersion)
    {
        cancellationToken = CancellationToken.None;
        loadVersion = 0;

        var pathChanged = !string.Equals(CurrentPath, path, StringComparison.OrdinalIgnoreCase);
        if (!_fileSystemService.DirectoryExists(path))
        {
            // Re-reading the folder already shown (F5, after an operation) and it is gone:
            // the list stays as it was, but says so instead of looking up to date.
            if (!pathChanged && !string.IsNullOrEmpty(path))
                ListingError = FolderGoneMessage;
            return false;
        }

        if (pathChanged && ClearFilterOnFolderChange && !string.IsNullOrWhiteSpace(FilterText))
            FilterText = string.Empty;

        // Extension checks only make sense for the folder they were made in.
        if (pathChanged)
            ResetPanelFilters();

        loadVersion = Interlocked.Increment(ref _loadDirectoryVersion);
        var oldCts = _loadDirectoryCts;
        oldCts?.Cancel();
        _loadDirectoryCts = new CancellationTokenSource();
        oldCts?.Dispose();
        cancellationToken = _loadDirectoryCts.Token;

        _folderJustLeft = pathChanged ? CurrentPath : null;
        CurrentPath = path;
        ListingError = string.Empty;
        Items.Clear();
        ItemCount = 0;
        UpdateSelectionStatus();
        return true;
    }

    private void RaiseDirectoryListed(string path)
    {
        DirectoryListed?.Invoke(this, new DirectoryListedEventArgs(
            path,
            _allItems.Where(static item => item.ItemType == FileSystemItemType.Directory).ToArray()));
    }

    // The folder shown here is left out: every operation re-lists it, which raises DirectoryListed.
    private void RaiseOtherFoldersChanged(IEnumerable<string?> folders)
    {
        var current = CurrentPath.TrimEnd('\\');
        var others = folders
            .Where(static folder => !string.IsNullOrWhiteSpace(folder))
            .Select(static folder => folder!)
            .Where(folder => !string.Equals(folder.TrimEnd('\\'), current, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (others.Length > 0)
            OtherFoldersChanged?.Invoke(this, others);
    }

    // The end of every file operation of this list: re-list the folder shown here, let the
    // folder tree refresh the other folders touched, and tell the window about all of them.
    private void RefreshAfterOperation(IEnumerable<string?>? otherFolders = null)
    {
        var others = otherFolders?.ToArray() ?? [];
        Refresh();
        RaiseOtherFoldersChanged(others);

        var changed = others
            .Append(CurrentPath)
            .Where(static folder => !string.IsNullOrWhiteSpace(folder))
            .Select(static folder => folder!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (changed.Length > 0)
            FoldersChanged?.Invoke(this, changed);
    }

    private string? _folderJustLeft;

    // The original's SelectPreviousFolder default: after Folder Up / Back, the folder
    // that was just left is the selected item in the new listing.
    private void SelectFolderJustLeft()
    {
        var previous = _folderJustLeft?.TrimEnd('\\');
        _folderJustLeft = null;
        if (string.IsNullOrEmpty(previous))
            return;

        var item = Items.FirstOrDefault(i => i.ItemType == FileSystemItemType.Directory
            && string.Equals(i.FullPath.TrimEnd('\\'), previous, StringComparison.OrdinalIgnoreCase));
        if (item == null)
            return;

        SelectedItem = item;
        RevealItemRequested?.Invoke(this, item);
    }

    private void CancelPendingDirectoryLoad()
    {
        Interlocked.Increment(ref _loadDirectoryVersion);
        var oldCts = _loadDirectoryCts;
        oldCts?.Cancel();
        oldCts?.Dispose();
        _loadDirectoryCts = null;
        _currentLoadTask = Task.CompletedTask;
    }

    [RelayCommand]
    private void OpenItem(FileSystemItem? item)
    {
        if (item == null) return;

        switch (item.ItemType)
        {
            case FileSystemItemType.Directory:
            case FileSystemItemType.Drive:
                NavigateRequested?.Invoke(this, item.FullPath);
                break;
            case FileSystemItemType.File:
                if (IsZipItem(item))
                {
                    _fileSystemService.OpenZipInExplorer(item.FullPath);
                }
                else if (IsArchiveItem(item))
                {
                    BrowseArchive(item);
                }
                else
                {
                    _fileSystemService.OpenFile(item.FullPath);
                }
                break;
        }
    }

    [RelayCommand]
    private void NavigateUp()
    {
        var parent = _fileSystemService.GetParentPath(CurrentPath);
        if (parent != CurrentPath)
        {
            NavigateRequested?.Invoke(this, parent);
        }
    }

    [RelayCommand]
    private void Copy()
    {
        var paths = GetSelectedPaths();
        if (paths.Count == 0) return;

        _clipboardService.SetFiles(paths, isCut: false);
    }

    [RelayCommand]
    private void Cut()
    {
        var paths = GetSelectedPaths();
        if (paths.Count == 0) return;

        _clipboardService.SetFiles(paths, isCut: true);
    }

    [RelayCommand]
    private async Task Paste()
    {
        if (string.IsNullOrWhiteSpace(CurrentPath) || !_fileSystemService.DirectoryExists(CurrentPath))
            return;

        var (paths, isCut) = _clipboardService.GetFiles();
        if (paths.Count == 0) return;

        var collisionResolution = ResolvePasteCollisionResolution(paths, CurrentPath);
        if (collisionResolution == null)
            return;

        var transferResults = await TransferFilesAsync(
                paths,
                CurrentPath,
                moveFiles: isCut,
                "Paste Error",
                collisionResolution.Value);
        if (transferResults.Count > 0)
        {
            var successfulTransfers = GetSuccessfulTransfers(transferResults);

            if (isCut)
            {
                RegisterMoveUndo(successfulTransfers);
                if (transferResults.All(static result => result.Status == FileTransferStatus.Success))
                    _clipboardService.Clear();
            }
            else
            {
                RegisterCopyUndo(successfulTransfers);
            }
        }
    }

    [RelayCommand]
    private Task Delete()
    {
        return DeleteSelectedAsync(permanentDelete: false);
    }

    [RelayCommand]
    private Task PermanentDelete()
    {
        return DeleteSelectedAsync(permanentDelete: true);
    }

    [RelayCommand]
    private void Rename()
    {
        if (SelectedItems.Count > 1)
        {
            BatchRenameSelectedItems();
            return;
        }

        var item = GetSingleSelectedItem();
        if (item == null) return;
        InlineRenameRequested?.Invoke(this, item);
    }

    [RelayCommand]
    private void NewFolder()
    {
        if (string.IsNullOrWhiteSpace(CurrentPath)) return;

        var dialog = new NewFolderDialog();
        if (dialog.ShowDialog() != true) return;

        NewFolderWithHistory(dialog.FolderName);
    }

    public void NewFolderWithHistory(string folderNameRequested)
    {
        if (string.IsNullOrWhiteSpace(CurrentPath)) return;

        try
        {
            var createdPath = _fileSystemService.CreateFolder(CurrentPath, folderNameRequested);
            var parentPath = Path.GetDirectoryName(createdPath) ?? CurrentPath;
            var folderName = Path.GetFileName(createdPath);
            PushHistory(
                "Undo New Folder",
                _ => _fileSystemService.DeleteFiles([createdPath], permanentDelete: true),
                "Redo New Folder",
                _ => _fileSystemService.CreateFolder(parentPath, folderName),
                [parentPath]);
            RefreshAfterOperation();
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Create folder failed: {ex.Message}", "Create Folder Error", System.Windows.MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void ShowProperties()
    {
        var item = GetSingleSelectedItem();
        if (item == null) return;
        PropertiesRequested?.Invoke(this, item);
    }

    [RelayCommand]
    private async Task ExtractArchive()
    {
        var item = GetSingleSelectedItem();
        if (!IsArchiveItem(item))
            return;

        var defaultDestination = GetDefaultExtractDestination(item!);
        var dialog = new ExtractArchiveDialog(item!.Name, defaultDestination);
        if (dialog.ShowDialog() != true)
            return;

        await ExtractArchiveToAsync(item, dialog.DestinationPath, dialog.OpenFolderWhenDone);
    }

    [RelayCommand]
    private void BrowseArchive()
    {
        var item = GetSingleSelectedItem();
        if (!IsArchiveItem(item))
            return;

        BrowseArchive(item!);
    }

    private void BrowseArchive(FileSystemItem item)
    {
        try
        {
            var entries = _fileSystemService.GetArchiveEntries(item.FullPath, maxEntries: int.MaxValue);
            ArchiveBrowseRequested?.Invoke(
                this,
                new ArchiveBrowseRequest(
                    item.FullPath,
                    entries,
                    (entryPaths, destinationPath, openFolderWhenDone) =>
                        ExtractArchiveEntriesToAsync(item.FullPath, entryPaths, destinationPath, openFolderWhenDone)));
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Browse archive failed: {ex.Message}", "Archive Error", System.Windows.MessageBoxImage.Error);
        }
    }

    // Zips open in Windows Explorer; the other archive types are browsed in the dialog.
    public static bool IsZipItem(FileSystemItem? item)
    {
        return item is { ItemType: FileSystemItemType.File }
            && string.Equals(item.Extension, ".zip", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsArchiveItem(FileSystemItem? item)
    {
        if (item == null || item.ItemType != FileSystemItemType.File)
            return false;

        var ext = item.Extension?.ToLowerInvariant();
        return ext is ".zip" or ".7z" or ".rar" or ".tar" or ".gz" or ".iso";
    }

    public async Task ExtractArchiveToAsync(FileSystemItem archiveItem, string destinationPath, bool openFolderWhenDone = false)
    {
        if (string.IsNullOrWhiteSpace(destinationPath)) return;

        try
        {
            await _fileOperationQueueService.EnqueueAsync(
                $"Extracting {archiveItem.Name}",
                context =>
                {
                    _fileSystemService.ExtractArchive(archiveItem.FullPath, destinationPath, context);
                    return true;
                });

            SetTransferSummary($"Extracted archive to {destinationPath}");

            if (openFolderWhenDone)
            {
                NavigateRequested?.Invoke(this, destinationPath);
            }
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Extract failed: {ex.Message}", "Extract Error", System.Windows.MessageBoxImage.Error);
        }
    }

    public async Task ExtractArchiveEntriesToAsync(string archivePath, IEnumerable<string> entryPaths, string destinationPath, bool openFolderWhenDone = false)
    {
        if (string.IsNullOrWhiteSpace(destinationPath)) return;

        try
        {
            await _fileOperationQueueService.EnqueueAsync(
                $"Extracting entries from {Path.GetFileName(archivePath)}",
                context =>
                {
                    _fileSystemService.ExtractArchiveEntries(archivePath, destinationPath, entryPaths, context);
                    return true;
                });

            SetTransferSummary($"Extracted items from {Path.GetFileName(archivePath)}");

            if (openFolderWhenDone)
            {
                NavigateRequested?.Invoke(this, destinationPath);
            }
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Extract entries failed: {ex.Message}", "Extract Error", System.Windows.MessageBoxImage.Error);
        }
    }

    public static string GetDefaultExtractDestination(FileSystemItem archiveItem)
    {
        var parent = Path.GetDirectoryName(archiveItem.FullPath) ?? string.Empty;
        var folderName = Path.GetFileNameWithoutExtension(archiveItem.Name);
        return Path.Combine(parent, folderName);
    }

    [RelayCommand]
    private void Refresh()
    {
        if (!string.IsNullOrWhiteSpace(CurrentPath))
            ReloadDirectory(CurrentPath);
    }

    [RelayCommand]
    private void SelectAll()
    {
        SelectAllRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private Task Undo() => ApplyHistoryAsync(undo: true);

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private Task Redo() => ApplyHistoryAsync(undo: false);

    // Undo and redo move, copy and delete files like any other operation, so they go
    // through the operation queue: off the UI thread (a network share can take minutes),
    // with progress and Cancel. Nothing here waits on the UI thread.
    private async Task ApplyHistoryAsync(bool undo)
    {
        var from = undo ? _undoStack : _redoStack;
        if (from.Count == 0 || _isApplyingHistory)
            return;

        var operation = from.Pop();
        var title = undo ? "Undo" : "Redo";
        var description = undo ? operation.UndoDescription : operation.RedoDescription;
        var action = undo ? operation.UndoAction : operation.RedoAction;
        var versionBefore = _historyVersion;
        _isApplyingHistory = true;
        UpdateHistoryState();

        try
        {
            await _fileOperationQueueService.EnqueueAsync(description, context =>
            {
                action(context);
                // The file service returns from a cancelled move instead of throwing.
                context.CancellationToken.ThrowIfCancellationRequested();
                return true;
            });

            (undo ? operation.AfterUndo : operation.AfterRedo)?.Invoke();
            // Something new was done while this ran: that cleared redo, and this entry
            // no longer follows from the state of the disk.
            if (versionBefore == _historyVersion)
                (undo ? _redoStack : _undoStack).Push(operation);
            SetTransferSummary($"{description} done");
        }
        catch (OperationCanceledException)
        {
            // Half undone: it can neither be undone again nor redone as one step.
            SetTransferSummary($"{description} canceled part-way; it was removed from the {title.ToLowerInvariant()} history");
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"{title} failed: {ex.Message}", $"{title} Error", System.Windows.MessageBoxImage.Error);
        }
        finally
        {
            _isApplyingHistory = false;
            UpdateHistoryState();
        }

        RefreshAfterOperation(operation.Folders ?? []);
    }

    [RelayCommand]
    private void ClearHistory()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        UpdateHistoryState();
    }

    [RelayCommand]
    private void SearchInFolder()
    {
        IsSearchVisible = true;
        SearchPanelOpened?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void CloseSearch()
    {
        IsSearchVisible = false;
        IsAdvancedSearchVisible = false;
        SearchText = string.Empty;
        ContentSearchText = string.Empty;
        IncludeContentSearch = false;

        SearchIncludeHidden = false;
        SearchIncludeSystem = false;
        SearchReadOnlyOnly = false;
        SearchArchiveOnly = false;
        SearchMinSizeText = string.Empty;
        SearchMaxSizeText = string.Empty;
        SearchMinDate = null;
        SearchMaxDate = null;

        if (IsShowingSearchResults)
            ClearSearchResults();
    }

    public static long? ParseSize(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var trimmed = text.Trim().ToUpper();
        var multiplier = 1L;

        if (trimmed.EndsWith("KB"))
        {
            multiplier = 1024L;
            trimmed = trimmed[..^2].Trim();
        }
        else if (trimmed.EndsWith("MB"))
        {
            multiplier = 1024L * 1024;
            trimmed = trimmed[..^2].Trim();
        }
        else if (trimmed.EndsWith("GB"))
        {
            multiplier = 1024L * 1024 * 1024;
            trimmed = trimmed[..^2].Trim();
        }
        else if (trimmed.EndsWith("B"))
        {
            trimmed = trimmed[..^1].Trim();
        }

        if (double.TryParse(trimmed, out var val))
            return (long)(val * multiplier);

        return null;
    }

    [RelayCommand]
    private async Task ExecuteSearch()
    {
        if (!TryBuildSearchCriteria(out var criteria, out var errorMessage))
        {
            ShowSearchCriteriaError(errorMessage);
            return;
        }

        if (IsCriteriaEmpty(criteria) || string.IsNullOrWhiteSpace(CurrentPath))
            return;

        CancelPendingDirectoryLoad();
        IsSearching = true;
        var searchPath = CurrentPath;

        try
        {
            var results = await Task.Run(() => SearchFilesRecursive(searchPath, criteria));

            ApplySearchResults(results, criteria);
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Search failed: {ex.Message}", "Search Error", System.Windows.MessageBoxImage.Error);
        }
        finally
        {
            IsSearching = false;
        }
    }

    public void ExecuteSearchSync()
    {
        if (!TryBuildSearchCriteria(out var criteria, out _))
            return;

        if (IsCriteriaEmpty(criteria) || string.IsNullOrWhiteSpace(CurrentPath))
            return;

        CancelPendingDirectoryLoad();
        var results = SearchFilesRecursive(CurrentPath, criteria);
        ApplySearchResults(results, criteria);
    }

    private bool TryBuildSearchCriteria(out SearchCriteria criteria, out string errorMessage)
    {
        criteria = null!;
        errorMessage = string.Empty;

        if (!TryParseSizeRange(SearchMinSizeText, SearchMaxSizeText, out var minSize, out var maxSize, out errorMessage))
            return false;

        if (!TryNormalizeDateRange(SearchMinDate, SearchMaxDate, out var minDate, out var maxDate, out errorMessage))
            return false;

        criteria = new SearchCriteria(
            SearchText.Trim(),
            SearchMatchMode,
            IncludeContentSearch && !string.IsNullOrWhiteSpace(ContentSearchText),
            ContentSearchText.Trim(),
            SearchIncludeHidden,
            SearchIncludeSystem,
            SearchReadOnlyOnly,
            SearchArchiveOnly,
            minSize,
            maxSize,
            minDate,
            maxDate,
            ShowHiddenFiles);
        return true;
    }

    private static bool IsCriteriaEmpty(SearchCriteria criteria)
    {
        return string.IsNullOrWhiteSpace(criteria.SearchTerm)
               && (!criteria.IncludeContent || string.IsNullOrWhiteSpace(criteria.ContentSearchTerm))
               && !criteria.SearchIncludeHidden
               && !criteria.SearchIncludeSystem
               && !criteria.ReadOnlyOnly
               && !criteria.ArchiveOnly
               && !criteria.MinSize.HasValue
               && !criteria.MaxSize.HasValue
               && !criteria.MinDate.HasValue
               && !criteria.MaxDate.HasValue;
    }

    public void ApplySavedSearch(
        string searchPath,
        string searchTerm,
        NameMatchMode matchMode = NameMatchMode.Contains,
        bool includeContent = false,
        string contentSearchTerm = "",
        bool includeHidden = false,
        bool includeSystem = false,
        bool readOnlyOnly = false,
        bool archiveOnly = false,
        long? minSize = null,
        long? maxSize = null,
        DateTime? minDate = null,
        DateTime? maxDate = null)
    {
        if (string.IsNullOrWhiteSpace(searchPath))
            return;

        var trimmedSearchTerm = searchTerm.Trim();
        var trimmedContentSearchTerm = contentSearchTerm.Trim();
        if (string.IsNullOrWhiteSpace(trimmedSearchTerm)
            && (!includeContent || string.IsNullOrWhiteSpace(trimmedContentSearchTerm))
            && !includeHidden
            && !includeSystem
            && !readOnlyOnly
            && !archiveOnly
            && !minSize.HasValue
            && !maxSize.HasValue
            && !minDate.HasValue
            && !maxDate.HasValue)
        {
            return;
        }

        if (!string.Equals(CurrentPath, searchPath, StringComparison.OrdinalIgnoreCase))
            ReloadDirectory(searchPath);

        SearchMatchMode = matchMode;
        SearchText = trimmedSearchTerm;
        IncludeContentSearch = includeContent && !string.IsNullOrWhiteSpace(trimmedContentSearchTerm);
        ContentSearchText = trimmedContentSearchTerm;
        SearchIncludeHidden = includeHidden;
        SearchIncludeSystem = includeSystem;
        SearchReadOnlyOnly = readOnlyOnly;
        SearchArchiveOnly = archiveOnly;
        SearchMinSizeText = minSize.HasValue ? minSize.Value.ToString() : string.Empty;
        SearchMaxSizeText = maxSize.HasValue ? maxSize.Value.ToString() : string.Empty;
        SearchMinDate = minDate;
        SearchMaxDate = maxDate;

        IsSearchVisible = true;
        IsAdvancedSearchVisible = includeHidden
            || includeSystem
            || readOnlyOnly
            || archiveOnly
            || minSize.HasValue
            || maxSize.HasValue
            || minDate.HasValue
            || maxDate.HasValue;
        ExecuteSearchSync();
    }

    private void ApplySearchResults(List<FileSystemItem> results, SearchCriteria criteria)
    {
        _allItems = results;
        Items.ReplaceAll(results);

        ItemCount = Items.Count;
        IsShowingSearchResults = true;
        SearchResultsText = BuildSearchResultsText(criteria, results.Count);
        UpdateSelectionStatus();
    }

    [RelayCommand]
    private void ClearSearchResults()
    {
        IsShowingSearchResults = false;
        SearchResultsText = string.Empty;
        ReloadDirectory(CurrentPath);
    }

    private List<FileSystemItem> SearchFilesRecursive(string rootPath, SearchCriteria criteria)
    {
        var results = new List<FileSystemItem>();
        var stack = new Stack<string>();
        stack.Push(rootPath);

        var effectiveIncludeHidden = criteria.SearchIncludeHidden || criteria.GlobalShowHidden;

        while (stack.Count > 0)
        {
            var currentDir = stack.Pop();
            try
            {
                var dirInfo = new DirectoryInfo(currentDir);
                if (!dirInfo.Exists) continue;

                foreach (var file in dirInfo.EnumerateFiles())
                {
                    if (!effectiveIncludeHidden && file.Attributes.HasFlag(FileAttributes.Hidden)) continue;
                    if (!criteria.SearchIncludeSystem && file.Attributes.HasFlag(FileAttributes.System)) continue;
                    if (criteria.ReadOnlyOnly && !file.Attributes.HasFlag(FileAttributes.ReadOnly)) continue;
                    if (criteria.ArchiveOnly && !file.Attributes.HasFlag(FileAttributes.Archive)) continue;

                    if (criteria.MinSize.HasValue && file.Length < criteria.MinSize.Value) continue;
                    if (criteria.MaxSize.HasValue && file.Length > criteria.MaxSize.Value) continue;

                    if (criteria.MinDate.HasValue && file.LastWriteTime < criteria.MinDate.Value) continue;
                    if (criteria.MaxDate.HasValue && file.LastWriteTime > criteria.MaxDate.Value) continue;

                    if (IsNameMatch(file.Name, criteria.SearchTerm, criteria.MatchMode)
                        && (!criteria.IncludeContent || FileContainsSearchText(file, criteria.ContentSearchTerm)))
                    {
                        results.Add(new FileSystemItem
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
                        });
                    }
                }

                foreach (var dir in dirInfo.EnumerateDirectories())
                {
                    if (!effectiveIncludeHidden && dir.Attributes.HasFlag(FileAttributes.Hidden)) continue;
                    if (!criteria.SearchIncludeSystem && dir.Attributes.HasFlag(FileAttributes.System)) continue;
                    if (criteria.ReadOnlyOnly && !dir.Attributes.HasFlag(FileAttributes.ReadOnly)) continue;
                    if (criteria.ArchiveOnly && !dir.Attributes.HasFlag(FileAttributes.Archive)) continue;

                    if (criteria.MinDate.HasValue && dir.LastWriteTime < criteria.MinDate.Value) continue;
                    if (criteria.MaxDate.HasValue && dir.LastWriteTime > criteria.MaxDate.Value) continue;

                    if (!criteria.IncludeContent && IsNameMatch(dir.Name, criteria.SearchTerm, criteria.MatchMode))
                    {
                        results.Add(new FileSystemItem
                        {
                            Name = dir.Name,
                            FullPath = dir.FullName,
                            ItemType = FileSystemItemType.Directory,
                            DateModified = dir.LastWriteTime,
                            DateCreated = dir.CreationTime,
                            ShellTypeName = ShellFileInfoHelper.GetListingTypeName(dir.FullName, FileSystemItemType.Directory, dir.Attributes) ?? string.Empty,
                            Attributes = dir.Attributes
                        });
                    }

                    stack.Push(dir.FullName);
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        return results
            .OrderByDescending(i => i.ItemType == FileSystemItemType.Directory)
            .ThenBy(i => i.Name)
            .ToList();
    }

    partial void OnShowHiddenFilesChanged(bool value)
    {
        if (!string.IsNullOrEmpty(CurrentPath))
            ReloadDirectory(CurrentPath);
    }

    private void ReloadDirectory(string path)
    {
        if (Application.Current == null)
        {
            LoadDirectory(path);
            return;
        }

        _ = LoadDirectoryAsync(path);
    }

    partial void OnViewModeChanged(string value)
    {
        ViewModeChanged?.Invoke(this, value);
    }

    partial void OnSortModeChanged(FileListSortMode value)
    {
        if (value != FileListSortMode.Manual)
            PersistManualSortOrder();

        ApplyFilter();
    }

    partial void OnIsSortDescendingChanged(bool value)
    {
        if (SortMode != FileListSortMode.Manual)
            ApplyFilter();
    }

    partial void OnGroupByModeChanged(FileListGroupMode value)
    {
        if (SortMode == FileListSortMode.Manual && value != FileListGroupMode.None)
            SortMode = FileListSortMode.Name;

        ApplyFilter();
    }

    partial void OnFilterTextChanged(string value)
    {
        ApplyFilter();
    }

    private List<FileSystemItem> _allItems = [];

    // --- Filters panel (extension list), modelled on the original Filters panel ---

    /// <summary>Extensions present in the current folder, with counts and check state.</summary>
    public ObservableCollection<ExtensionFilterItem> ExtensionFilters { get; } = [];

    /// <summary>"Show Folders": when off, folders are hidden from the list.</summary>
    [ObservableProperty]
    private bool _showFoldersFilter = true;

    partial void OnShowFoldersFilterChanged(bool value) => ApplyFilter();

    /// <summary>
    /// "Show All Files": on while no extension is checked. Turning it on clears the
    /// checked extensions; it cannot be turned off directly.
    /// </summary>
    public bool ShowAllFilesFilter
    {
        get => !ExtensionFilters.Any(static f => f.IsChecked);
        set
        {
            if (value)
                ClearExtensionFilters();
            else
                OnPropertyChanged();
        }
    }

    public string ShowFoldersFilterText => $"Show Folders ({_allItems.Count(static i => i.ItemType != FileSystemItemType.File)})";

    public string ShowAllFilesFilterText => $"Show All Files ({_allItems.Count(static i => i.ItemType == FileSystemItemType.File)})";

    /// <summary>True when the Filters panel (text or extensions) is narrowing the list.</summary>
    public bool HasActiveFilter
        => !string.IsNullOrWhiteSpace(FilterText) || !ShowFoldersFilter || !ShowAllFilesFilter;

    [RelayCommand]
    private void ClearAllFilters()
    {
        FilterText = string.Empty;
        ResetPanelFilters();
    }

    private void ClearExtensionFilters()
    {
        if (ShowAllFilesFilter)
            return;

        _suppressExtensionFilterChange = true;
        try
        {
            foreach (var filter in ExtensionFilters)
                filter.IsChecked = false;
        }
        finally
        {
            _suppressExtensionFilterChange = false;
        }

        ApplyFilter();
    }

    private void ResetPanelFilters()
    {
        ClearExtensionFilters();
        ShowFoldersFilter = true;
    }

    private bool _suppressExtensionFilterChange;

    private void OnExtensionFilterPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ExtensionFilterItem.IsChecked) && !_suppressExtensionFilterChange)
            ApplyFilter();
    }

    // Rebuilds the extension rows when the folder contents changed, keeping the
    // check state of extensions that are still present. Left alone when nothing
    // changed so ticking a box does not recreate the row under the pointer.
    private void RefreshExtensionFilters()
    {
        var counts = _allItems
            .Where(static i => i.ItemType == FileSystemItemType.File)
            .GroupBy(static i => (i.Extension ?? string.Empty).ToLowerInvariant())
            .OrderBy(static g => g.Key, StringComparer.Ordinal)
            .Select(static g => (Extension: g.Key, Count: g.Count()))
            .ToList();

        var unchanged = counts.Count == ExtensionFilters.Count
            && counts.Zip(ExtensionFilters, static (c, f) => c.Extension == f.Extension && c.Count == f.Count).All(static same => same);
        if (unchanged)
            return;

        var checkedExtensions = ExtensionFilters
            .Where(static f => f.IsChecked)
            .Select(static f => f.Extension)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var old in ExtensionFilters)
            old.PropertyChanged -= OnExtensionFilterPropertyChanged;
        ExtensionFilters.Clear();

        foreach (var (extension, count) in counts)
        {
            var item = new ExtensionFilterItem(extension, count) { IsChecked = checkedExtensions.Contains(extension) };
            item.PropertyChanged += OnExtensionFilterPropertyChanged;
            ExtensionFilters.Add(item);
        }
    }

    private bool PassesPanelFilter(FileSystemItem item, HashSet<string> checkedExtensions)
    {
        if (item.ItemType != FileSystemItemType.File)
            return ShowFoldersFilter;

        return checkedExtensions.Count == 0
            || checkedExtensions.Contains((item.Extension ?? string.Empty).ToLowerInvariant());
    }

    private void ApplyFilter()
    {
        RefreshExtensionFilters();

        var filtered = string.IsNullOrWhiteSpace(FilterText)
            ? _allItems
            : _allItems.Where(i => IsNameMatch(i.Name, FilterText, FilterMatchMode)).ToList();

        var checkedExtensions = ExtensionFilters
            .Where(static f => f.IsChecked)
            .Select(static f => f.Extension)
            .ToHashSet(StringComparer.Ordinal);
        if (checkedExtensions.Count > 0 || !ShowFoldersFilter)
            filtered = filtered.Where(i => PassesPanelFilter(i, checkedExtensions)).ToList();

        OnPropertyChanged(nameof(ShowAllFilesFilter));
        OnPropertyChanged(nameof(ShowFoldersFilterText));
        OnPropertyChanged(nameof(ShowAllFilesFilterText));
        OnPropertyChanged(nameof(HasActiveFilter));

        filtered = GetPresentedItems(filtered);

        // One reset for the whole list instead of one change notification per item.
        Items.ReplaceAll(filtered);

        ItemCount = Items.Count;
        UpdateSelectionStatus();
    }

    public void UpdateSelectionStatus()
    {
        StatusText = BuildSelectionStatusText();
        OnPropertyChanged(nameof(SelectionCountText));
        OnPropertyChanged(nameof(SelectionSizeText));
        OnPropertyChanged(nameof(CurrentItemText));
        OnPropertyChanged(nameof(StatusMessage));
    }

    // Status bar fields laid out like the original: "2/14 Selected",
    // "46 KB / 913 KB" (selected size / folder size) and, on the right, the
    // focused item's type, modified time and size.
    public string SelectionCountText => $"{SelectedItems.Count}/{ItemCount} Selected";

    public string SelectionSizeText
        => $"{FormatStatusSize(SumFileSizes(SelectedItems))} / {FormatStatusSize(SumFileSizes(Items))}";

    public string CurrentItemText
    {
        get
        {
            if (SelectedItems.Count > 1)
                return $"{SelectedItems.Count} Selected | Total Size: {FormatStatusSize(SumFileSizes(Items))}";

            var item = SelectedItems.Count == 1 ? SelectedItems[0] : SelectedItem;
            if (item == null)
                return string.Empty;

            var size = item.ItemType == FileSystemItemType.File ? item.Size : 0;
            return $"{item.TypeDescription} | {item.DateModified:G} | {FormatStatusSize(size)}";
        }
    }

    /// <summary>Transient message (last transfer result) shown beside the selection fields.</summary>
    public string StatusMessage => TransferSummary ?? string.Empty;

    private static long SumFileSizes(IEnumerable<FileSystemItem> items)
    {
        long total = 0;
        foreach (var item in items)
        {
            if (item.ItemType == FileSystemItemType.File)
                total += item.Size;
        }

        return total;
    }

    private static string FormatStatusSize(long bytes) => bytes switch
    {
        >= 1024L * 1024 * 1024 => $"{bytes / (1024.0 * 1024 * 1024):F2} GB",
        >= 1024 * 1024 => $"{bytes / (1024.0 * 1024):F2} MB",
        > 1024 => $"{bytes / 1024.0:F0} KB",
        _ => $"{bytes} Bytes"
    };

    private string BuildSelectionStatusText()
    {
        var selectionCount = SelectedItems.Count;
        string baseStatus;
        if (selectionCount > 0)
        {
            var totalSize = SelectedItems
                .Where(i => i.ItemType == FileSystemItemType.File)
                .Sum(i => i.Size);
            var sizeText = totalSize > 0 ? $" ({FormatSize(totalSize)})" : "";
            baseStatus = $"{ItemCount} items | {selectionCount} selected{sizeText}";
        }
        else
        {
            baseStatus = $"{ItemCount} items";
        }

        return string.IsNullOrWhiteSpace(TransferSummary)
            ? baseStatus
            : $"{TransferSummary} | {baseStatus}";
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
        < 1024L * 1024 * 1024 => $"{bytes / (1024.0 * 1024):F1} MB",
        _ => $"{bytes / (1024.0 * 1024 * 1024):F2} GB"
    };

    public void SetGroupByMode(FileListGroupMode mode)
    {
        GroupByMode = mode;
    }

    public void ToggleManualSort()
    {
        if (SortMode == FileListSortMode.Manual)
        {
            SortMode = FileListSortMode.Name;
            IsSortDescending = false;
            return;
        }

        GroupByMode = FileListGroupMode.None;
        SortMode = FileListSortMode.Manual;
        IsSortDescending = false;
    }

    public void ToggleSort(FileListSortMode mode)
    {
        if (mode == FileListSortMode.Manual)
        {
            ToggleManualSort();
            return;
        }

        if (SortMode == mode)
            IsSortDescending = !IsSortDescending;
        else
        {
            SortMode = mode;
            IsSortDescending = false;
        }
    }

    public bool MoveSelectedItemsTo(string? targetPath, bool insertAfterTarget)
    {
        if (SortMode != FileListSortMode.Manual)
            return false;

        var selectedPaths = GetSelectedPaths();
        if (selectedPaths.Count == 0)
            return false;

        var selectedLookup = new HashSet<string>(selectedPaths, StringComparer.OrdinalIgnoreCase);
        var movingItems = _allItems
            .Where(item => selectedLookup.Contains(item.FullPath))
            .ToList();
        if (movingItems.Count == 0)
            return false;

        if (!string.IsNullOrWhiteSpace(targetPath)
            && selectedLookup.Contains(targetPath))
        {
            return false;
        }

        var remainingItems = _allItems
            .Where(item => !selectedLookup.Contains(item.FullPath))
            .ToList();

        var insertIndex = remainingItems.Count;
        if (!string.IsNullOrWhiteSpace(targetPath))
        {
            var targetIndex = remainingItems.FindIndex(item =>
                string.Equals(item.FullPath, targetPath, StringComparison.OrdinalIgnoreCase));
            if (targetIndex >= 0)
                insertIndex = insertAfterTarget ? targetIndex + 1 : targetIndex;
        }

        remainingItems.InsertRange(insertIndex, movingItems);
        _allItems = remainingItems;
        PersistManualSortOrder();
        ApplyFilter();
        return true;
    }

    private void AddFilterHistoryEntry(string? entry)
    {
        var normalized = entry?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalized))
            return;

        for (var i = FilterHistory.Count - 1; i >= 0; i--)
        {
            if (string.Equals(FilterHistory[i], normalized, StringComparison.OrdinalIgnoreCase))
                FilterHistory.RemoveAt(i);
        }

        FilterHistory.Insert(0, normalized);
        while (FilterHistory.Count > 15)
            FilterHistory.RemoveAt(FilterHistory.Count - 1);

        FilterHistoryEntryAdded?.Invoke(this, normalized);
    }

    public void SetFilterHistory(IEnumerable<string> history)
    {
        FilterHistory.Clear();
        foreach (var entry in history)
            FilterHistory.Add(entry);
    }

    private static bool IsNameMatch(string candidate, string pattern, NameMatchMode mode)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return true;

        return mode switch
        {
            NameMatchMode.Exact => string.Equals(candidate, pattern, StringComparison.OrdinalIgnoreCase),
            NameMatchMode.Wildcard => IsWildcardMatch(candidate, pattern),
            _ => candidate.Contains(pattern, StringComparison.OrdinalIgnoreCase)
        };
    }

    private static bool IsWildcardMatch(string candidate, string pattern)
    {
        var regexPattern = "^" + Regex.Escape(pattern.Trim())
            .Replace("\\*", ".*")
            .Replace("\\?", ".") + "$";
        return Regex.IsMatch(candidate, regexPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string BuildSearchResultsText(SearchCriteria criteria, int resultCount)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(criteria.SearchTerm))
            parts.Add($"name \"{criteria.SearchTerm}\"");
        if (criteria.IncludeContent && !string.IsNullOrWhiteSpace(criteria.ContentSearchTerm))
            parts.Add($"text \"{criteria.ContentSearchTerm}\"");

        if (criteria.SearchIncludeHidden) parts.Add("hidden");
        if (criteria.SearchIncludeSystem) parts.Add("system");
        if (criteria.ReadOnlyOnly) parts.Add("read-only");
        if (criteria.ArchiveOnly) parts.Add("archive");
        if (criteria.MinSize.HasValue) parts.Add($">= {FormatSize(criteria.MinSize.Value)}");
        if (criteria.MaxSize.HasValue) parts.Add($"<= {FormatSize(criteria.MaxSize.Value)}");
        if (criteria.MinDate.HasValue) parts.Add($"modified >= {criteria.MinDate.Value:yyyy-MM-dd}");
        if (criteria.MaxDate.HasValue) parts.Add($"modified <= {criteria.MaxDate.Value:yyyy-MM-dd}");

        var criteriaText = parts.Count == 0 ? "current criteria" : string.Join(" + ", parts);
        return $"Search results for {criteriaText} — {resultCount} item(s) found";
    }

    public static bool TryParseSizeRange(
        string minText,
        string maxText,
        out long? minSize,
        out long? maxSize,
        out string errorMessage)
    {
        minSize = null;
        maxSize = null;
        errorMessage = string.Empty;

        if (!string.IsNullOrWhiteSpace(minText))
        {
            minSize = ParseSize(minText);
            if (!minSize.HasValue)
            {
                errorMessage = $"Minimum size \"{minText}\" is not valid. Use values like 512KB, 10MB, or 1.5GB.";
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(maxText))
        {
            maxSize = ParseSize(maxText);
            if (!maxSize.HasValue)
            {
                errorMessage = $"Maximum size \"{maxText}\" is not valid. Use values like 512KB, 10MB, or 1.5GB.";
                return false;
            }
        }

        if (minSize.HasValue && maxSize.HasValue && minSize.Value > maxSize.Value)
        {
            errorMessage = "Minimum size cannot be greater than maximum size.";
            return false;
        }

        return true;
    }

    public static bool TryNormalizeDateRange(
        DateTime? minDateInput,
        DateTime? maxDateInput,
        out DateTime? minDate,
        out DateTime? maxDate,
        out string errorMessage)
    {
        minDate = minDateInput?.Date;
        maxDate = maxDateInput?.Date.AddDays(1).AddTicks(-1);
        errorMessage = string.Empty;

        if (minDate.HasValue && maxDate.HasValue && minDate.Value > maxDate.Value)
        {
            errorMessage = "Start date cannot be later than end date.";
            return false;
        }

        return true;
    }

    private void ShowSearchCriteriaError(string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(errorMessage))
            return;

        _dialogService.ShowMessage(errorMessage, "Search Filter Error", System.Windows.MessageBoxImage.Warning);
    }

    private static bool FileContainsSearchText(FileInfo file, string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText)
            || file.Length > MaxContentSearchFileSizeBytes
            || !SearchableTextExtensions.Contains(file.Extension))
        {
            return false;
        }

        try
        {
            using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
            var buffer = new char[4096];
            var overlapLength = Math.Max(searchText.Length - 1, 0);
            var carryOver = string.Empty;

            while (true)
            {
                var read = reader.Read(buffer, 0, buffer.Length);
                if (read <= 0)
                    break;

                var chunk = carryOver + new string(buffer, 0, read);
                if (chunk.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                    return true;

                carryOver = overlapLength <= 0
                    ? string.Empty
                    : chunk.Length <= overlapLength
                        ? chunk
                        : chunk[^overlapLength..];
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
        catch (DecoderFallbackException) { }

        return false;
    }

    private List<string> GetSelectedPaths()
    {
        var selected = SelectedItems.Count > 0
            ? SelectedItems.Select(static item => item.FullPath)
            : SelectedItem != null
                ? [SelectedItem.FullPath]
                : [];

        return selected
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private FileSystemItem? GetSingleSelectedItem()
    {
        if (SelectedItems.Count == 1)
            return SelectedItems[0];

        return SelectedItems.Count == 0 ? SelectedItem : null;
    }

    private Task DeleteSelectedAsync(bool permanentDelete)
    {
        return DeletePathsAsync(GetSelectedPaths(), permanentDelete, promptUser: true);
    }

    public void RenameItem(FileSystemItem item, string newName)
    {
        if (item == null || string.IsNullOrWhiteSpace(newName))
            return;

        try
        {
            var previousPath = item.FullPath;
            var previousName = item.Name;
            var renamedPath = _fileSystemService.RenameFile(previousPath, newName);
            var nextName = Path.GetFileName(renamedPath);
            UpdateManualSortName(previousName, nextName);
            PushHistory(
                "Undo Rename",
                _ => _fileSystemService.RenameFile(renamedPath, previousName),
                "Redo Rename",
                _ => _fileSystemService.RenameFile(previousPath, nextName),
                [Path.GetDirectoryName(previousPath)],
                afterUndo: () => UpdateManualSortName(nextName, previousName),
                afterRedo: () => UpdateManualSortName(previousName, nextName));
            RefreshAfterOperation([Path.GetDirectoryName(previousPath)]);
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Rename failed: {ex.Message}", "Rename Error", System.Windows.MessageBoxImage.Error);
        }
    }

    public IReadOnlyList<BatchRenamePreviewItem> BuildBatchRenamePreview(
        IReadOnlyList<FileSystemItem> items,
        BatchRenameOptions options)
    {
        return _batchRenameService.BuildPreview(items, Items.Select(static item => item.Name).ToArray(), options);
    }

    public void ApplyBatchRename(IReadOnlyList<BatchRenamePreviewItem> plan)
    {
        if (plan.Count == 0)
            return;

        try
        {
            _batchRenameService.ApplyRenamePlan(_fileSystemService, plan);

            var undoPlan = plan
                .Select(item => new BatchRenamePreviewItem(
                    Path.Combine(Path.GetDirectoryName(item.OriginalPath) ?? CurrentPath, item.NewName),
                    item.NewName,
                    item.OriginalName))
                .ToArray();

            PushHistory(
                "Undo Batch Rename",
                _ => _batchRenameService.ApplyRenamePlan(_fileSystemService, undoPlan),
                "Redo Batch Rename",
                _ => _batchRenameService.ApplyRenamePlan(_fileSystemService, plan));
            RefreshAfterOperation();
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Batch rename failed: {ex.Message}", "Batch Rename Error", System.Windows.MessageBoxImage.Error);
        }
    }

    public void ImportDroppedFiles(IEnumerable<string> paths, string destinationPath, bool moveFiles)
    {
        ImportDroppedFilesAsync(paths, destinationPath, moveFiles).GetAwaiter().GetResult();
    }

    public async Task ImportDroppedFilesAsync(IEnumerable<string> paths, string destinationPath, bool moveFiles)
    {
        var transferResults = await TransferFilesAsync(
                paths,
                destinationPath,
                moveFiles,
                "Drop Error",
                FileTransferCollisionResolution.KeepBoth);
        if (transferResults.Count == 0)
            return;

        var successfulTransfers = GetSuccessfulTransfers(transferResults);

        if (moveFiles)
        {
            RegisterMoveUndo(successfulTransfers);
        }
        else
        {
            RegisterCopyUndo(successfulTransfers);
        }
    }

    /// <summary>
    /// The second half of a drop of virtual files (zip folder items, attachments): their
    /// content has been written to a temp folder, and from there it is moved to the drop
    /// target like any other dropped files - through the queue, with the same handling of
    /// name conflicts. Undo moves them back to the temp folder, which is therefore kept.
    /// </summary>
    public async Task ImportStagedDropAsync(IReadOnlyList<string> stagedPaths, string destinationPath, IReadOnlyList<string> readErrors)
    {
        if (stagedPaths.Count > 0)
            await ImportDroppedFilesAsync(stagedPaths, destinationPath, moveFiles: true);

        if (readErrors.Count > 0)
        {
            var shown = string.Join("\n", readErrors.Take(5));
            if (readErrors.Count > 5)
                shown += $"\n... and {readErrors.Count - 5} more";
            _dialogService.ShowMessage(
                $"{readErrors.Count} dropped item(s) could not be read from the program they were dragged from.\n\n{shown}",
                "Drop Error",
                System.Windows.MessageBoxImage.Warning);
        }
    }

    public IReadOnlyList<string> GetSelectedPathsForTransfer() => GetSelectedPaths();

    private async Task<IReadOnlyList<FileTransferResult>> TransferFilesAsync(
        IEnumerable<string> sourcePaths,
        string destinationPath,
        bool moveFiles,
        string errorTitle,
        FileTransferCollisionResolution collisionResolution)
    {
        if (string.IsNullOrWhiteSpace(destinationPath) || !_fileSystemService.DirectoryExists(destinationPath))
            return [];

        var distinctPaths = sourcePaths
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (distinctPaths.Length == 0)
            return [];

        try
        {
            var operationText = $"{(moveFiles ? "Moving" : "Copying")} {distinctPaths.Length} item(s)";
            var transferResults = await _fileOperationQueueService.EnqueueAsync(
                operationText,
                context => moveFiles
                    ? _fileSystemService.MoveFiles(distinctPaths, destinationPath, collisionResolution, context)
                    : _fileSystemService.CopyFiles(distinctPaths, destinationPath, collisionResolution, context));

            SetTransferSummary(BuildTransferSummary(moveFiles ? "Moved" : "Copied", transferResults));
            ShowTransferIssues(transferResults, errorTitle);
            RefreshAfterOperation(GetTransferFolders(distinctPaths, destinationPath, moveFiles));
            return transferResults.Any(static result => result.Status == FileTransferStatus.Success)
                ? transferResults
                : [];
        }
        catch (OperationCanceledException)
        {
            SetTransferSummary($"{(moveFiles ? "Move" : "Copy")} canceled");
            RefreshAfterOperation(GetTransferFolders(distinctPaths, destinationPath, moveFiles));
            return [];
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Operation failed: {ex.Message}", errorTitle, System.Windows.MessageBoxImage.Error);
            return [];
        }
    }

    // The destination, and for a move the folders the items came from.
    private static IEnumerable<string?> GetTransferFolders(IEnumerable<string> sourcePaths, string destinationPath, bool moveFiles)
    {
        return moveFiles
            ? sourcePaths.Select(Path.GetDirectoryName).Append(destinationPath)
            : [destinationPath];
    }

    private FileTransferCollisionResolution? ResolvePasteCollisionResolution(IEnumerable<string> sourcePaths, string destinationPath)
    {
        var conflictCount = CountConflictingTargets(sourcePaths, destinationPath);
        if (conflictCount == 0)
            return FileTransferCollisionResolution.KeepBoth;

        return _dialogService.ShowFileConflictDialog(conflictCount);
    }

    private int CountConflictingTargets(IEnumerable<string> sourcePaths, string destinationPath)
    {
        var count = 0;

        foreach (var sourcePath in sourcePaths
                     .Where(static path => !string.IsNullOrWhiteSpace(path))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var entryName = GetTransferEntryName(sourcePath);
            if (string.IsNullOrWhiteSpace(entryName))
                continue;

            var targetPath = Path.Combine(destinationPath, entryName);
            if (_fileSystemService.FileExists(targetPath) || _fileSystemService.DirectoryExists(targetPath))
                count++;
        }

        return count;
    }

    private static string GetTransferEntryName(string sourcePath)
    {
        var normalizedPath = sourcePath.TrimEnd('\\');
        return Path.GetFileName(normalizedPath);
    }

    private void BatchRenameSelectedItems()
    {
        var selection = SelectedItems
            .DistinctBy(static item => item.FullPath, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (selection.Length < 2)
            return;

        var plan = BatchRenameDialogFactory?.Invoke(selection, Items.Select(static item => item.Name).ToArray());
        if (plan == null)
            plan = _dialogService.ShowBatchRenameDialog(selection, Items.Select(static item => item.Name).ToArray(), _batchRenameService);

        if (plan == null)
            return;

        ApplyBatchRename(plan);
    }

    private void SetTransferSummary(string summary)
    {
        TransferSummary = summary;
        UpdateSelectionStatus();
    }

    private static string BuildTransferSummary(string actionVerb, IReadOnlyList<FileTransferResult> transferResults)
    {
        var successCount = transferResults.Count(static result => result.Status == FileTransferStatus.Success);
        var skippedCount = transferResults.Count(static result => result.Status == FileTransferStatus.Skipped);
        var failedCount = transferResults.Count(static result => result.Status == FileTransferStatus.Failed);
        var canceledCount = transferResults.Count(static result => result.Status == FileTransferStatus.Canceled);

        var parts = new List<string>();
        if (successCount > 0)
            parts.Add($"{actionVerb} {successCount} item(s)");
        if (skippedCount > 0)
            parts.Add($"Skipped {skippedCount}");
        if (failedCount > 0)
            parts.Add($"Failed {failedCount}");
        if (canceledCount > 0)
            parts.Add($"Canceled, {canceledCount} item(s) not done");

        return parts.Count == 0 ? string.Empty : string.Join(" | ", parts);
    }

    private void ShowTransferIssues(IReadOnlyList<FileTransferResult> transferResults, string errorTitle)
    {
        var failedItems = transferResults
            .Where(static result => result.Status == FileTransferStatus.Failed)
            .ToArray();

        // A cancelled folder copy leaves part of the folder behind: that must be said.
        var incomplete = transferResults.FirstOrDefault(static result =>
            result.Status == FileTransferStatus.Canceled && !string.IsNullOrWhiteSpace(result.ErrorMessage));
        if (failedItems.Length == 0)
        {
            if (incomplete != null)
            {
                _dialogService.ShowMessage(
                    $"{Path.GetFileName(incomplete.SourcePath.TrimEnd('\\'))}: {incomplete.ErrorMessage}",
                    errorTitle,
                    System.Windows.MessageBoxImage.Warning);
            }

            return;
        }

        var skippedCount = transferResults.Count(static result => result.Status == FileTransferStatus.Skipped);
        var message = $"Completed with {failedItems.Length} failure(s) and {skippedCount} skipped item(s).";

        var firstFailure = failedItems[0];
        var details = string.IsNullOrWhiteSpace(firstFailure.ErrorMessage)
            ? Path.GetFileName(firstFailure.SourcePath)
            : $"{Path.GetFileName(firstFailure.SourcePath)}: {firstFailure.ErrorMessage}";
        message = $"{message}\n\nFirst failure: {details}";
        if (incomplete != null)
            message = $"{message}\n\n{Path.GetFileName(incomplete.SourcePath.TrimEnd('\\'))}: {incomplete.ErrorMessage}";

        _dialogService.ShowMessage(message, errorTitle, System.Windows.MessageBoxImage.Warning);
    }

    private static FileTransferResult[] GetSuccessfulTransfers(IReadOnlyList<FileTransferResult> transferResults)
    {
        return transferResults
            .Where(static result => result.Status == FileTransferStatus.Success)
            .ToArray();
    }

    private void RegisterMoveUndo(IReadOnlyList<FileTransferResult> results)
    {
        if (results.Count == 0) return;

        var undoData = results.ToArray();
        PushHistory(
            "Undo Move",
            context => MoveEachToFolder(undoData, static item => item.DestinationPath, static item => item.SourcePath, context),
            "Redo Move",
            context => MoveEachToFolder(undoData, static item => item.SourcePath, static item => item.DestinationPath, context),
            GetTransferFolders(undoData));
    }

    // Moves every item from one of its two paths into the folder of the other. One call per
    // target folder (usually one in all), so progress counts through the whole batch and
    // Cancel stops between two items.
    private void MoveEachToFolder(
        IEnumerable<FileTransferResult> items,
        Func<FileTransferResult, string> from,
        Func<FileTransferResult, string> to,
        IFileOperationContext? context)
    {
        foreach (var group in items
                     .Select(item => (Source: from(item), Folder: Path.GetDirectoryName(to(item))))
                     .Where(static pair => !string.IsNullOrWhiteSpace(pair.Folder))
                     .GroupBy(static pair => pair.Folder!, StringComparer.OrdinalIgnoreCase))
        {
            _fileSystemService.MoveFiles(group.Select(static pair => pair.Source).ToArray(), group.Key, operationContext: context);
        }
    }

    private static string?[] GetTransferFolders(IEnumerable<FileTransferResult> results)
    {
        return results
            .SelectMany(static item => new[] { Path.GetDirectoryName(item.SourcePath), Path.GetDirectoryName(item.DestinationPath) })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private void RegisterCopyUndo(IReadOnlyList<FileTransferResult> results)
    {
        if (results.Count == 0) return;

        var copiedPaths = results.Select(static x => x.DestinationPath).ToArray();
        var sourcePaths = results.Select(static x => x.SourcePath).ToArray();
        var destinationDirectories = results
            .Select(static x => Path.GetDirectoryName(x.DestinationPath))
            .ToArray();

        PushHistory(
            "Undo Copy",
            context => _fileSystemService.DeleteFiles(copiedPaths, permanentDelete: true, context),
            "Redo Copy",
            context =>
            {
                for (var i = 0; i < sourcePaths.Length; i++)
                {
                    context?.CancellationToken.ThrowIfCancellationRequested();
                    var destinationDir = destinationDirectories[i];
                    if (string.IsNullOrWhiteSpace(destinationDir)) continue;
                    _fileSystemService.CopyFiles([sourcePaths[i]], destinationDir, operationContext: context);
                }
            },
            destinationDirectories.Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private void RegisterPermanentDeleteUndo(IReadOnlyList<FileTransferResult> stagedItems)
    {
        if (stagedItems.Count == 0) return;

        var restoreData = stagedItems.ToArray();
        PushHistory(
            "Undo Permanent Delete",
            context =>
            {
                for (var i = 0; i < restoreData.Length; i++)
                {
                    context?.CancellationToken.ThrowIfCancellationRequested();
                    var item = restoreData[i];
                    context?.ReportProgress(i, restoreData.Length, Path.GetFileName(item.SourcePath));
                    var restoreDir = Path.GetDirectoryName(item.SourcePath);
                    if (string.IsNullOrWhiteSpace(restoreDir)) continue;

                    var movedBack = GetSuccessfulTransfers(_fileSystemService.MoveFiles([item.DestinationPath], restoreDir));
                    if (movedBack.Length == 0) continue;

                    var restoredPath = movedBack[0].DestinationPath;
                    if (!string.Equals(restoredPath, item.SourcePath, StringComparison.OrdinalIgnoreCase))
                    {
                        var originalName = Path.GetFileName(item.SourcePath);
                        _fileSystemService.RenameFile(restoredPath, originalName);
                    }
                }
            },
            "Redo Permanent Delete",
            context => _fileSystemService.MoveFiles(
                restoreData.Select(static item => item.SourcePath).ToArray(), _undoStagingPath, operationContext: context),
            restoreData.Select(static item => Path.GetDirectoryName(item.SourcePath))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    public void DeletePaths(IEnumerable<string> paths, bool permanentDelete, bool promptUser)
    {
        DeletePathsAsync(paths, permanentDelete, promptUser).GetAwaiter().GetResult();
    }

    public async Task DeletePathsAsync(IEnumerable<string> paths, bool permanentDelete, bool promptUser)
    {
        var deletePaths = paths
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (deletePaths.Length == 0) return;

        if (promptUser)
        {
            var confirmationText = permanentDelete
                ? "Permanently delete selected item(s)? This cannot be undone."
                : "Delete selected item(s) to the Recycle Bin?";

            var confirmed = _dialogService.ShowConfirmation(
                confirmationText,
                permanentDelete ? "Permanent Delete" : "Delete",
                permanentDelete ? System.Windows.MessageBoxImage.Warning : System.Windows.MessageBoxImage.Question);

            if (!confirmed) return;
        }

        try
        {
            if (permanentDelete)
            {
                var stagedItems = await _fileOperationQueueService.EnqueueAsync(
                    $"Permanently deleting {deletePaths.Length} item(s)",
                    context => _fileSystemService.MoveFiles(deletePaths, _undoStagingPath, operationContext: context));
                SetTransferSummary(BuildTransferSummary("Permanently deleted", stagedItems));
                ShowTransferIssues(stagedItems, "Delete Error");
                RegisterPermanentDeleteUndo(GetSuccessfulTransfers(stagedItems));
            }
            else
            {
                await _fileOperationQueueService.EnqueueAsync(
                    $"Deleting {deletePaths.Length} item(s)",
                    context =>
                    {
                        _fileSystemService.DeleteFiles(deletePaths, permanentDelete: false, context);
                        return true;
                    });
                SetTransferSummary($"Deleted {deletePaths.Length} item(s)");
            }

            RefreshAfterOperation(deletePaths.Select(Path.GetDirectoryName));
        }
        catch (OperationCanceledException)
        {
            SetTransferSummary("Delete canceled");
            RefreshAfterOperation(deletePaths.Select(Path.GetDirectoryName));
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Delete failed: {ex.Message}", "Delete Error", System.Windows.MessageBoxImage.Error);
        }
    }

    // folders: the folders the operation touches, so undo / redo can tell the folder tree.
    // The undo / redo actions run on a worker thread (see ApplyHistoryAsync) and get the
    // operation's context for progress and Cancel; they may only touch the disk.
    // afterUndo / afterRedo run on the calling thread once the action went through.
    private void PushHistory(
        string undoDescription,
        Action<IFileOperationContext?> undoAction,
        string redoDescription,
        Action<IFileOperationContext?> redoAction,
        IReadOnlyList<string?>? folders = null,
        Action? afterUndo = null,
        Action? afterRedo = null)
    {
        _historyVersion++;
        _undoStack.Push(new HistoryOperation(undoDescription, undoAction, redoDescription, redoAction, folders, afterUndo, afterRedo));
        _redoStack.Clear();
        UpdateHistoryState();
    }

    private void UpdateHistoryState()
    {
        // While an undo / redo runs neither is offered: the next one starts from its result.
        CanUndo = _undoStack.Count > 0 && !_isApplyingHistory;
        CanRedo = _redoStack.Count > 0 && !_isApplyingHistory;
        UndoDescription = _undoStack.Count > 0 ? _undoStack.Peek().UndoDescription : "Undo";
        RedoDescription = _redoStack.Count > 0 ? _redoStack.Peek().RedoDescription : "Redo";
    }

    public void Dispose()
    {
        _loadDirectoryCts?.Cancel();
        _loadDirectoryCts?.Dispose();
        _fileOperationQueueService.PropertyChanged -= _fileOperationQueuePropertyChangedHandler;
    }

    private sealed record HistoryOperation(
        string UndoDescription,
        Action<IFileOperationContext?> UndoAction,
        string RedoDescription,
        Action<IFileOperationContext?> RedoAction,
        IReadOnlyList<string?>? Folders = null,
        Action? AfterUndo = null,
        Action? AfterRedo = null);

    private sealed record SearchCriteria(
        string SearchTerm,
        NameMatchMode MatchMode,
        bool IncludeContent,
        string ContentSearchTerm,
        bool SearchIncludeHidden,
        bool SearchIncludeSystem,
        bool ReadOnlyOnly,
        bool ArchiveOnly,
        long? MinSize,
        long? MaxSize,
        DateTime? MinDate,
        DateTime? MaxDate,
        bool GlobalShowHidden);

    private List<FileSystemItem> GetPresentedItems(IEnumerable<FileSystemItem> source)
    {
        var items = source.ToList();
        if (items.Count <= 1)
            return items;

        IOrderedEnumerable<FileSystemItem>? groupedOrder = GroupByMode switch
        {
            FileListGroupMode.Name => items.OrderBy(static item => item.GroupNameRank),
            FileListGroupMode.Type => items.OrderBy(static item => item.GroupTypeRank)
                .ThenBy(static item => item.GroupTypeLabel, StringComparer.OrdinalIgnoreCase),
            FileListGroupMode.Size => items.OrderBy(static item => item.GroupSizeRank),
            FileListGroupMode.DateModified => items.OrderBy(static item => item.GroupDateModifiedRank),
            _ => null
        };

        var baseOrder = groupedOrder ?? items.OrderByDescending(static item => item.ItemType == FileSystemItemType.Directory);
        IEnumerable<FileSystemItem> orderedItems = SortMode switch
        {
            FileListSortMode.Name => IsSortDescending
                ? baseOrder.ThenByDescending(static item => item.Name, NaturalStringComparer.Instance)
                : baseOrder.ThenBy(static item => item.Name, NaturalStringComparer.Instance),
            FileListSortMode.Size => ApplyDirection(baseOrder, static item => item.Size)
                .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileListSortMode.Type => ApplyDirection(baseOrder, static item => item.TypeDescription)
                .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileListSortMode.DateModified => ApplyDirection(baseOrder, static item => item.DateModified)
                .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileListSortMode.Company => ApplyDirection(baseOrder, static item => item.ShellProperties.Company)
                .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileListSortMode.Version => ApplyDirection(baseOrder, static item => item.ShellProperties.FileVersion)
                .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileListSortMode.Dimensions => ApplyDirection(baseOrder, static item => item.ShellProperties.Dimensions)
                .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileListSortMode.Duration => ApplyDirection(baseOrder, static item => item.ShellProperties.Duration)
                .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileListSortMode.Manual => ApplyManualSort(items),
            _ => baseOrder.ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase)
        };

        return orderedItems.ToList();
    }

    private IOrderedEnumerable<FileSystemItem> ApplyDirection<TKey>(
        IOrderedEnumerable<FileSystemItem> ordered,
        Func<FileSystemItem, TKey> keySelector)
    {
        return IsSortDescending
            ? ordered.ThenByDescending(keySelector)
            : ordered.ThenBy(keySelector);
    }

    private List<FileSystemItem> ApplyManualSort(IEnumerable<FileSystemItem> items)
    {
        var materialized = items.ToList();
        var manualOrder = GetManualSortNameIndex();
        return materialized
            .OrderBy(item => manualOrder.TryGetValue(item.Name, out var index) ? 0 : 1)
            .ThenBy(item => manualOrder.TryGetValue(item.Name, out var index) ? index : int.MaxValue)
            .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private Dictionary<string, int> GetManualSortNameIndex()
    {
        if (string.IsNullOrWhiteSpace(CurrentPath))
            return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var orderedNames = LoadManualSortOrder?.Invoke(CurrentPath) ?? [];
        return orderedNames
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select((name, index) => new { name, index })
            .ToDictionary(static item => item.name, static item => item.index, StringComparer.OrdinalIgnoreCase);
    }

    private void PersistManualSortOrder()
    {
        if (string.IsNullOrWhiteSpace(CurrentPath))
            return;

        SaveManualSortOrder?.Invoke(CurrentPath, _allItems.Select(static item => item.Name).ToArray());
    }

    private void UpdateManualSortName(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(CurrentPath))
            return;

        var orderedNames = (LoadManualSortOrder?.Invoke(CurrentPath) ?? []).ToList();
        if (orderedNames.Count == 0)
            return;

        var index = orderedNames.FindIndex(name => string.Equals(name, oldName, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return;

        orderedNames[index] = newName;
        SaveManualSortOrder?.Invoke(CurrentPath, orderedNames);
    }
}

public sealed record DirectoryListedEventArgs(string Path, IReadOnlyList<FileSystemItem> Folders);
