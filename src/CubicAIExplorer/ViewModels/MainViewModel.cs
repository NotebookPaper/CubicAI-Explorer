using System.Windows.Documents;
using System.Xml.Linq;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Text.Json;
using System.ComponentModel;
using System.Collections.Specialized;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CubicAIExplorer.Models;
using CubicAIExplorer.Services;

namespace CubicAIExplorer.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private static readonly JsonSerializerOptions IndentedJsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly IFileSystemService _fileSystemService;
    public IFileSystemService FileSystemService => _fileSystemService;
    private readonly IClipboardService _clipboardService;
    private readonly IFileOperationQueueService _fileOperationQueueService;
    private readonly IDialogService _dialogService;
    private readonly Services.SettingsService? _settingsService;
    private readonly Services.BookmarkService? _bookmarkService;
    private readonly Models.UserSettings _userSettings;
    private readonly NotifyCollectionChangedEventHandler _dropStackCollectionChangedHandler;
    private readonly List<ClosedTabState> _recentlyClosedTabs = [];
    private bool _suppressRecentlyClosedTabTracking;

    [ObservableProperty]
    private TabViewModel? _activeTab;

    [ObservableProperty]
    private double _sidebarWidth = 250;

    [ObservableProperty]
    private double _previewWidth = 300;

    [ObservableProperty]
    private FolderTreeNodeViewModel? _selectedTreeNode;

    [ObservableProperty]
    private string _addressBarText = string.Empty;

    [ObservableProperty]
    private string _statusText = "Ready";

    [ObservableProperty]
    private BookmarkItem? _selectedBookmark;

    [ObservableProperty]
    private SavedSearchItem? _selectedSavedSearch;

    [ObservableProperty]
    private bool _isRightPaneActive;

    // Dual pane
    [ObservableProperty]
    private bool _isDualPaneMode;

    [ObservableProperty]
    private bool _isQueueDetailsVisible;

    [ObservableProperty]
    private string _rightPaneAddressText = string.Empty;

    private TabViewModel? _rightPaneTab;
    public TabViewModel? RightPaneTab => _rightPaneTab;

    // Preview
    [ObservableProperty]
    private bool _isPreviewVisible;

    [ObservableProperty]
    private string _previewFileName = string.Empty;

    [ObservableProperty]
    private string _previewFileInfo = string.Empty;

    [ObservableProperty]
    private string _previewText = string.Empty;

    [ObservableProperty]
    private bool _hasPreviewText;

    [ObservableProperty]
    private FlowDocument? _previewFlowDocument;

    [ObservableProperty]
    private bool _hasPreviewRichText;

    [ObservableProperty]
    private ImageSource? _previewImageSource;

    [ObservableProperty]
    private bool _hasPreviewImage;

    [ObservableProperty]
    private string _previewStatusText = string.Empty;

    [ObservableProperty]
    private bool _hasPreviewStatus;

    // Address autocomplete
    [ObservableProperty]
    private bool _isAddressSuggestionsOpen;

    [ObservableProperty]
    private bool _isRightPaneSuggestionsOpen;

    // UI Visibility
    [ObservableProperty]
    private bool _isToolbarVisible = true;

    [ObservableProperty]
    private bool _isAddressBarVisible = true;

    [ObservableProperty]
    private bool _isAddressBarEditMode;

    [ObservableProperty]
    private bool _isStatusBarVisible = true;

    [ObservableProperty]
    private bool _isDrivesVisible = true;

    [ObservableProperty]
    private bool _isTabsVisible = true;

    [ObservableProperty]
    private bool _isRecentFoldersVisible = true;

    [ObservableProperty]
    private bool _isBookmarksVisible = true;

    [ObservableProperty]
    private bool _isBookmarksBarVisible = true;

    [ObservableProperty]
    private bool _isSavedSearchesVisible = true;

    [ObservableProperty]
    private bool _isDropStackVisible;

    [ObservableProperty]
    private bool _isFoldersVisible = true;

    [ObservableProperty]
    private bool _isFiltersVisible = true;

    [ObservableProperty]
    private bool _isDropStackDropTarget;

    [ObservableProperty]
    private DropStackItem? _selectedDropStackItem;

    [ObservableProperty]
    private string _bookmarkDragFeedbackText = string.Empty;

    [ObservableProperty]
    private bool _hasBookmarkDragFeedback;

    [ObservableProperty]
    private bool _isBookmarkDragFeedbackInvalid;

    [ObservableProperty]
    private bool _isBookmarkRootDropTarget;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpdateCurrentNamedSessionCommand))]
    private string _currentNamedSessionName = string.Empty;

    [ObservableProperty]
    private string _currentWindowLayoutName = string.Empty;

    public ObservableCollection<TabViewModel> Tabs { get; } = [];
    public ObservableCollection<FileSystemItem> Drives { get; } = [];
    public ObservableCollection<FolderTreeNodeViewModel> FolderTreeRoots { get; } = [];
    public ObservableCollection<BookmarkItem> Bookmarks { get; } = [];
    public ObservableCollection<NamedSession> NamedSessions { get; } = [];
    public ObservableCollection<WindowLayout> WindowLayouts { get; } = [];
    public ObservableCollection<ExternalTool> ExternalTools { get; } = [];
    public ObservableCollection<BreadcrumbSegment> BreadcrumbSegments { get; } = [];
    public ObservableCollection<RecentFolderItem> RecentFolders { get; } = [];
    public ObservableCollection<SavedSearchItem> SavedSearches { get; } = [];
    public ObservableCollection<NewFileTemplateItem> NewFileTemplates { get; } = [];
    public ObservableCollection<DropStackItem> DropStackItems { get; } = [];
    public ObservableCollection<string> AddressSuggestions { get; } = [];
    public ObservableCollection<string> RightPaneAddressSuggestions { get; } = [];
    public TabViewModel? CurrentPaneTab => IsRightPaneActive && IsDualPaneMode ? _rightPaneTab : ActiveTab;
    public FileListViewModel? CurrentPaneFileList => CurrentPaneTab?.FileList;
    public string CurrentPanePath => CurrentPaneTab?.CurrentPath ?? string.Empty;
    public bool IsLeftPaneActive => !IsRightPaneActive;
    public string CurrentPaneLabel => IsRightPaneActive && IsDualPaneMode ? "Right Pane" : "Left Pane";

    /// <summary>
    /// Status-bar message slot. Routine selection text is shown by the dedicated
    /// selection fields, so this only surfaces transient messages (transfer results,
    /// command feedback).
    /// </summary>
    public string StatusMessage
    {
        get
        {
            var pane = CurrentPaneFileList;
            if (pane != null && StatusText == pane.StatusText)
                return pane.StatusMessage;

            return StatusText == "Ready" ? string.Empty : StatusText;
        }
    }

    partial void OnStatusTextChanged(string value) => OnPropertyChanged(nameof(StatusMessage));
    public string LeftPaneStatusText => ActiveTab?.FileList.StatusText ?? "Ready";
    public string RightPaneStatusText => _rightPaneTab?.FileList.StatusText ?? "Ready";
    public bool HasDropStackItems => DropStackItems.Count > 0;
    public int DropStackItemCount => DropStackItems.Count;
    public bool IsFileOperationQueueBusy => _fileOperationQueueService.IsBusy;
    public bool CanShowQueueDetails => _fileOperationQueueService.IsBusy
        || _fileOperationQueueService.PendingCount > 0
        || _fileOperationQueueService.HasRecentActivity;
    public string FileOperationQueueStatusText => _fileOperationQueueService.StatusText;
    public string FileOperationQueueCurrentOperationText => _fileOperationQueueService.CurrentOperationText;
    public int FileOperationQueueCurrentOperationCompletedSteps => _fileOperationQueueService.CurrentOperationCompletedSteps;
    public int FileOperationQueueCurrentOperationTotalSteps => _fileOperationQueueService.CurrentOperationTotalSteps;
    public double FileOperationQueueCurrentOperationProgressFraction => _fileOperationQueueService.CurrentOperationProgressFraction;
    public string FileOperationQueueCurrentOperationProgressText => _fileOperationQueueService.CurrentOperationProgressText;
    public string FileOperationQueueCurrentOperationDetailText => _fileOperationQueueService.CurrentOperationDetailText;
    public int FileOperationQueuePendingCount => _fileOperationQueueService.PendingCount;
    public string FileOperationQueueLastCompletedOperationText => _fileOperationQueueService.LastCompletedOperationText;
    public string FileOperationQueueLastCompletedStatusText => _fileOperationQueueService.LastCompletedStatusText;
    public ReadOnlyObservableCollection<FileOperationQueueHistoryEntry> FileOperationQueueRecentOperations => _fileOperationQueueService.RecentOperations;
    public bool CanCancelFileOperationQueue => _fileOperationQueueService.CanCancel;
    public string ActiveUndoDescription => CurrentPaneFileList?.UndoDescription ?? "Undo";
    public string ActiveRedoDescription => CurrentPaneFileList?.RedoDescription ?? "Redo";
    public bool HasRecentlyClosedTabs => _recentlyClosedTabs.Count > 0;

    public event EventHandler? DualPaneModeChanged;
    public event EventHandler? PreviewModeChanged;
    public event EventHandler? OpenPreferencesRequested;
    public event EventHandler<string?>? SplitFileRequested;
    public event EventHandler<string?>? JoinFileRequested;
    public event EventHandler<string?>? ChecksumRequested;
    public event EventHandler<FileSystemItem>? BookmarkPropertiesRequested;

    public Models.UserSettings CurrentSettings => _userSettings;
    public IReadOnlyList<DetailsColumnSetting> DetailsColumnSettings => _userSettings.DetailsColumns;

    private const int MaxRecentFolders = 15;
    private const int MaxRecentlyClosedTabs = 20;

    public MainViewModel(IFileSystemService fileSystemService, IClipboardService clipboardService,
        Services.SettingsService? settingsService = null,
        Models.UserSettings? userSettings = null,
        IFileOperationQueueService? fileOperationQueueService = null,
        Services.BookmarkService? bookmarkService = null,
        IDialogService? dialogService = null)
    {
        _fileSystemService = fileSystemService;
        _clipboardService = clipboardService;
        _fileOperationQueueService = fileOperationQueueService ?? new FileOperationQueueService();
        _dialogService = dialogService ?? HeadlessDialogService.Instance;
        _settingsService = settingsService;
        _bookmarkService = bookmarkService;
        _userSettings = userSettings ?? new Models.UserSettings();
        _userSettings.NewFileTemplatesPath = NormalizeNewFileTemplatesPath(_userSettings.NewFileTemplatesPath);
        _userSettings.ExternalTools = NormalizeExternalTools(_userSettings.ExternalTools);

        // Initialize UI visibility from settings
        _isToolbarVisible = _userSettings.ShowToolbar;
        _isAddressBarVisible = _userSettings.ShowAddressBar;
        _isAddressBarEditMode = _userSettings.AddressBarEditMode;
        _isStatusBarVisible = _userSettings.ShowStatusBar;
        _isDrivesVisible = _userSettings.ShowDrives;
        _isTabsVisible = _userSettings.ShowTabs;
        _isRecentFoldersVisible = _userSettings.ShowRecentFolders;
        _isBookmarksVisible = _userSettings.ShowBookmarks;
        _isBookmarksBarVisible = _userSettings.ShowBookmarksBar;
        _isSavedSearchesVisible = _userSettings.ShowSavedSearches;
        _isDropStackVisible = _userSettings.ShowDropStack;
        _isFoldersVisible = _userSettings.ShowFolders;
        _isFiltersVisible = _userSettings.ShowFilters;

        // Initialize Window state
        _sidebarWidth = _userSettings.SidebarWidth;
        _previewWidth = _userSettings.PreviewWidth;
        RefreshNamedSessionsFromSettings();
        RefreshWindowLayoutsFromSettings();
        RefreshExternalToolsFromSettings();

        _fileOperationQueueService.PropertyChanged += OnFileOperationQueuePropertyChanged;

        if (_settingsService != null)
            _settingsService.SettingsChanged += OnExternalSettingsChanged;

        if (_bookmarkService != null)
            _bookmarkService.BookmarksChanged += OnExternalBookmarksChanged;

        _dropStackCollectionChangedHandler = (_, _) =>
        {
            OnPropertyChanged(nameof(HasDropStackItems));
            OnPropertyChanged(nameof(DropStackItemCount));
        };
        DropStackItems.CollectionChanged += _dropStackCollectionChangedHandler;

        LoadBookmarks();
        LoadRecentFolders();
        LoadSavedSearches();
        LoadDrives();
        RefreshNewFileTemplatesCatalog();

        InitializeTabsFromSettings();
    }

    private void InitializeTabsFromSettings()
    {
        var startupSession = GetStartupNamedSession();
        if (startupSession != null && ApplyNamedSession(startupSession, setCurrentSession: true))
            return;

        var savedTabs = GetPersistedTabItems(_userSettings.OpenTabItems, _userSettings.OpenTabs);
        if (savedTabs.Count > 0)
        {
            foreach (var tabState in savedTabs)
            {
                if (!_fileSystemService.DirectoryExists(tabState.Path))
                    continue;

                CreateTab(tabState.Path, tabState, activate: false);
            }
        }

        if (Tabs.Count == 0)
        {
            NewTab();
        }
        else
        {
            var index = Math.Clamp(_userSettings.ActiveTabIndex, 0, Tabs.Count - 1);
            ActiveTab = Tabs[index];
        }

        if (!string.IsNullOrWhiteSpace(_userSettings.RightPanePath) && _fileSystemService.DirectoryExists(_userSettings.RightPanePath))
        {
            if (!IsDualPaneMode) ToggleDualPane();
            _rightPaneTab?.NavigateTo(_userSettings.RightPanePath);
        }
    }

    private void OnExternalSettingsChanged(object? sender, Models.UserSettings newSettings)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            // Update visibility and window state only - don't force-reload tabs while user is working
            IsToolbarVisible = newSettings.ShowToolbar;
            IsAddressBarVisible = newSettings.ShowAddressBar;
            IsStatusBarVisible = newSettings.ShowStatusBar;
            IsDrivesVisible = newSettings.ShowDrives;
            IsTabsVisible = newSettings.ShowTabs;
            IsRecentFoldersVisible = newSettings.ShowRecentFolders;
            IsBookmarksVisible = newSettings.ShowBookmarks;
            IsBookmarksBarVisible = newSettings.ShowBookmarksBar;
            IsSavedSearchesVisible = newSettings.ShowSavedSearches;
            IsDropStackVisible = newSettings.ShowDropStack;
            IsFoldersVisible = newSettings.ShowFolders;
            IsFiltersVisible = newSettings.ShowFilters;
            SidebarWidth = newSettings.SidebarWidth;
            PreviewWidth = newSettings.PreviewWidth;
            _userSettings.OpenTabs = newSettings.OpenTabs ?? [];
            _userSettings.OpenTabItems = GetPersistedTabItems(newSettings.OpenTabItems, newSettings.OpenTabs);
            _userSettings.NamedSessions = newSettings.NamedSessions ?? [];
            _userSettings.WindowLayouts = newSettings.WindowLayouts ?? [];
            _userSettings.StartupSessionName = newSettings.StartupSessionName ?? string.Empty;
            _userSettings.NewFileTemplatesPath = NormalizeNewFileTemplatesPath(newSettings.NewFileTemplatesPath);
            _userSettings.ExternalTools = NormalizeExternalTools(newSettings.ExternalTools);
            _userSettings.FilterMatchMode = newSettings.FilterMatchMode;
            _userSettings.SearchMatchMode = newSettings.SearchMatchMode;
            _userSettings.ClearFilterOnFolderChange = newSettings.ClearFilterOnFolderChange;
            _userSettings.FilterHistory = newSettings.FilterHistory ?? [];
            _userSettings.DetailsColumns = CloneDetailsColumnSettings(newSettings.DetailsColumns);
            _userSettings.ManualSortFolders = CloneManualSortFolders(newSettings.ManualSortFolders);
            RefreshNewFileTemplatesCatalog();
            RefreshNamedSessionsFromSettings();
            RefreshWindowLayoutsFromSettings();
            RefreshExternalToolsFromSettings();
            ApplyFilterPreferencesToAllTabs();
            OnPropertyChanged(nameof(DetailsColumnSettings));
            if (!string.IsNullOrWhiteSpace(CurrentNamedSessionName)
                && FindNamedSession(CurrentNamedSessionName) == null)
            {
                CurrentNamedSessionName = string.Empty;
            }
            if (!string.IsNullOrWhiteSpace(CurrentWindowLayoutName)
                && FindWindowLayout(CurrentWindowLayoutName) == null)
            {
                CurrentWindowLayoutName = string.Empty;
            }
        });
    }

    private void RefreshNamedSessionsFromSettings()
    {
        NamedSessions.Clear();
        foreach (var session in (_userSettings.NamedSessions ?? [])
                     .Select(CloneNamedSession)
                     .Where(static session => !string.IsNullOrWhiteSpace(session.Name))
                     .OrderBy(static session => session.Name, StringComparer.OrdinalIgnoreCase))
        {
            NamedSessions.Add(session);
        }
    }

    private NamedSession? GetStartupNamedSession()
    {
        if (string.IsNullOrWhiteSpace(_userSettings.StartupSessionName))
            return null;

        return FindNamedSession(_userSettings.StartupSessionName);
    }

    private NamedSession? FindNamedSession(string? rawName)
    {
        var name = NormalizeSessionName(rawName);
        if (string.IsNullOrWhiteSpace(name))
            return null;

        return NamedSessions.FirstOrDefault(session =>
            string.Equals(session.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeSessionName(string? rawName)
        => rawName?.Trim() ?? string.Empty;

    private static string NormalizeLayoutName(string? rawName)
        => rawName?.Trim() ?? string.Empty;

    private static string NormalizeNewFileTemplatesPath(string? rawPath)
    {
        var path = rawPath?.Trim();
        return string.IsNullOrWhiteSpace(path)
            ? Models.UserSettings.GetDefaultNewFileTemplatesPath()
            : path;
    }

    private static List<ExternalTool> NormalizeExternalTools(IEnumerable<ExternalTool>? tools)
    {
        return (tools ?? [])
            .Select(CloneExternalTool)
            .Where(static tool => !string.IsNullOrWhiteSpace(tool.Name)
                && !string.IsNullOrWhiteSpace(tool.ToolPath))
            .ToList();
    }

    private static ExternalTool CloneExternalTool(ExternalTool tool)
    {
        return new ExternalTool
        {
            Name = tool.Name?.Trim() ?? string.Empty,
            ToolPath = tool.ToolPath?.Trim() ?? string.Empty,
            Arguments = tool.Arguments?.Trim() ?? string.Empty
        };
    }

    private static NamedSession CloneNamedSession(NamedSession session)
    {
        return new NamedSession
        {
            Name = NormalizeSessionName(session.Name),
            OpenTabs = session.OpenTabs
                .Where(static path => !string.IsNullOrWhiteSpace(path))
                .ToList(),
            OpenTabItems = session.OpenTabItems
                .Where(static item => !string.IsNullOrWhiteSpace(item.Path))
                .Select(CloneTabItem)
                .ToList(),
            ActiveTabIndex = session.ActiveTabIndex,
            RightPanePath = session.RightPanePath ?? string.Empty,
            IsDualPaneMode = session.IsDualPaneMode
        };
    }

    private void RefreshWindowLayoutsFromSettings()
    {
        WindowLayouts.Clear();
        foreach (var layout in (_userSettings.WindowLayouts ?? [])
                     .Select(CloneWindowLayout)
                     .Where(static layout => !string.IsNullOrWhiteSpace(layout.Name))
                     .OrderBy(static layout => layout.Name, StringComparer.OrdinalIgnoreCase))
        {
            WindowLayouts.Add(layout);
        }
    }

    private WindowLayout? FindWindowLayout(string? rawName)
    {
        var name = NormalizeLayoutName(rawName);
        if (string.IsNullOrWhiteSpace(name))
            return null;

        return WindowLayouts.FirstOrDefault(layout =>
            string.Equals(layout.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static WindowLayout CloneWindowLayout(WindowLayout layout)
    {
        return new WindowLayout
        {
            Name = NormalizeLayoutName(layout.Name),
            SidebarWidth = layout.SidebarWidth,
            PreviewWidth = layout.PreviewWidth,
            IsDualPaneMode = layout.IsDualPaneMode,
            IsPreviewVisible = layout.IsPreviewVisible,
            ShowDrives = layout.ShowDrives,
            ShowRecentFolders = layout.ShowRecentFolders,
            ShowBookmarks = layout.ShowBookmarks,
            ShowBookmarksBar = layout.ShowBookmarksBar,
            ShowSavedSearches = layout.ShowSavedSearches,
            ViewMode = NormalizeLayoutViewMode(layout.ViewMode)
        };
    }

    private void RefreshExternalToolsFromSettings()
    {
        ExternalTools.Clear();
        foreach (var tool in (_userSettings.ExternalTools ?? [])
                     .Select(CloneExternalTool)
                     .Where(static tool => !string.IsNullOrWhiteSpace(tool.Name)
                         && !string.IsNullOrWhiteSpace(tool.ToolPath))
                     .OrderBy(static tool => tool.Name, StringComparer.OrdinalIgnoreCase))
        {
            ExternalTools.Add(tool);
        }
    }

    private NamedSession CaptureCurrentSession(string sessionName)
    {
        var openTabItems = Tabs
            .Select(static tab => tab.ToPersistedItem())
            .Where(item => !string.IsNullOrWhiteSpace(item.Path) && _fileSystemService.DirectoryExists(item.Path))
            .ToList();

        return new NamedSession
        {
            Name = NormalizeSessionName(sessionName),
            OpenTabs = openTabItems.Select(static item => item.Path).ToList(),
            OpenTabItems = openTabItems.Select(CloneTabItem).ToList(),
            ActiveTabIndex = ActiveTab != null ? Math.Max(0, Tabs.IndexOf(ActiveTab)) : 0,
            RightPanePath = IsDualPaneMode ? _rightPaneTab?.CurrentPath ?? string.Empty : string.Empty,
            IsDualPaneMode = IsDualPaneMode
        };
    }

    private bool ApplyNamedSession(NamedSession session, bool setCurrentSession)
    {
        return SuppressRecentlyClosedTabTracking(() =>
        {
            var tabItems = GetPersistedTabItems(session.OpenTabItems, session.OpenTabs)
                .Where(item => _fileSystemService.DirectoryExists(item.Path))
                .DistinctBy(static item => item.Path, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (tabItems.Count == 0)
                return false;

            _recentlyClosedTabs.Clear();
            RaiseRecentlyClosedTabsChanged();

            foreach (var tab in Tabs.ToList())
            {
                DetachTab(tab);
            }

            Tabs.Clear();
            ActiveTab = null;

            foreach (var tabState in tabItems)
            {
                CreateTab(tabState.Path, tabState, activate: false);
            }

            ActiveTab = Tabs[Math.Clamp(session.ActiveTabIndex, 0, Tabs.Count - 1)];

            if (session.IsDualPaneMode)
            {
                if (!IsDualPaneMode)
                    ToggleDualPane();

                var rightPanePath = !string.IsNullOrWhiteSpace(session.RightPanePath)
                    && _fileSystemService.DirectoryExists(session.RightPanePath)
                    ? session.RightPanePath
                    : ActiveTab.CurrentPath;
                _rightPaneTab?.NavigateTo(rightPanePath);
            }
            else if (IsDualPaneMode)
            {
                ToggleDualPane();
            }

            if (setCurrentSession)
                CurrentNamedSessionName = session.Name;

            RefreshCurrentPaneState();
            SaveSettings();
            return true;
        });
    }

    private void ApplyTabDefaults(TabViewModel tab)
    {
        if (_userSettings.ShowHiddenFiles)
            tab.FileList.ShowHiddenFiles = true;
        if (_userSettings.DefaultViewMode is "List" or "Tiles")
            tab.FileList.ViewMode = _userSettings.DefaultViewMode;
        tab.FileList.LoadManualSortOrder = GetManualSortOrder;
        tab.FileList.SaveManualSortOrder = SaveManualSortOrder;
    }

    private static List<TabItem> GetPersistedTabItems(IReadOnlyCollection<TabItem>? tabItems, IReadOnlyCollection<string>? fallbackPaths)
    {
        if (tabItems is { Count: > 0 })
        {
            return tabItems
                .Where(static item => !string.IsNullOrWhiteSpace(item.Path))
                .Select(CloneTabItem)
                .ToList();
        }

        return (fallbackPaths ?? [])
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Select(path => new TabItem { Path = path, Title = string.Empty })
            .ToList();
    }

    private static TabItem CloneTabItem(TabItem item)
    {
        return new TabItem
        {
            Id = item.Id,
            Path = item.Path?.Trim() ?? string.Empty,
            Title = item.Title ?? string.Empty,
            IsLocked = item.IsLocked,
            LockedRootPath = item.LockedRootPath?.Trim() ?? string.Empty,
            TabColor = item.TabColor?.Trim() ?? string.Empty
        };
    }

    private TabViewModel CreateTab(string path, TabItem? tabState, bool activate, int? insertIndex = null)
    {
        var tab = new TabViewModel(_fileSystemService, _clipboardService, _fileOperationQueueService, _dialogService);
        AttachTab(tab);
        var targetIndex = insertIndex.HasValue
            ? Math.Clamp(insertIndex.Value, 0, Tabs.Count)
            : Tabs.Count;
        Tabs.Insert(targetIndex, tab);
        ApplyTabDefaults(tab);
        tab.ApplyPersistedState(tabState);
        if (activate)
            ActiveTab = tab;
        tab.NavigateTo(path);
        if (!activate && ActiveTab == null)
            ActiveTab = tab;
        return tab;
    }

    public bool SaveNamedSession(string rawName, bool overwriteExisting)
    {
        var sessionName = NormalizeSessionName(rawName);
        if (string.IsNullOrWhiteSpace(sessionName))
            return false;

        var session = CaptureCurrentSession(sessionName);
        var existing = FindNamedSession(sessionName);

        if (existing != null && !overwriteExisting)
            return false;

        if (existing != null)
        {
            var existingIndex = NamedSessions.IndexOf(existing);
            NamedSessions[existingIndex] = session;
        }
        else
        {
            NamedSessions.Add(session);
        }

        ReorderNamedSessions();
        CurrentNamedSessionName = sessionName;
        SaveSettings();
        return true;
    }

    public bool LoadNamedSession(string rawName)
    {
        var session = FindNamedSession(rawName);
        return session != null && ApplyNamedSession(session, setCurrentSession: true);
    }

    public bool DeleteNamedSession(string rawName)
    {
        var session = FindNamedSession(rawName);
        if (session == null)
            return false;

        NamedSessions.Remove(session);
        if (string.Equals(CurrentNamedSessionName, session.Name, StringComparison.OrdinalIgnoreCase))
            CurrentNamedSessionName = string.Empty;
        if (string.Equals(_userSettings.StartupSessionName, session.Name, StringComparison.OrdinalIgnoreCase))
            _userSettings.StartupSessionName = string.Empty;

        SaveSettings();
        return true;
    }

    public bool SetStartupSession(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            _userSettings.StartupSessionName = string.Empty;
            SaveSettings();
            return true;
        }

        var session = FindNamedSession(rawName);
        if (session == null)
            return false;

        _userSettings.StartupSessionName = session.Name;
        SaveSettings();
        return true;
    }

    public string GetStartupSessionName() => _userSettings.StartupSessionName;

    private void ReorderNamedSessions()
    {
        var ordered = NamedSessions
            .OrderBy(static session => session.Name, StringComparer.OrdinalIgnoreCase)
            .Select(CloneNamedSession)
            .ToList();

        NamedSessions.Clear();
        foreach (var session in ordered)
            NamedSessions.Add(session);
    }

    private static string NormalizeLayoutViewMode(string? rawMode)
        => rawMode is "List" or "Tiles" ? rawMode : "Details";

    private WindowLayout CaptureCurrentLayout(string layoutName)
    {
        return new WindowLayout
        {
            Name = NormalizeLayoutName(layoutName),
            SidebarWidth = Math.Max(150, SidebarWidth),
            PreviewWidth = Math.Max(180, PreviewWidth),
            IsDualPaneMode = IsDualPaneMode,
            IsPreviewVisible = IsPreviewVisible,
            ShowDrives = IsDrivesVisible,
            ShowRecentFolders = IsRecentFoldersVisible,
            ShowBookmarks = IsBookmarksVisible,
            ShowBookmarksBar = IsBookmarksBarVisible,
            ShowSavedSearches = IsSavedSearchesVisible,
            ViewMode = NormalizeLayoutViewMode(CurrentPaneFileList?.ViewMode ?? _userSettings.DefaultViewMode)
        };
    }

    public bool SaveWindowLayout(string rawName, bool overwriteExisting)
    {
        var layoutName = NormalizeLayoutName(rawName);
        if (string.IsNullOrWhiteSpace(layoutName))
            return false;

        var layout = CaptureCurrentLayout(layoutName);
        var existing = FindWindowLayout(layoutName);
        if (existing != null && !overwriteExisting)
            return false;

        if (existing != null)
        {
            var existingIndex = WindowLayouts.IndexOf(existing);
            WindowLayouts[existingIndex] = layout;
        }
        else
        {
            WindowLayouts.Add(layout);
        }

        ReorderWindowLayouts();
        CurrentWindowLayoutName = layoutName;
        SaveSettings();
        return true;
    }

    public bool ApplyWindowLayout(string rawName)
    {
        var layout = FindWindowLayout(rawName);
        if (layout == null)
            return false;

        ApplyWindowLayout(layout);
        return true;
    }

    public bool DeleteWindowLayout(string rawName)
    {
        var layout = FindWindowLayout(rawName);
        if (layout == null)
            return false;

        WindowLayouts.Remove(layout);
        if (string.Equals(CurrentWindowLayoutName, layout.Name, StringComparison.OrdinalIgnoreCase))
            CurrentWindowLayoutName = string.Empty;

        SaveSettings();
        return true;
    }

    private void ApplyWindowLayout(WindowLayout layout)
    {
        var normalizedViewMode = NormalizeLayoutViewMode(layout.ViewMode);

        IsDrivesVisible = layout.ShowDrives;
        IsRecentFoldersVisible = layout.ShowRecentFolders;
        IsBookmarksVisible = layout.ShowBookmarks;
        IsBookmarksBarVisible = layout.ShowBookmarksBar;
        IsSavedSearchesVisible = layout.ShowSavedSearches;
        SidebarWidth = Math.Max(150, layout.SidebarWidth);
        PreviewWidth = Math.Max(180, layout.PreviewWidth);

        if (IsDualPaneMode != layout.IsDualPaneMode)
            ToggleDualPane();

        if (IsPreviewVisible != layout.IsPreviewVisible)
            TogglePreview();

        foreach (var tab in Tabs)
            tab.FileList.ViewMode = normalizedViewMode;

        if (_rightPaneTab != null)
            _rightPaneTab.FileList.ViewMode = normalizedViewMode;

        _userSettings.DefaultViewMode = normalizedViewMode;
        CurrentWindowLayoutName = layout.Name;
        RefreshCurrentPaneState();
        SaveSettings();
    }

    private void ReorderWindowLayouts()
    {
        var ordered = WindowLayouts
            .OrderBy(static layout => layout.Name, StringComparer.OrdinalIgnoreCase)
            .Select(CloneWindowLayout)
            .ToList();

        WindowLayouts.Clear();
        foreach (var layout in ordered)
            WindowLayouts.Add(layout);
    }

    public void ActivateLeftPane() => IsRightPaneActive = false;

    public void ActivateRightPane()
    {
        if (IsDualPaneMode && _rightPaneTab != null)
            IsRightPaneActive = true;
    }

    private void AttachTab(TabViewModel tab)
    {
        ApplyFilterPreferences(tab.FileList);
        tab.NavigateRequested += OnTabNavigateRequested;
        tab.FileList.FilterHistoryEntryAdded += OnFilterHistoryEntryAdded;
        tab.PropertyChanged += OnTabPropertyChanged;
        tab.FileList.PropertyChanged += OnFileListPropertyChanged;
        tab.FileList.DirectoryListed += OnFileListDirectoryListed;
        tab.FileList.OtherFoldersChanged += OnFileListOtherFoldersChanged;
        tab.FileList.FoldersChanged += OnFileListFoldersChanged;
    }

    private void DetachTab(TabViewModel tab)
    {
        tab.NavigateRequested -= OnTabNavigateRequested;
        tab.FileList.FilterHistoryEntryAdded -= OnFilterHistoryEntryAdded;
        tab.PropertyChanged -= OnTabPropertyChanged;
        tab.FileList.PropertyChanged -= OnFileListPropertyChanged;
        tab.FileList.DirectoryListed -= OnFileListDirectoryListed;
        tab.FileList.OtherFoldersChanged -= OnFileListOtherFoldersChanged;
        tab.FileList.FoldersChanged -= OnFileListFoldersChanged;
        _stalePanes.Remove(tab.FileList);
        tab.Dispose();
    }

    private void OnTabNavigateRequested(object? sender, string path)
    {
        if (sender is TabViewModel tab)
            NavigateTabToPath(tab, path);
    }

    private void OnTabPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not TabViewModel tab)
            return;

        if (e.PropertyName is nameof(TabViewModel.IsLocked)
            or nameof(TabViewModel.LockedRootPath)
            or nameof(TabViewModel.TabColor))
        {
            SaveSettings();
            return;
        }

        if (e.PropertyName != nameof(TabViewModel.CurrentPath))
            return;

        if (tab == ActiveTab)
            AddToRecentFolders(tab.CurrentPath);

        if (tab == _rightPaneTab)
            RightPaneAddressText = tab.CurrentPath;

        if (tab == CurrentPaneTab)
            RefreshCurrentPaneState();

        SaveSettings();
    }

    private void OnFileListPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not FileListViewModel fileList)
            return;

        RaisePaneStatusProperties(fileList);

        var isCurrentPane = CurrentPaneFileList == fileList;
        if (!isCurrentPane)
            return;

        switch (e.PropertyName)
        {
            case nameof(FileListViewModel.StatusText):
                StatusText = fileList.StatusText;
                RaiseCurrentPaneCommandProperties();
                break;
            case nameof(FileListViewModel.FilterMatchMode):
                UpdateFilterPreferences(fileList.FilterMatchMode, fileList.SearchMatchMode, fileList.ClearFilterOnFolderChange);
                break;
            case nameof(FileListViewModel.SearchMatchMode):
                UpdateFilterPreferences(fileList.FilterMatchMode, fileList.SearchMatchMode, fileList.ClearFilterOnFolderChange);
                break;
            case nameof(FileListViewModel.ClearFilterOnFolderChange):
                UpdateFilterPreferences(fileList.FilterMatchMode, fileList.SearchMatchMode, fileList.ClearFilterOnFolderChange);
                break;
            case nameof(FileListViewModel.SelectedItem):
            case nameof(FileListViewModel.CurrentPath):
                UpdatePreview();
                RaiseCurrentPaneCommandProperties();
                break;
            case nameof(FileListViewModel.UndoDescription):
            case nameof(FileListViewModel.RedoDescription):
                RaiseCurrentPaneCommandProperties();
                break;
        }
    }

    private void OnFileOperationQueuePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IFileOperationQueueService.IsBusy))
            OnPropertyChanged(nameof(IsFileOperationQueueBusy));

        if (e.PropertyName == nameof(IFileOperationQueueService.StatusText)
            || e.PropertyName == nameof(IFileOperationQueueService.IsBusy)
            || e.PropertyName == nameof(IFileOperationQueueService.HasRecentActivity)
            || e.PropertyName == nameof(IFileOperationQueueService.PendingCount)
            || e.PropertyName == nameof(IFileOperationQueueService.CanCancel)
            || e.PropertyName == nameof(IFileOperationQueueService.CurrentOperationText)
            || e.PropertyName == nameof(IFileOperationQueueService.CurrentOperationCompletedSteps)
            || e.PropertyName == nameof(IFileOperationQueueService.CurrentOperationTotalSteps)
            || e.PropertyName == nameof(IFileOperationQueueService.CurrentOperationDetailText)
            || e.PropertyName == nameof(IFileOperationQueueService.LastCompletedOperationText)
            || e.PropertyName == nameof(IFileOperationQueueService.LastCompletedStatusText)
            || e.PropertyName == nameof(IFileOperationQueueService.RecentOperations))
        {
            OnPropertyChanged(nameof(FileOperationQueueStatusText));
            OnPropertyChanged(nameof(CanShowQueueDetails));
            OnPropertyChanged(nameof(CanCancelFileOperationQueue));
            OnPropertyChanged(nameof(FileOperationQueueCurrentOperationText));
            OnPropertyChanged(nameof(FileOperationQueueCurrentOperationCompletedSteps));
            OnPropertyChanged(nameof(FileOperationQueueCurrentOperationTotalSteps));
            OnPropertyChanged(nameof(FileOperationQueueCurrentOperationProgressFraction));
            OnPropertyChanged(nameof(FileOperationQueueCurrentOperationProgressText));
            OnPropertyChanged(nameof(FileOperationQueueCurrentOperationDetailText));
            OnPropertyChanged(nameof(FileOperationQueuePendingCount));
            OnPropertyChanged(nameof(FileOperationQueueLastCompletedOperationText));
            OnPropertyChanged(nameof(FileOperationQueueLastCompletedStatusText));
            OnPropertyChanged(nameof(FileOperationQueueRecentOperations));
        }

        if (!CanShowQueueDetails && IsQueueDetailsVisible)
            IsQueueDetailsVisible = false;
    }

    private void OnFilterHistoryEntryAdded(object? sender, string entry)
    {
        var normalized = entry.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            return;

        var history = GetFilterHistorySnapshot();
        history.RemoveAll(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase));
        history.Insert(0, normalized);
        while (history.Count > 15)
            history.RemoveAt(history.Count - 1);

        _userSettings.FilterHistory = history;
        ApplyFilterHistoryToAllTabs(history);
        SaveSettings();
    }

    private void ApplyFilterPreferences(FileListViewModel fileList)
    {
        fileList.FilterMatchMode = _userSettings.FilterMatchMode;
        fileList.SearchMatchMode = _userSettings.SearchMatchMode;
        fileList.ClearFilterOnFolderChange = _userSettings.ClearFilterOnFolderChange;
        fileList.SetFilterHistory(_userSettings.FilterHistory ?? []);
    }

    private void ApplyFilterPreferencesToAllTabs()
    {
        foreach (var tab in Tabs)
            ApplyFilterPreferences(tab.FileList);

        if (_rightPaneTab != null)
            ApplyFilterPreferences(_rightPaneTab.FileList);
    }

    private void ApplyFilterHistoryToAllTabs(IReadOnlyCollection<string> history)
    {
        foreach (var tab in Tabs)
            tab.FileList.SetFilterHistory(history);

        _rightPaneTab?.FileList.SetFilterHistory(history);
    }

    public IReadOnlyList<DetailsColumnSetting> GetDetailsColumnSettings()
    {
        var settings = CloneDetailsColumnSettings(_userSettings.DetailsColumns);
        if (settings.Count == 0)
            settings = CreateDefaultDetailsColumnSettings();

        return settings
            .OrderBy(static setting => setting.DisplayOrder)
            .ToList();
    }

    public void SaveDetailsColumnSettings(IEnumerable<DetailsColumnSetting> settings)
    {
        _userSettings.DetailsColumns = NormalizeDetailsColumnSettings(settings);
        OnPropertyChanged(nameof(DetailsColumnSettings));
        SaveSettings();
    }

    public IReadOnlyList<string> GetManualSortOrder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            return [];

        return _userSettings.ManualSortFolders
            .FirstOrDefault(order => string.Equals(order.FolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
            ?.OrderedNames
            ?.Where(static name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray()
            ?? [];
    }

    public void SaveManualSortOrder(string folderPath, IReadOnlyList<string> orderedNames)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            return;

        var normalizedNames = orderedNames
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existing = _userSettings.ManualSortFolders
            .FirstOrDefault(order => string.Equals(order.FolderPath, folderPath, StringComparison.OrdinalIgnoreCase));

        if (normalizedNames.Count == 0)
        {
            if (existing != null)
            {
                _userSettings.ManualSortFolders.Remove(existing);
                SaveSettings();
            }

            return;
        }

        if (existing == null)
        {
            _userSettings.ManualSortFolders.Add(new ManualSortFolderOrder
            {
                FolderPath = folderPath,
                OrderedNames = normalizedNames
            });
        }
        else
        {
            existing.FolderPath = folderPath;
            existing.OrderedNames = normalizedNames;
        }

        _userSettings.ManualSortFolders = NormalizeManualSortFolders(_userSettings.ManualSortFolders);
        SaveSettings();
    }

    private static List<DetailsColumnSetting> CreateDefaultDetailsColumnSettings()
    {
        return
        [
            new DetailsColumnSetting { ColumnId = DetailsColumnId.Name, Width = 241, IsVisible = true, DisplayOrder = 0 },
            new DetailsColumnSetting { ColumnId = DetailsColumnId.Size, Width = 96, IsVisible = true, DisplayOrder = 1 },
            new DetailsColumnSetting { ColumnId = DetailsColumnId.Type, Width = 120, IsVisible = true, DisplayOrder = 2 },
            new DetailsColumnSetting { ColumnId = DetailsColumnId.DateModified, Width = 130, IsVisible = true, DisplayOrder = 3 },
            new DetailsColumnSetting { ColumnId = DetailsColumnId.Company, Width = 150, IsVisible = false, DisplayOrder = 4 },
            new DetailsColumnSetting { ColumnId = DetailsColumnId.Version, Width = 100, IsVisible = false, DisplayOrder = 5 },
            new DetailsColumnSetting { ColumnId = DetailsColumnId.Dimensions, Width = 100, IsVisible = false, DisplayOrder = 6 },
            new DetailsColumnSetting { ColumnId = DetailsColumnId.Duration, Width = 80, IsVisible = false, DisplayOrder = 7 }
        ];
    }

    private static List<DetailsColumnSetting> CloneDetailsColumnSettings(IEnumerable<DetailsColumnSetting>? settings)
    {
        return (settings ?? [])
            .Select(static setting => new DetailsColumnSetting
            {
                ColumnId = setting.ColumnId,
                Width = setting.Width,
                IsVisible = setting.IsVisible,
                DisplayOrder = setting.DisplayOrder
            })
            .ToList();
    }

    private static List<DetailsColumnSetting> NormalizeDetailsColumnSettings(IEnumerable<DetailsColumnSetting>? settings)
    {
        var incoming = CloneDetailsColumnSettings(settings);
        var defaults = CreateDefaultDetailsColumnSettings();
        var byId = incoming
            .GroupBy(static setting => setting.ColumnId)
            .ToDictionary(static group => group.Key, static group => group.First());

        var normalized = new List<DetailsColumnSetting>(defaults.Count);
        for (var i = 0; i < defaults.Count; i++)
        {
            var fallback = defaults[i];
            if (!byId.TryGetValue(fallback.ColumnId, out var candidate))
                candidate = fallback;

            normalized.Add(new DetailsColumnSetting
            {
                ColumnId = fallback.ColumnId,
                Width = candidate.Width > 24 ? candidate.Width : fallback.Width,
                IsVisible = candidate.IsVisible,
                DisplayOrder = candidate.DisplayOrder
            });
        }

        var ordered = normalized
            .OrderBy(static setting => setting.DisplayOrder)
            .ThenBy(static setting => setting.ColumnId)
            .ToList();

        for (var i = 0; i < ordered.Count; i++)
            ordered[i].DisplayOrder = i;

        return ordered;
    }

    private static List<ManualSortFolderOrder> CloneManualSortFolders(IEnumerable<ManualSortFolderOrder>? orders)
    {
        return (orders ?? [])
            .Where(static order => !string.IsNullOrWhiteSpace(order.FolderPath))
            .Select(static order => new ManualSortFolderOrder
            {
                FolderPath = order.FolderPath.Trim(),
                OrderedNames = (order.OrderedNames ?? [])
                    .Where(static name => !string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
            })
            .ToList();
    }

    private static List<ManualSortFolderOrder> NormalizeManualSortFolders(IEnumerable<ManualSortFolderOrder>? orders)
    {
        return CloneManualSortFolders(orders)
            .GroupBy(static order => order.FolderPath, StringComparer.OrdinalIgnoreCase)
            .Select(static group => group.First())
            .OrderBy(static order => order.FolderPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void UpdateFilterPreferences(NameMatchMode filterMatchMode, NameMatchMode searchMatchMode, bool clearFilterOnFolderChange)
    {
        var changed = _userSettings.FilterMatchMode != filterMatchMode
            || _userSettings.SearchMatchMode != searchMatchMode
            || _userSettings.ClearFilterOnFolderChange != clearFilterOnFolderChange;
        if (!changed)
            return;

        _userSettings.FilterMatchMode = filterMatchMode;
        _userSettings.SearchMatchMode = searchMatchMode;
        _userSettings.ClearFilterOnFolderChange = clearFilterOnFolderChange;
        ApplyFilterPreferencesToAllTabs();
        SaveSettings();
    }

    private List<string> GetFilterHistorySnapshot()
    {
        if (_rightPaneTab?.FileList.FilterHistory.Count > 0)
            return _rightPaneTab.FileList.FilterHistory.ToList();

        var source = Tabs.Select(static tab => tab.FileList)
            .FirstOrDefault(static fileList => fileList.FilterHistory.Count > 0)
            ?? CurrentPaneFileList;

        return source?.FilterHistory.ToList() ?? (_userSettings.FilterHistory ?? []);
    }

    private void RefreshCurrentPaneState()
    {
        var currentPaneTab = CurrentPaneTab;
        var path = currentPaneTab?.CurrentPath ?? string.Empty;
        AddressBarText = path;
        StatusText = currentPaneTab?.FileList.StatusText ?? "Ready";
        UpdateBreadcrumbs(path);
        UpdatePreview();
        RaiseCurrentPaneStateProperties();
        
        if (!string.IsNullOrEmpty(path))
        {
            SyncFolderTreeToPath(path);
        }
    }

    public event EventHandler<FolderTreeNodeViewModel>? ScrollToSelectedRequested;
    public event EventHandler<BookmarkItem>? ScrollToSelectedBookmarkRequested;

    private int _folderTreeSyncVersion;

    public void AddBookmarkFromPath(string path, BookmarkItem? target,
        BookmarkDropPlacement placement = BookmarkDropPlacement.Root)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var isDirectory = _fileSystemService.DirectoryExists(path);
        var isFile = !isDirectory && _fileSystemService.FileExists(path);
        if (!isDirectory && !isFile) return;

        var newItem = new BookmarkItem
        {
            Name = GetDisplayName(path),
            Path = path,
            TargetIsFile = isFile
        };

        switch (placement)
        {
            case BookmarkDropPlacement.Into when target is { IsFolder: true }:
                if (target.Children.Any(b => string.Equals(b.Path, path, StringComparison.OrdinalIgnoreCase)))
                    return;
                target.Children.Add(newItem);
                target.IsExpanded = true;
                break;

            case BookmarkDropPlacement.Before when target != null:
            case BookmarkDropPlacement.After when target != null:
            {
                var offset = placement == BookmarkDropPlacement.Before ? 0 : 1;
                var parent = FindParent(Bookmarks, target);
                if (parent != null)
                {
                    if (parent.Children.Any(b => string.Equals(b.Path, path, StringComparison.OrdinalIgnoreCase)))
                        return;
                    var index = parent.Children.IndexOf(target);
                    parent.Children.Insert(index + offset, newItem);
                }
                else
                {
                    if (Bookmarks.Any(b => string.Equals(b.Path, path, StringComparison.OrdinalIgnoreCase)))
                        return;
                    var index = Bookmarks.IndexOf(target);
                    if (index >= 0)
                        Bookmarks.Insert(index + offset, newItem);
                    else
                        Bookmarks.Add(newItem);
                }
                break;
            }

            default:
                if (Bookmarks.Any(b => string.Equals(b.Path, path, StringComparison.OrdinalIgnoreCase)))
                    return;
                Bookmarks.Add(newItem);
                break;
        }

        SelectedBookmark = newItem;
        SaveBookmarks();
        ScrollToSelectedBookmarkRequested?.Invoke(this, newItem);
    }

    private void SyncFolderTreeToPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return;

        var syncVersion = Interlocked.Increment(ref _folderTreeSyncVersion);
        _ = SyncFolderTreeToPathAsync(path, syncVersion);
    }

    private void DeselectRecursive(FolderTreeNodeViewModel node)
    {
        node.IsSelected = false;
        foreach (var child in node.Children)
        {
            DeselectRecursive(child);
        }
    }

    // The original's FolderPanel.AutoCollapse default: browsing closes every branch
    // that does not lead to the new folder.
    private static void CollapseOutsidePath(FolderTreeNodeViewModel node, string targetPath)
    {
        var onPath = IsSameOrChildPath(node.FullPath, targetPath);
        if (!onPath && node.IsExpanded)
            node.IsExpanded = false;

        foreach (var child in node.Children)
        {
            CollapseOutsidePath(child, onPath ? targetPath : string.Empty);
        }
    }

    private async Task SyncFolderTreeToPathAsync(string path, int syncVersion)
    {
        try
        {
            foreach (var rootNode in FolderTreeRoots)
            {
                DeselectRecursive(rootNode);
                CollapseOutsidePath(rootNode, path);
            }

            var root = Path.GetPathRoot(path);
            if (string.IsNullOrEmpty(root))
                return;

            var driveNode = FolderTreeRoots.FirstOrDefault(n => string.Equals(n.FullPath, root, StringComparison.OrdinalIgnoreCase));
            if (driveNode == null)
                return;

            await ExpandToPathAsync(driveNode, path, syncVersion).ConfigureAwait(true);
        }
        catch
        {
            // Folder-tree sync is best effort and should never crash navigation.
        }
    }

    private async Task ExpandToPathAsync(FolderTreeNodeViewModel node, string targetPath, int syncVersion)
    {
        if (syncVersion != _folderTreeSyncVersion)
            return;

        if (string.Equals(node.FullPath.TrimEnd('\\'), targetPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            node.IsSelected = true;
            node.IsExpanded = true;
            ScrollToSelectedRequested?.Invoke(this, node);
            return;
        }

        if (!IsSameOrChildPath(node.FullPath, targetPath))
            return;

        if (!node.IsExpanded)
            node.IsExpanded = true;

        await node.LoadChildrenAsync().ConfigureAwait(true);
        if (syncVersion != _folderTreeSyncVersion)
            return;

        var nextPart = targetPath[node.FullPath.Length..].TrimStart('\\');
        var slashIndex = nextPart.IndexOf('\\');
        var currentPart = slashIndex == -1 ? nextPart : nextPart[..slashIndex];
        var nextPath = Path.Combine(node.FullPath, currentPart);

        var child = node.Children
            .ToList()
            .FirstOrDefault(c => string.Equals(c.FullPath.TrimEnd('\\'), nextPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

        if (child != null)
            await ExpandToPathAsync(child, targetPath, syncVersion).ConfigureAwait(true);
    }

    private static string GetAppDataPath(string filename)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "CubicAIExplorer", filename);
    }

    private string GetDisplayName(string path) => _fileSystemService.GetDisplayName(path);

    private void OnExternalBookmarksChanged(object? sender, List<BookmarkItem> bookmarks)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            Bookmarks.Clear();
            foreach (var bookmark in bookmarks)
                Bookmarks.Add(bookmark);
            ValidateBookmarkTargets();
        });
    }

    /// <summary>
    /// Marks bookmarks whose target no longer exists so they render ghosted,
    /// like the original CubicExplorer. Existence checks run off the UI thread
    /// because targets may live on slow network shares.
    /// </summary>
    private void ValidateBookmarkTargets()
    {
        static void Collect(IEnumerable<BookmarkItem> items, List<BookmarkItem> into)
        {
            foreach (var item in items)
            {
                if (!item.IsFolder && !string.IsNullOrWhiteSpace(item.Path))
                    into.Add(item);
                Collect(item.Children, into);
            }
        }

        var candidates = new List<BookmarkItem>();
        Collect(Bookmarks, candidates);
        if (candidates.Count == 0)
            return;

        _ = Task.Run(() =>
        {
            var results = candidates
                .Select(item =>
                {
                    var isDirectory = _fileSystemService.DirectoryExists(item.Path);
                    var isFile = !isDirectory && _fileSystemService.FileExists(item.Path);
                    return (item, missing: !isDirectory && !isFile, targetIsFile: isFile);
                })
                .ToList();

            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                foreach (var (item, missing, targetIsFile) in results)
                {
                    item.IsMissing = missing;
                    item.TargetIsFile = targetIsFile;
                }
            });
        });
    }

    private void LoadBookmarks()
    {
        if (_bookmarkService == null)
        {
            // Fallback for tests or if service is unavailable
            TryAddBookmark(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), save: false);
            TryAddBookmark(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), save: false);
            TryAddBookmark(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads"), save: false);
            return;
        }

        var bookmarks = _bookmarkService.Load();
        if (bookmarks.Count > 0)
        {
            Bookmarks.Clear();
            foreach (var bookmark in bookmarks)
                Bookmarks.Add(bookmark);
            ValidateBookmarkTargets();
        }
        else
        {
            TryAddBookmark(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), save: false);
            TryAddBookmark(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), save: false);
            TryAddBookmark(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads"), save: false);
            SaveBookmarks();
        }
    }

    /// <summary>
    /// Merges an imported bookmark into <paramref name="target"/> instead of
    /// blindly appending, so re-importing the same export does not duplicate
    /// folder categories. Folders merge by Name (case-insensitive) with their
    /// children merged recursively; leaf bookmarks dedupe by Path.
    /// </summary>
    private static void MergeImportedBookmark(BookmarkItem imported, ObservableCollection<BookmarkItem> target)
    {
        if (imported.IsFolder)
        {
            var existing = target.FirstOrDefault(b => b.IsFolder
                && string.Equals(b.Name, imported.Name, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                foreach (var child in imported.Children.ToList())
                    MergeImportedBookmark(child, existing.Children);
                return;
            }

            target.Add(imported);
            return;
        }

        if (target.Any(b => !b.IsFolder
            && string.Equals(b.Path, imported.Path, StringComparison.OrdinalIgnoreCase)))
            return;

        target.Add(imported);
    }

    // The drive letters as of the last time the drives were read (see GetDriveRoots).
    private string[] _knownDriveRoots = [];
    private bool _isRefreshingDrives;
    private bool _driveRefreshPending;

    private void LoadDrives()
    {
        _knownDriveRoots = _fileSystemService.GetDriveRoots().ToArray();
        ApplyDrives(_fileSystemService.GetDrives());
    }

    // Makes the drive bar and the tree's roots match the drives, leaving the ones that stay
    // alone: their nodes keep what is expanded and selected below them. Returns the roots
    // that are new.
    private List<string> ApplyDrives(IReadOnlyList<FileSystemItem> drives)
    {
        var wanted = drives.Select(static drive => drive.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = Drives.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(Drives[i].FullPath))
                Drives.RemoveAt(i);
        }

        for (var i = FolderTreeRoots.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(FolderTreeRoots[i].FullPath))
            {
                FolderTreeRoots[i].StopExpanderChecks();
                FolderTreeRoots.RemoveAt(i);
            }
        }

        var added = new List<string>();
        for (var i = 0; i < drives.Count; i++)
        {
            var drive = drives[i];

            var barIndex = IndexOfPath(Drives, static item => item.FullPath, drive.FullPath);
            if (barIndex < 0)
                Drives.Insert(i, drive);
            else
            {
                if (barIndex != i)
                    Drives.Move(barIndex, i);
                // A new label or size (another disc in the same drive).
                if (!string.Equals(Drives[i].Name, drive.Name, StringComparison.Ordinal))
                    Drives[i] = drive;
            }

            var treeIndex = IndexOfPath(FolderTreeRoots, static node => node.FullPath, drive.FullPath);
            if (treeIndex < 0)
            {
                FolderTreeRoots.Insert(i, FolderTreeNodeViewModel.CreateDriveNode(
                    _fileSystemService, drive.Name, drive.FullPath,
                    () => _userSettings.ShowHiddenFiles));
                added.Add(drive.FullPath);
            }
            else
            {
                if (treeIndex != i)
                    FolderTreeRoots.Move(treeIndex, i);
                if (!string.Equals(FolderTreeRoots[i].Name, drive.Name, StringComparison.Ordinal))
                    FolderTreeRoots[i].Name = drive.Name;
            }
        }

        return added;
    }

    private static int IndexOfPath<T>(IList<T> items, Func<T, string> getPath, string path)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (string.Equals(getPath(items[i]), path, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Brings the drive bar and the tree roots up to date after a drive was plugged in,
    /// removed, mapped or disconnected. The drives are asked on a worker thread (a mapped
    /// drive that does not answer takes seconds); requests arriving meanwhile are folded
    /// into one more pass.
    /// </summary>
    public async Task RefreshDrivesAsync()
    {
        if (_isRefreshingDrives)
        {
            _driveRefreshPending = true;
            return;
        }

        _isRefreshingDrives = true;
        try
        {
            do
            {
                _driveRefreshPending = false;
                var roots = _fileSystemService.GetDriveRoots().ToArray();
                var drives = await Task.Run(_fileSystemService.GetDrives);
                var added = ApplyDrives(drives);
                _knownDriveRoots = roots;

                // The folder shown is on a drive that just came (back): the tree can follow it again.
                var currentPath = CurrentPanePath;
                if (!string.IsNullOrEmpty(currentPath) && added.Any(root => IsSameOrChildPath(root, currentPath)))
                    SyncFolderTreeToPath(currentPath);
            }
            while (_driveRefreshPending);
        }
        catch (IOException)
        {
            // A drive went away while it was being asked; the next change or activation tries again.
        }
        catch (UnauthorizedAccessException)
        {
        }
        finally
        {
            _isRefreshingDrives = false;
        }
    }

    /// <summary>
    /// For drive changes Windows does not announce (a network drive mapped or disconnected
    /// from Explorer or a script): compares the drive letters in use with the ones last
    /// seen - no drive is touched - and refreshes only when they differ.
    /// </summary>
    public Task RefreshDrivesIfLettersChangedAsync()
    {
        var roots = _fileSystemService.GetDriveRoots();
        return roots.SequenceEqual(_knownDriveRoots, StringComparer.OrdinalIgnoreCase)
            ? Task.CompletedTask
            : RefreshDrivesAsync();
    }

    [RelayCommand]
    private void NavigateToDrive(FileSystemItem? drive)
    {
        if (drive != null)
        {
            NavigateCurrentPaneToPath(drive.FullPath);
        }
    }

    [RelayCommand]
    private void NewTab()
    {
        // Navigate to startup folder or user profile
        var startupFolder = _userSettings.StartupFolder;
        var defaultPath = !string.IsNullOrWhiteSpace(startupFolder)
            && _fileSystemService.DirectoryExists(startupFolder)
            ? startupFolder
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        CreateTab(defaultPath, null, activate: true);
    }

    [RelayCommand]
    private void CloseTab(TabViewModel? tab)
    {
        if (tab == null) return;
        var index = Tabs.IndexOf(tab);
        RemoveTab(tab, trackForUndo: true);

        if (Tabs.Count == 0)
        {
            NewTab();
        }
        else if (ActiveTab == tab)
        {
            ActiveTab = Tabs[Math.Min(index, Tabs.Count - 1)];
        }
    }

    [RelayCommand]
    private void NavigateToAddress()
    {
        var targetTab = CurrentPaneTab;
        if (targetTab == null || string.IsNullOrWhiteSpace(AddressBarText)) return;
        var resolvedPath = _fileSystemService.ResolveDirectoryPath(AddressBarText);
        if (!string.IsNullOrWhiteSpace(resolvedPath))
        {
            NavigateTabToPath(targetTab, resolvedPath);
        }
    }

    [RelayCommand]
    private void NavigateUp()
    {
        var targetTab = CurrentPaneTab;
        if (targetTab == null) return;
        var parent = _fileSystemService.GetParentPath(targetTab.CurrentPath);
        if (parent != targetTab.CurrentPath)
        {
            NavigateTabToPath(targetTab, parent);
        }
    }

    [RelayCommand]
    private void GoBack()
    {
        ExecuteOnCurrentPaneTab(GoBackOnTab);
    }

    [RelayCommand]
    private void GoForward()
    {
        ExecuteOnCurrentPaneTab(GoForwardOnTab);
    }

    [RelayCommand]
    private void Copy()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.CopyCommand);
    }

    [RelayCommand]
    private void Cut()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.CutCommand);
    }

    [RelayCommand]
    private void Paste()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.PasteCommand);
    }

    [RelayCommand]
    private void OpenSelectedItem()
    {
        ExecuteOnCurrentPaneFileList(fileList =>
        {
            if (fileList.SelectedItem is { } item)
                fileList.OpenItemCommand.Execute(item);
        });
    }

    [RelayCommand]
    private void Delete()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.DeleteCommand);
    }

    [RelayCommand]
    private void PermanentDelete()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.PermanentDeleteCommand);
    }

    [RelayCommand]
    private void Refresh()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.RefreshCommand);
    }

    [RelayCommand]
    private void NewFolder()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.NewFolderCommand);
    }

    [RelayCommand]
    private void NewFile()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.NewFileCommand);
    }

    [RelayCommand]
    private void Rename()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.RenameCommand);
    }

    [RelayCommand]
    private void SelectAll()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.SelectAllCommand);
    }

    [RelayCommand]
    private void ShowProperties()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.ShowPropertiesCommand);
    }

    [RelayCommand]
    private void OpenInExplorer()
    {
        var fileList = CurrentPaneFileList;

        // A single selected zip is opened in Explorer, not merely selected in its folder.
        if (fileList != null && fileList.SelectedItems.Count <= 1)
        {
            var selected = fileList.SelectedItems.FirstOrDefault() ?? fileList.SelectedItem;
            if (FileListViewModel.IsZipItem(selected))
            {
                _fileSystemService.OpenZipInExplorer(selected!.FullPath);
                return;
            }
        }

        if (fileList?.SelectedItems.Count > 0)
        {
            _fileSystemService.RevealInExplorer(fileList.SelectedItems.Select(static item => item.FullPath));
            return;
        }

        if (fileList?.SelectedItems.Count == 0 && fileList?.SelectedItem is { } selectedItem)
        {
            _fileSystemService.RevealInExplorer(selectedItem.FullPath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(CurrentPanePath))
            _fileSystemService.OpenInDefaultApp(CurrentPanePath);
    }

    [RelayCommand]
    private void OpenInNewWindow()
    {
        var targetPath = GetOpenInNewWindowTargetPath();
        if (string.IsNullOrWhiteSpace(targetPath))
            return;

        try
        {
            _fileSystemService.ExecuteShellVerb(targetPath, "opennewwindow");
            StatusText = $"Opened {_fileSystemService.GetDisplayName(targetPath)} in a new window.";
        }
        catch (Exception ex)
        {
            StatusText = $"Open in new window failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RunAsAdministrator()
    {
        var selectedItem = GetSingleSelectedShellItem();
        if (selectedItem == null)
            return;

        try
        {
            _fileSystemService.ExecuteShellVerb(selectedItem.FullPath, "runas");
            StatusText = $"Requested administrator launch for {selectedItem.Name}.";
        }
        catch (Exception ex)
        {
            StatusText = $"Run as administrator failed: {ex.Message}";
        }
    }

    private bool CanUndoCloseTab() => HasRecentlyClosedTabs;

    [RelayCommand(CanExecute = nameof(CanUndoCloseTab))]
    private void UndoCloseTab()
    {
        if (_recentlyClosedTabs.Count == 0)
            return;

        var state = _recentlyClosedTabs[^1];
        _recentlyClosedTabs.RemoveAt(_recentlyClosedTabs.Count - 1);
        RaiseRecentlyClosedTabsChanged();

        if (!_fileSystemService.DirectoryExists(state.Tab.Path))
        {
            StatusText = $"Undo close tab skipped: {state.Tab.Path} is no longer available.";
            return;
        }

        var restoredTab = CreateTab(state.Tab.Path, CloneTabItem(state.Tab), activate: true, insertIndex: state.Index);
        ActiveTab = restoredTab;
        StatusText = $"Restored tab: {restoredTab.Title}";
    }

    [RelayCommand]
    private void RunExternalTool(ExternalTool? tool)
    {
        if (!CanRunExternalTool(tool))
            return;

        var selectedFilePath = GetSingleSelectedFilePath();
        if (string.IsNullOrWhiteSpace(selectedFilePath) || tool == null)
            return;

        var arguments = BuildExternalToolArguments(tool.Arguments, selectedFilePath);
        var workingDirectory = Path.GetDirectoryName(selectedFilePath);

        try
        {
            _fileSystemService.LaunchExternalTool(tool.ToolPath, arguments, workingDirectory);
            StatusText = $"Launched {tool.Name} for {Path.GetFileName(selectedFilePath)}.";
        }
        catch (Exception ex)
        {
            StatusText = $"External tool failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void SearchInFolder()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.SearchInFolderCommand);
    }

    [RelayCommand]
    private void ExecuteSearch()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.ExecuteSearchCommand);
    }

    [RelayCommand]
    private void CloseSearch()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.CloseSearchCommand);
    }

    [RelayCommand]
    private void ClearSearchResults()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.ClearSearchResultsCommand);
    }

    [RelayCommand]
    private void AddCurrentSearch()
    {
        var fileList = CurrentPaneFileList;
        if (fileList == null || string.IsNullOrWhiteSpace(CurrentPanePath))
            return;

        if (!FileListViewModel.TryParseSizeRange(
                fileList.SearchMinSizeText,
                fileList.SearchMaxSizeText,
                out var minSize,
                out var maxSize,
                out _))
        {
            return;
        }

        if (!FileListViewModel.TryNormalizeDateRange(
                fileList.SearchMinDate,
                fileList.SearchMaxDate,
                out var minDate,
                out var maxDate,
                out _))
        {
            return;
        }

        var searchTerm = fileList.SearchText.Trim();
        var contentSearchTerm = fileList.ContentSearchText.Trim();
        var includeContent = fileList.IncludeContentSearch && !string.IsNullOrWhiteSpace(contentSearchTerm);
        
        if (string.IsNullOrWhiteSpace(searchTerm)
            && !includeContent
            && !fileList.SearchIncludeHidden
            && !fileList.SearchIncludeSystem
            && !fileList.SearchReadOnlyOnly
            && !fileList.SearchArchiveOnly
            && string.IsNullOrWhiteSpace(fileList.SearchMinSizeText)
            && string.IsNullOrWhiteSpace(fileList.SearchMaxSizeText)
            && !fileList.SearchMinDate.HasValue
            && !fileList.SearchMaxDate.HasValue)
        {
            return;
        }

        var criteria = new List<string>();
        if (!string.IsNullOrWhiteSpace(searchTerm))
            criteria.Add(searchTerm);
        if (includeContent)
            criteria.Add($"text:{contentSearchTerm}");

        if (fileList.SearchIncludeHidden) criteria.Add("hidden");
        if (fileList.SearchIncludeSystem) criteria.Add("system");
        if (fileList.SearchReadOnlyOnly) criteria.Add("read-only");
        if (fileList.SearchArchiveOnly) criteria.Add("archive");
        if (!string.IsNullOrWhiteSpace(fileList.SearchMinSizeText)) criteria.Add($">={fileList.SearchMinSizeText}");
        if (!string.IsNullOrWhiteSpace(fileList.SearchMaxSizeText)) criteria.Add($"<={fileList.SearchMaxSizeText}");
        if (fileList.SearchMinDate.HasValue) criteria.Add($"from:{fileList.SearchMinDate.Value:yyyy-MM-dd}");
        if (fileList.SearchMaxDate.HasValue) criteria.Add($"to:{fileList.SearchMaxDate.Value:yyyy-MM-dd}");

        var criteriaText = criteria.Count > 0 ? string.Join(" | ", criteria) : "Advanced Filter";
        var name = $"{GetDisplayName(CurrentPanePath)}: {criteriaText}";

        var existing = SavedSearches.FirstOrDefault(saved =>
            string.Equals(saved.SearchPath, CurrentPanePath, StringComparison.OrdinalIgnoreCase)
            && string.Equals(saved.SearchTerm, searchTerm, StringComparison.OrdinalIgnoreCase)
            && saved.MatchMode == fileList.SearchMatchMode
            && saved.IncludeContent == includeContent
            && string.Equals(saved.ContentSearchTerm, contentSearchTerm, StringComparison.OrdinalIgnoreCase)
            && saved.IncludeHidden == fileList.SearchIncludeHidden
            && saved.IncludeSystem == fileList.SearchIncludeSystem
            && saved.ReadOnlyOnly == fileList.SearchReadOnlyOnly
            && saved.ArchiveOnly == fileList.SearchArchiveOnly
            && saved.MinSize == minSize
            && saved.MaxSize == maxSize
            && saved.MinDate == minDate
            && saved.MaxDate == maxDate);
        if (existing != null)
        {
            SelectedSavedSearch = existing;
            return;
        }

        var item = new SavedSearchItem
        {
            Name = name,
            SearchPath = CurrentPanePath,
            SearchTerm = searchTerm,
            MatchMode = fileList.SearchMatchMode,
            IncludeContent = includeContent,
            ContentSearchTerm = contentSearchTerm,
            IncludeHidden = fileList.SearchIncludeHidden,
            IncludeSystem = fileList.SearchIncludeSystem,
            ReadOnlyOnly = fileList.SearchReadOnlyOnly,
            ArchiveOnly = fileList.SearchArchiveOnly,
            MinSize = minSize,
            MaxSize = maxSize,
            MinDate = minDate,
            MaxDate = maxDate
        };
        SavedSearches.Insert(0, item);
        SelectedSavedSearch = item;
        SaveSavedSearches();
    }

    [RelayCommand]
    private void RemoveSavedSearch(SavedSearchItem? savedSearch)
    {
        if (savedSearch == null)
            return;

        SavedSearches.Remove(savedSearch);
        if (SelectedSavedSearch == savedSearch)
            SelectedSavedSearch = null;
        SaveSavedSearches();
    }

    public void AddDropStackPaths(IEnumerable<string> paths)
    {
        var added = 0;

        foreach (var path in paths
                     .Where(static path => !string.IsNullOrWhiteSpace(path))
                     .Select(static path => path.Trim())
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var isDirectory = _fileSystemService.DirectoryExists(path);
            var isFile = !isDirectory && _fileSystemService.FileExists(path);
            if (!isDirectory && !isFile)
                continue;

            if (DropStackItems.Any(item => string.Equals(item.FullPath, path, StringComparison.OrdinalIgnoreCase)))
                continue;

            DropStackItems.Add(new DropStackItem
            {
                FullPath = path,
                Name = Path.GetFileName(path.TrimEnd('\\')),
                ParentPath = Path.GetDirectoryName(path.TrimEnd('\\')) ?? path,
                IsDirectory = isDirectory
            });
            added++;
        }

        if (added <= 0)
            return;

        OnPropertyChanged(nameof(HasDropStackItems));
        OnPropertyChanged(nameof(DropStackItemCount));
        StatusText = added == 1
            ? "Added 1 item to the Drop Stack."
            : $"Added {added} items to the Drop Stack.";
    }

    [RelayCommand]
    private void RemoveDropStackItem(DropStackItem? item)
    {
        if (item == null)
            return;

        if (!DropStackItems.Remove(item))
            return;

        if (SelectedDropStackItem == item)
            SelectedDropStackItem = null;

        OnPropertyChanged(nameof(HasDropStackItems));
        OnPropertyChanged(nameof(DropStackItemCount));
        StatusText = $"Removed {item.Name} from the Drop Stack.";
    }

    [RelayCommand]
    private void DeleteSelectedDropStackItem()
    {
        RemoveDropStackItem(SelectedDropStackItem);
    }

    [RelayCommand]
    private void ClearDropStack()
    {
        if (DropStackItems.Count == 0)
            return;

        DropStackItems.Clear();
        SelectedDropStackItem = null;
        OnPropertyChanged(nameof(HasDropStackItems));
        OnPropertyChanged(nameof(DropStackItemCount));
        StatusText = "Cleared the Drop Stack.";
    }

    public async Task TransferDropStackAsync(string destinationPath, bool moveItems)
    {
        if (string.IsNullOrWhiteSpace(destinationPath) || DropStackItems.Count == 0)
            return;

        var sanitizedDestination = _fileSystemService.EnsureDirectoryExists(destinationPath);
        if (string.IsNullOrWhiteSpace(sanitizedDestination) || !_fileSystemService.DirectoryExists(sanitizedDestination))
        {
            StatusText = "Drop Stack destination is invalid.";
            return;
        }

        var sourcePaths = DropStackItems
            .Select(static item => item.FullPath)
            .Where(path => _fileSystemService.FileExists(path) || _fileSystemService.DirectoryExists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (sourcePaths.Length == 0)
        {
            StatusText = "Drop Stack is empty or the collected items no longer exist.";
            return;
        }

        try
        {
            var operationText = $"{(moveItems ? "Moving" : "Copying")} {sourcePaths.Length} Drop Stack item(s)";
            var transferResults = await _fileOperationQueueService.EnqueueAsync(
                operationText,
                context => moveItems
                    ? _fileSystemService.MoveFiles(sourcePaths, sanitizedDestination, FileTransferCollisionResolution.KeepBoth, context)
                    : _fileSystemService.CopyFiles(sourcePaths, sanitizedDestination, FileTransferCollisionResolution.KeepBoth, context));

            var successfulTransfers = transferResults
                .Where(static result => result.Status == FileTransferStatus.Success)
                .ToArray();

            if (moveItems && successfulTransfers.Length > 0)
            {
                var movedPaths = successfulTransfers
                    .Select(static result => result.SourcePath)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                for (var i = DropStackItems.Count - 1; i >= 0; i--)
                {
                    if (movedPaths.Contains(DropStackItems[i].FullPath))
                        DropStackItems.RemoveAt(i);
                }

                if (SelectedDropStackItem != null && movedPaths.Contains(SelectedDropStackItem.FullPath))
                    SelectedDropStackItem = null;

                OnPropertyChanged(nameof(HasDropStackItems));
                OnPropertyChanged(nameof(DropStackItemCount));
            }

            var refreshedDirectories = successfulTransfers
                .Select(static result => Path.GetDirectoryName(result.SourcePath))
                .Append(sanitizedDestination)
                .Where(static path => !string.IsNullOrWhiteSpace(path))
                .Cast<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            RefreshOpenPanesForDirectories(refreshedDirectories);
            RefreshFolderTreeFolders(refreshedDirectories);

            StatusText = BuildDropStackTransferSummary(moveItems, transferResults);
        }
        catch (OperationCanceledException)
        {
            StatusText = $"Drop Stack {(moveItems ? "move" : "copy")} canceled.";
            throw;
        }
        catch (Exception ex)
        {
            StatusText = $"Drop Stack {(moveItems ? "move" : "copy")} failed: {ex.Message}";
            throw;
        }
    }

    private static string BuildDropStackTransferSummary(bool moveItems, IReadOnlyList<FileTransferResult> transferResults)
    {
        var successCount = transferResults.Count(static result => result.Status == FileTransferStatus.Success);
        var skippedCount = transferResults.Count(static result => result.Status == FileTransferStatus.Skipped);
        var failedCount = transferResults.Count(static result => result.Status == FileTransferStatus.Failed);

        var parts = new List<string>();
        if (successCount > 0)
            parts.Add($"{(moveItems ? "Moved" : "Copied")} {successCount} item(s)");
        if (skippedCount > 0)
            parts.Add($"Skipped {skippedCount}");
        if (failedCount > 0)
            parts.Add($"Failed {failedCount}");
        var canceledCount = transferResults.Count(static result => result.Status == FileTransferStatus.Canceled);
        if (canceledCount > 0)
            parts.Add($"Canceled, {canceledCount} item(s) not done");

        return parts.Count == 0
            ? $"Drop Stack {(moveItems ? "move" : "copy")} completed with no changes."
            : $"Drop Stack: {string.Join(" | ", parts)}";
    }

    [RelayCommand]
    private void RenameSavedSearch(SavedSearchItem? savedSearch)
    {
        if (savedSearch == null)
            return;

        var dialog = new Views.RenameDialog(savedSearch.Name);
        if (dialog.ShowDialog() != true)
            return;

        RenameSavedSearch(savedSearch, dialog.EnteredName);
    }

    [RelayCommand]
    private async Task RunSavedSearch(SavedSearchItem? savedSearch)
    {
        if (savedSearch == null || string.IsNullOrWhiteSpace(savedSearch.SearchPath))
            return;
        if (string.IsNullOrWhiteSpace(savedSearch.SearchTerm)
            && (!savedSearch.IncludeContent || string.IsNullOrWhiteSpace(savedSearch.ContentSearchTerm))
            && !savedSearch.IncludeHidden
            && !savedSearch.IncludeSystem
            && !savedSearch.ReadOnlyOnly
            && !savedSearch.ArchiveOnly
            && !savedSearch.MinSize.HasValue
            && !savedSearch.MaxSize.HasValue
            && !savedSearch.MinDate.HasValue
            && !savedSearch.MaxDate.HasValue)
        {
            return;
        }
        if (!_fileSystemService.DirectoryExists(savedSearch.SearchPath))
            return;

        await NavigateCurrentPaneToPathAsync(savedSearch.SearchPath).ConfigureAwait(true);
        CurrentPaneFileList?.ApplySavedSearch(
            savedSearch.SearchPath,
            savedSearch.SearchTerm,
            savedSearch.MatchMode,
            savedSearch.IncludeContent,
            savedSearch.ContentSearchTerm,
            savedSearch.IncludeHidden,
            savedSearch.IncludeSystem,
            savedSearch.ReadOnlyOnly,
            savedSearch.ArchiveOnly,
            savedSearch.MinSize,
            savedSearch.MaxSize,
            savedSearch.MinDate,
            savedSearch.MaxDate);
    }

    [RelayCommand]
    private void Undo()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.UndoCommand);
    }

    [RelayCommand]
    private void Redo()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.RedoCommand);
    }

    [RelayCommand]
    private void ClearHistory()
    {
        ExecuteCurrentPaneFileListCommand(static fileList => fileList.ClearHistoryCommand);
    }

    [RelayCommand]
    private void ToggleQueueDetails()
    {
        if (!CanShowQueueDetails)
        {
            IsQueueDetailsVisible = false;
            return;
        }

        IsQueueDetailsVisible = !IsQueueDetailsVisible;
    }

    [RelayCommand]
    private void CancelFileOperationQueue()
    {
        if (_fileOperationQueueService.CanCancel)
            _fileOperationQueueService.CancelCurrent();
    }

    private void ExecuteOnCurrentPaneTab(Action<TabViewModel> action)
    {
        if (CurrentPaneTab is { } tab)
            action(tab);
    }

    private void ExecuteOnCurrentPaneFileList(Action<FileListViewModel> action)
    {
        if (CurrentPaneFileList is { } fileList)
            action(fileList);
    }

    private void ExecuteCurrentPaneFileListCommand(Func<FileListViewModel, ICommand> commandSelector)
    {
        ExecuteOnCurrentPaneFileList(fileList => ExecuteCommand(commandSelector(fileList)));
    }

    private static void ExecuteCommand(ICommand command, object? parameter = null)
    {
        if (command.CanExecute(parameter))
            command.Execute(parameter);
    }

    private FileSystemItem? GetSingleSelectedShellItem()
    {
        var fileList = CurrentPaneFileList;
        if (fileList == null)
            return null;

        if (fileList.SelectedItems.Count > 1)
            return null;

        if (fileList.SelectedItems.Count == 1)
            return fileList.SelectedItems[0];

        return fileList.SelectedItem;
    }

    private string? GetOpenInNewWindowTargetPath()
    {
        var selectedItem = GetSingleSelectedShellItem();
        if (selectedItem != null
            && selectedItem.ItemType is FileSystemItemType.Directory or FileSystemItemType.Drive)
        {
            return selectedItem.FullPath;
        }

        return !string.IsNullOrWhiteSpace(CurrentPanePath) && _fileSystemService.DirectoryExists(CurrentPanePath)
            ? CurrentPanePath
            : null;
    }

    private void RaiseCurrentPaneStateProperties()
    {
        OnPropertyChanged(nameof(CurrentPaneTab));
        OnPropertyChanged(nameof(CurrentPaneFileList));
        OnPropertyChanged(nameof(CurrentPanePath));
        OnPropertyChanged(nameof(IsLeftPaneActive));
        OnPropertyChanged(nameof(CurrentPaneLabel));
        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(LeftPaneStatusText));
        OnPropertyChanged(nameof(RightPaneStatusText));
        RaiseCurrentPaneCommandProperties();
    }

    private void RaiseCurrentPaneCommandProperties()
    {
        OnPropertyChanged(nameof(ActiveUndoDescription));
        OnPropertyChanged(nameof(ActiveRedoDescription));
    }

    private void RaisePaneStatusProperties(FileListViewModel fileList)
    {
        if (ActiveTab?.FileList == fileList)
            OnPropertyChanged(nameof(LeftPaneStatusText));
        if (_rightPaneTab?.FileList == fileList)
            OnPropertyChanged(nameof(RightPaneStatusText));
    }

    public void DuplicateTab(TabViewModel sourceTab)
    {
        if (sourceTab == null || string.IsNullOrWhiteSpace(sourceTab.CurrentPath))
            return;

        CreateTab(sourceTab.CurrentPath, sourceTab.ToPersistedItem(), activate: true);
    }

    private TabViewModel? FindOpenTab(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return null;

        var normalizedPath = rawPath.Trim();
        return Tabs.FirstOrDefault(tab =>
            !string.IsNullOrWhiteSpace(tab.CurrentPath)
            && string.Equals(tab.CurrentPath, normalizedPath, StringComparison.OrdinalIgnoreCase));
    }

    private bool ActivateOpenTab(string? rawPath)
    {
        var existingTab = FindOpenTab(rawPath);
        if (existingTab == null)
            return false;

        ActiveTab = existingTab;
        return true;
    }

    public void CloseTabsToLeft(TabViewModel keepTab)
    {
        var keepIndex = Tabs.IndexOf(keepTab);
        if (keepIndex <= 0)
            return;

        CloseTabSet(Tabs.Take(keepIndex).ToList(), keepTab);
    }

    public void CloseTabsToRight(TabViewModel keepTab)
    {
        var keepIndex = Tabs.IndexOf(keepTab);
        if (keepIndex < 0 || keepIndex >= Tabs.Count - 1)
            return;

        CloseTabSet(Tabs.Skip(keepIndex + 1).ToList(), keepTab);
    }

    public void CloseOtherTabs(TabViewModel keepTab)
    {
        CloseTabSet(Tabs.Where(t => t != keepTab).ToList(), keepTab);
    }

    private void CloseTabSet(IReadOnlyCollection<TabViewModel> tabsToClose, TabViewModel fallbackActiveTab)
    {
        if (tabsToClose.Count == 0)
            return;

        var activeTabWasClosed = ActiveTab != null && tabsToClose.Contains(ActiveTab);
        foreach (var tab in tabsToClose)
        {
            RemoveTab(tab, trackForUndo: true);
        }

        if (Tabs.Count == 0)
        {
            NewTab();
            return;
        }

        if (activeTabWasClosed || ActiveTab == null)
            ActiveTab = Tabs.Contains(fallbackActiveTab) ? fallbackActiveTab : Tabs[0];
    }

    public void NavigateToPath(string path)
    {
        var resolvedPath = _fileSystemService.ResolveDirectoryPath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath))
            return;

        if (ActiveTab == null) NewTab();
        NavigateTabToPath(ActiveTab!, resolvedPath);
    }

    public void OpenPathInNewTab(string path)
    {
        if (!string.IsNullOrWhiteSpace(path) && _fileSystemService.DirectoryExists(path))
        {
            if (!ActivateOpenTab(path))
                CreateTab(path, null, activate: true);
        }
    }

    public void NavigateCurrentPaneToPath(string path)
    {
        var resolvedPath = _fileSystemService.ResolveDirectoryPath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath))
            return;

        if (CurrentPaneTab == null)
        {
            if (ActiveTab == null)
                NewTab();
        }

        if (CurrentPaneTab != null)
            NavigateTabToPath(CurrentPaneTab, resolvedPath);
    }

    public async Task NavigateCurrentPaneToPathAsync(string path)
    {
        var resolvedPath = _fileSystemService.ResolveDirectoryPath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath))
            return;

        if (CurrentPaneTab == null && ActiveTab == null)
            NewTab();

        if (CurrentPaneTab != null)
            await NavigateTabToPathAsync(CurrentPaneTab, resolvedPath).ConfigureAwait(true);
    }

    public void ToggleTabLock(TabViewModel? tab)
    {
        if (tab == null)
            return;

        tab.SetLockState(!tab.IsLocked);
    }

    public void SetTabColor(TabViewModel? tab, string? color)
    {
        if (tab == null)
            return;

        tab.TabColor = NormalizeTabColor(color);
    }

    private void GoBackOnTab(TabViewModel tab)
    {
        var targetPath = tab.PeekBackPath();
        if (!string.IsNullOrWhiteSpace(targetPath) && TryOpenLockedNavigationInNewTab(tab, targetPath))
            return;

        ExecuteCommand(tab.GoBackCommand);
    }

    private void GoForwardOnTab(TabViewModel tab)
    {
        var targetPath = tab.PeekForwardPath();
        if (!string.IsNullOrWhiteSpace(targetPath) && TryOpenLockedNavigationInNewTab(tab, targetPath))
            return;

        ExecuteCommand(tab.GoForwardCommand);
    }

    /// <summary>History of the current pane for the Back / Forward drop-downs, nearest first.</summary>
    public IReadOnlyList<string> GetCurrentPaneHistory(bool forward)
        => CurrentPaneTab is { } tab ? (forward ? tab.ForwardHistory : tab.BackHistory) : [];

    /// <summary>Jumps <paramref name="steps"/> history entries in the current pane.</summary>
    public void GoHistoryOnCurrentPane(bool forward, int steps)
    {
        if (CurrentPaneTab is not { } tab)
            return;

        var history = forward ? tab.ForwardHistory : tab.BackHistory;
        if (steps < 1 || steps > history.Count)
            return;

        if (TryOpenLockedNavigationInNewTab(tab, history[steps - 1]))
            return;

        if (forward)
            tab.GoForwardBy(steps);
        else
            tab.GoBackBy(steps);
    }

    private void NavigateTabToPath(TabViewModel tab, string path)
    {
        var resolvedPath = _fileSystemService.ResolveDirectoryPath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath))
            return;

        if (TryOpenLockedNavigationInNewTab(tab, resolvedPath))
            return;

        tab.NavigateTo(resolvedPath);
    }

    private async Task NavigateTabToPathAsync(TabViewModel tab, string path)
    {
        var resolvedPath = _fileSystemService.ResolveDirectoryPath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath))
            return;

        if (TryOpenLockedNavigationInNewTab(tab, resolvedPath))
            return;

        await tab.NavigateToAsync(resolvedPath).ConfigureAwait(true);
    }

    private bool TryOpenLockedNavigationInNewTab(TabViewModel tab, string destinationPath)
    {
        if (!tab.IsLocked || tab.AllowsPathWithinLock(destinationPath) || !Tabs.Contains(tab))
            return false;

        CreateTab(destinationPath, null, activate: true);
        return true;
    }

    private static string NormalizeTabColor(string? color)
    {
        var value = color?.Trim() ?? string.Empty;
        return string.Equals(value, "none", StringComparison.OrdinalIgnoreCase) ? string.Empty : value;
    }

    public async Task LoadBreadcrumbDropdownAsync(BreadcrumbSegment? segment)
    {
        if (segment == null || segment.IsLast)
            return;

        SetBreadcrumbDropdownPlaceholder(segment, "Loading...");

        IReadOnlyList<FileSystemItem> subDirectories;
        try
        {
            subDirectories = await Task.Run(() => _fileSystemService.GetSubDirectories(segment.FullPath));
        }
        catch
        {
            SetBreadcrumbDropdownPlaceholder(segment, "Unable to load folders");
            return;
        }

        segment.DropdownItems.Clear();
        foreach (var directory in subDirectories
            .OrderBy(static item => item.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            segment.DropdownItems.Add(new BreadcrumbDropdownItem
            {
                DisplayName = GetDisplayName(directory.FullPath),
                FullPath = directory.FullPath
            });
        }

        if (segment.DropdownItems.Count == 0)
            SetBreadcrumbDropdownPlaceholder(segment, "No subfolders");
    }

    public void NavigateBreadcrumbDropdownItem(BreadcrumbDropdownItem? item)
    {
        if (item == null || !item.IsEnabled || string.IsNullOrWhiteSpace(item.FullPath))
            return;

        NavigateCurrentPaneToPath(item.FullPath);
    }

    partial void OnActiveTabChanged(TabViewModel? value)
    {
        RefreshCurrentPaneState();
        RefreshPaneIfStale(value);
    }

    partial void OnIsRightPaneActiveChanged(bool value)
    {
        if (value && (!IsDualPaneMode || _rightPaneTab == null))
        {
            IsRightPaneActive = false;
            return;
        }

        RefreshCurrentPaneState();
    }

    public void SelectTreeNode(FolderTreeNodeViewModel node)
    {
        NavigateCurrentPaneToPath(node.FullPath);
    }

    private void UpdateBreadcrumbs(string path)
    {
        BreadcrumbSegments.Clear();
        if (string.IsNullOrWhiteSpace(path)) return;

        var segments = new List<BreadcrumbSegment>();
        var current = path.TrimEnd('\\');

        while (!string.IsNullOrEmpty(current))
        {
            var name = GetDisplayName(current);

            segments.Add(new BreadcrumbSegment
            {
                DisplayName = name,
                FullPath = current.Length == 2 && current[1] == ':' ? current + "\\" : current
            });

            var parent = Path.GetDirectoryName(current);
            if (parent == current) break;
            current = parent ?? string.Empty;
        }

        segments.Reverse();
        for (var i = 0; i < segments.Count; i++)
        {
            var seg = segments[i];
            BreadcrumbSegments.Add(new BreadcrumbSegment
            {
                DisplayName = seg.DisplayName,
                FullPath = seg.FullPath,
                IsFirst = i == 0,
                IsLast = i == segments.Count - 1
            });
        }
    }

    private static void SetBreadcrumbDropdownPlaceholder(BreadcrumbSegment segment, string text)
    {
        segment.DropdownItems.Clear();
        segment.DropdownItems.Add(new BreadcrumbDropdownItem
        {
            DisplayName = text,
            IsEnabled = false
        });
    }

    private void AddToRecentFolders(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        // Remove if already present
        var existing = RecentFolders.FirstOrDefault(
            r => string.Equals(r.FullPath, path, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
            RecentFolders.Remove(existing);

        // Add to front
        RecentFolders.Insert(0, new RecentFolderItem
        {
            DisplayName = GetDisplayName(path),
            FullPath = path
        });

        // Trim excess
        while (RecentFolders.Count > MaxRecentFolders)
            RecentFolders.RemoveAt(RecentFolders.Count - 1);

        SaveRecentFolders();
    }

    [RelayCommand]
    private void AddBookmark()
    {
        if (ActiveTab == null || string.IsNullOrWhiteSpace(ActiveTab.CurrentPath)) return;
        TryAddBookmark(ActiveTab.CurrentPath);
    }

    [RelayCommand]
    private void AddBookmarkFolder(BookmarkItem? parent)
    {
        var newItem = new BookmarkItem
        {
            Name = "New Folder",
            IsFolder = true,
            IsExpanded = true
        };

        if (parent != null && parent.IsFolder)
        {
            parent.Children.Add(newItem);
            parent.IsExpanded = true;
        }
        else
        {
            Bookmarks.Add(newItem);
        }

        SelectedBookmark = newItem;
        SaveBookmarks();
    }

    [RelayCommand]
    private void RenameBookmark(BookmarkItem? bookmark)
    {
        if (bookmark == null) return;

        var dialog = new Views.RenameDialog(bookmark.Name);
        if (dialog.ShowDialog() == true)
        {
            bookmark.Name = dialog.EnteredName;
            SaveBookmarks();
        }
    }

    [RelayCommand]
    private void RemoveBookmark(BookmarkItem? bookmark)
    {
        if (bookmark == null) return;

        // Match the original CubicExplorer's SafeDeleteSelectedNodes: deleting a
        // category that still holds bookmarks is destructive, so confirm first.
        // Leaf bookmarks delete silently, as they did in the original.
        if (bookmark.Children.Count > 0
            && _dialogService.CanShowDialogs
            && !_dialogService.ShowConfirmation(
                $"Are you sure you want to delete '{bookmark.Name}' and its {bookmark.Children.Count} bookmark(s)?",
                "Confirm Delete"))
        {
            return;
        }

        // Remove from root or from parent children
        if (Bookmarks.Contains(bookmark))
        {
            Bookmarks.Remove(bookmark);
        }
        else
        {
            RemoveFromChildren(Bookmarks, bookmark);
        }

        if (SelectedBookmark == bookmark)
            SelectedBookmark = null;
        SaveBookmarks();
    }

    private bool RemoveFromChildren(IEnumerable<BookmarkItem> collection, BookmarkItem target)
    {
        foreach (var item in collection)
        {
            if (item.Children.Remove(target)) return true;
            if (RemoveFromChildren(item.Children, target)) return true;
        }
        return false;
    }

    public bool CanDropBookmark(BookmarkItem? source, BookmarkItem? target, BookmarkDropPlacement placement = BookmarkDropPlacement.None)
    {
        if (source == null)
            return false;

        return placement switch
        {
            BookmarkDropPlacement.Root => true,
            BookmarkDropPlacement.Into => target is { IsFolder: true } && target != source && !IsBookmarkDescendant(source, target),
            BookmarkDropPlacement.Before => target != null && target != source && !IsBookmarkDescendant(source, target),
            BookmarkDropPlacement.After => target != null && target != source && !IsBookmarkDescendant(source, target),
            _ => false
        };
    }

    public void UpdateBookmarkDragFeedback(BookmarkItem? source, BookmarkItem? target,
        BookmarkDropPlacement placement = BookmarkDropPlacement.None, bool isExternalDrop = false)
    {
        ClearBookmarkDropTargets();

        if (source == null && !isExternalDrop)
        {
            BookmarkDragFeedbackText = string.Empty;
            HasBookmarkDragFeedback = false;
            IsBookmarkDragFeedbackInvalid = false;
            IsBookmarkRootDropTarget = false;
            return;
        }

        var canDrop = isExternalDrop
            ? placement != BookmarkDropPlacement.None
            : CanDropBookmark(source, target, placement);
        HasBookmarkDragFeedback = true;
        IsBookmarkDragFeedbackInvalid = !canDrop;
        IsBookmarkRootDropTarget = canDrop && placement == BookmarkDropPlacement.Root;

        if (target != null)
        {
            target.IsDropTarget = canDrop;
            target.IsDropIntoTarget = canDrop && placement == BookmarkDropPlacement.Into;
            target.IsDropBeforeTarget = canDrop && placement == BookmarkDropPlacement.Before;
            target.IsDropAfterTarget = canDrop && placement == BookmarkDropPlacement.After;
        }

        BookmarkDragFeedbackText = canDrop
            ? BuildBookmarkDropHint(target, placement)
            : "Can't drop a bookmark onto itself or one of its children.";
    }

    public void ClearBookmarkDragFeedback()
    {
        ClearBookmarkDropTargets();
        BookmarkDragFeedbackText = string.Empty;
        HasBookmarkDragFeedback = false;
        IsBookmarkDragFeedbackInvalid = false;
        IsBookmarkRootDropTarget = false;
    }

    public void MoveBookmark(BookmarkItem source, BookmarkItem? target, BookmarkDropPlacement placement = BookmarkDropPlacement.None)
    {
        if (!CanDropBookmark(source, target, placement))
            return;

        // 1. Remove from current location
        if (Bookmarks.Contains(source))
        {
            Bookmarks.Remove(source);
        }
        else
        {
            RemoveFromChildren(Bookmarks, source);
        }

        // 2. Add to new location
        if (placement == BookmarkDropPlacement.Root)
        {
            Bookmarks.Add(source);
        }
        else if (placement == BookmarkDropPlacement.Into && target != null)
        {
            target.Children.Add(source);
            target.IsExpanded = true;
        }
        else if ((placement == BookmarkDropPlacement.Before || placement == BookmarkDropPlacement.After) && target != null)
        {
            var offset = placement == BookmarkDropPlacement.Before ? 0 : 1;
            var parent = FindParent(Bookmarks, target);
            if (parent != null)
            {
                var index = parent.Children.IndexOf(target);
                parent.Children.Insert(index + offset, source);
            }
            else
            {
                var index = Bookmarks.IndexOf(target);
                if (index >= 0)
                    Bookmarks.Insert(index + offset, source);
                else
                    Bookmarks.Add(source);
            }
        }

        SaveBookmarks();
    }

    private BookmarkItem? FindParent(IEnumerable<BookmarkItem> collection, BookmarkItem target)
    {
        foreach (var item in collection)
        {
            if (item.Children.Contains(target)) return item;
            var parent = FindParent(item.Children, target);
            if (parent != null) return parent;
        }
        return null;
    }

    private void ClearBookmarkDropTargets()
    {
        foreach (var bookmark in EnumerateBookmarks(Bookmarks))
        {
            bookmark.IsDropTarget = false;
            bookmark.IsDropIntoTarget = false;
            bookmark.IsDropBeforeTarget = false;
            bookmark.IsDropAfterTarget = false;
        }
    }

    private static IEnumerable<BookmarkItem> EnumerateBookmarks(IEnumerable<BookmarkItem> bookmarks)
    {
        foreach (var bookmark in bookmarks)
        {
            yield return bookmark;
            foreach (var child in EnumerateBookmarks(bookmark.Children))
                yield return child;
        }
    }

    private static bool IsBookmarkDescendant(BookmarkItem parent, BookmarkItem? potentialDescendant)
    {
        if (potentialDescendant == null)
            return false;

        foreach (var child in parent.Children)
        {
            if (child == potentialDescendant || IsBookmarkDescendant(child, potentialDescendant))
                return true;
        }

        return false;
    }

    private static string BuildBookmarkDropHint(BookmarkItem? target, BookmarkDropPlacement placement)
    {
        if (placement == BookmarkDropPlacement.Root || target == null)
            return "Release to move the bookmark to the top level.";

        return placement switch
        {
            BookmarkDropPlacement.Into => $"Release to move into '{target.Name}'.",
            BookmarkDropPlacement.Before => $"Release to move before '{target.Name}'.",
            _ => $"Release to move after '{target.Name}'."
        };
    }

    /// <summary>
    /// Selection-driven navigation: only folder targets navigate. Files are
    /// opened via <see cref="OpenBookmarkCommand"/> (double-click/Open) so a
    /// single click never launches a file.
    /// </summary>
    [RelayCommand]
    private void NavigateBookmark(BookmarkItem? bookmark)
    {
        if (bookmark == null) return;
        if (string.IsNullOrWhiteSpace(bookmark.Path)) return;

        // Only folder targets navigate; file targets are left to OpenBookmark so
        // a single click never launches a file (bookkeeping still runs).
        if (ResolveBookmarkTarget(bookmark) == BookmarkTargetKind.Directory)
            NavigateCurrentPaneToPath(bookmark.Path);
    }

    [RelayCommand]
    private void OpenBookmark(BookmarkItem? bookmark)
    {
        if (bookmark == null) return;
        if (string.IsNullOrWhiteSpace(bookmark.Path)) return;

        switch (ResolveBookmarkTarget(bookmark))
        {
            case BookmarkTargetKind.Directory:
                NavigateCurrentPaneToPath(bookmark.Path);
                break;
            case BookmarkTargetKind.File:
                _fileSystemService.OpenFile(bookmark.Path);
                break;
        }
    }

    private enum BookmarkTargetKind
    {
        Missing,
        Directory,
        File
    }

    /// <summary>
    /// Resolves a bookmark's target once and keeps the model's <see
    /// cref="BookmarkItem.IsMissing"/> and <see cref="BookmarkItem.TargetIsFile"/>
    /// flags in sync, so all four open/navigate commands share the same rules.
    /// </summary>
    private BookmarkTargetKind ResolveBookmarkTarget(BookmarkItem bookmark)
    {
        if (string.IsNullOrWhiteSpace(bookmark.Path))
            return BookmarkTargetKind.Missing;

        if (_fileSystemService.DirectoryExists(bookmark.Path))
        {
            bookmark.IsMissing = false;
            bookmark.TargetIsFile = false;
            return BookmarkTargetKind.Directory;
        }

        if (_fileSystemService.FileExists(bookmark.Path))
        {
            bookmark.IsMissing = false;
            bookmark.TargetIsFile = true;
            return BookmarkTargetKind.File;
        }

        bookmark.IsMissing = true;
        return BookmarkTargetKind.Missing;
    }

    [RelayCommand]
    private void OpenAllInTabs(BookmarkItem? category)
    {
        if (category == null) return;
        OpenAllRecursive(category);
    }

    private void OpenAllRecursive(BookmarkItem item)
    {
        if (!item.IsFolder && !string.IsNullOrWhiteSpace(item.Path))
        {
            OpenBookmarkInNewTab(item);
        }
        foreach (var child in item.Children)
        {
            OpenAllRecursive(child);
        }
    }

    [RelayCommand]
    private void AddSession(BookmarkItem? parent)
    {
        var sessionFolder = new BookmarkItem
        {
            Name = $"Session - {DateTime.Now:g}",
            IsFolder = true,
            IsExpanded = true
        };

        foreach (var tab in Tabs)
        {
            if (string.IsNullOrWhiteSpace(tab.CurrentPath)) continue;
            sessionFolder.Children.Add(new BookmarkItem
            {
                Name = tab.Title,
                Path = tab.CurrentPath,
                IsFolder = false
            });
        }

        if (parent != null && parent.IsFolder)
            parent.Children.Add(sessionFolder);
        else
            Bookmarks.Add(sessionFolder);

        SaveBookmarks();
    }

    [RelayCommand]
    private void ShowBookmarkProperties(BookmarkItem? bookmark)
    {
        if (bookmark == null || string.IsNullOrWhiteSpace(bookmark.Path))
            return;

        var sanitizedPath = PathSecurityHelper.SanitizePath(bookmark.Path);
        if (sanitizedPath == null)
            return;

        try
        {
            var isDirectory = _fileSystemService.DirectoryExists(sanitizedPath);
            var isFile = File.Exists(sanitizedPath);
            if (!isDirectory && !isFile)
                return;

            var itemType = isDirectory ? FileSystemItemType.Directory : FileSystemItemType.File;
            var item = new FileSystemItem
            {
                Name = bookmark.Name,
                FullPath = sanitizedPath,
                ItemType = itemType,
                Extension = Path.GetExtension(sanitizedPath),
                DateModified = isFile
                    ? File.GetLastWriteTime(sanitizedPath)
                    : Directory.GetLastWriteTime(sanitizedPath),
                DateCreated = isFile
                    ? File.GetCreationTime(sanitizedPath)
                    : Directory.GetCreationTime(sanitizedPath),
                Size = isFile ? new FileInfo(sanitizedPath).Length : 0,
                Attributes = File.GetAttributes(sanitizedPath),
                ShellTypeName = ShellFileInfoHelper.TryGetTypeName(sanitizedPath, itemType) ?? string.Empty
            };

            BookmarkPropertiesRequested?.Invoke(this, item);
        }
        catch
        {
            // Ignore transient filesystem races for bookmark metadata.
        }
    }

    [RelayCommand]
    private void RefreshBookmarks()
    {
        LoadBookmarks();
    }

    [RelayCommand]
    private void OpenBookmarkInNewTab(BookmarkItem? bookmark)
    {
        if (bookmark == null || string.IsNullOrWhiteSpace(bookmark.Path)) return;

        switch (ResolveBookmarkTarget(bookmark))
        {
            case BookmarkTargetKind.Directory:
                OpenPathInNewTab(bookmark.Path);
                break;
            case BookmarkTargetKind.File:
                _fileSystemService.OpenFile(bookmark.Path);
                break;
        }
    }

    [RelayCommand]
    private void OpenBookmarkInOtherPane(BookmarkItem? bookmark)
    {
        if (bookmark == null || string.IsNullOrWhiteSpace(bookmark.Path)) return;

        // Resolve the target before splitting the window: a dead bookmark must
        // not toggle dual-pane mode and then navigate nothing.
        switch (ResolveBookmarkTarget(bookmark))
        {
            case BookmarkTargetKind.Directory:
                if (!IsDualPaneMode) ToggleDualPane();
                if (IsRightPaneActive)
                    ActiveTab?.NavigateTo(bookmark.Path);
                else
                    _rightPaneTab?.NavigateTo(bookmark.Path);
                break;
            case BookmarkTargetKind.File:
                _fileSystemService.OpenFile(bookmark.Path);
                break;
        }
    }

    [RelayCommand]
    private void ImportBookmarks(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;

        try
        {
            var extension = Path.GetExtension(filePath).ToLowerInvariant();
            if (extension == ".xml")
            {
                ImportCubicExplorerXmlBookmarks(filePath);
            }
            else
            {
                var json = File.ReadAllText(filePath);
                var records = JsonSerializer.Deserialize<List<BookmarkService.BookmarkRecord>>(json);
                if (records != null)
                {
                    foreach (var record in records)
                        MergeImportedBookmark(BookmarkService.MapRecordToBookmark(record), Bookmarks);
                    SaveBookmarks();
                    ValidateBookmarkTargets();
                }
            }
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Failed to import bookmarks: {ex.Message}", "Import Error", System.Windows.MessageBoxImage.Error);
        }
    }

    private void ImportCubicExplorerXmlBookmarks(string filePath)
    {
        var doc = XDocument.Load(filePath);
        var root = doc.Root;
        if (root == null) return;

        var count = 0;

        void ProcessNode(XElement element, ObservableCollection<BookmarkItem> targetCollection)
        {
            foreach (var node in element.Elements())
            {
                var localName = node.Name.LocalName;
                var isItem = string.Equals(localName, "item", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(localName, "Bookmark", StringComparison.OrdinalIgnoreCase);
                var isCategory = string.Equals(localName, "category", StringComparison.OrdinalIgnoreCase);

                if (!isItem && !isCategory) continue;

                var name = node.Attribute("Name")?.Value 
                          ?? node.Attribute("name")?.Value 
                          ?? node.Attribute("Title")?.Value 
                          ?? "Untitled";

                var path = node.Attribute("Path")?.Value 
                          ?? node.Attribute("path")?.Value 
                          ?? node.Attribute("Location")?.Value 
                          ?? string.Empty;

                var newItem = new BookmarkItem
                {
                    Name = name,
                    Path = path,
                    // CubicExplorer XML distinguishes <category> containers
                    // from <item> bookmarks; only categories are folders.
                    IsFolder = isCategory || string.IsNullOrWhiteSpace(path)
                };

                targetCollection.Add(newItem);
                count++;

                // Recurse into children
                ProcessNode(node, newItem.Children);
            }
        }

        Bookmarks.Clear();
        ProcessNode(root, Bookmarks);

        if (count > 0)
        {
            SaveBookmarks();
            _dialogService.ShowMessage($"Imported {count} bookmarks hierarchically.", "Import Successful", System.Windows.MessageBoxImage.Information);
        }
    }    private bool TryAddBookmarkWithFeedback(string path, string? displayName = null, bool save = true, bool ignoreExistence = false)
    {
        if (!ignoreExistence && !_fileSystemService.DirectoryExists(path)) return false;
        if (Bookmarks.Any(b => string.Equals(b.Path, path, StringComparison.OrdinalIgnoreCase))) return true; // Already exists

        var name = string.IsNullOrWhiteSpace(displayName)
            ? GetDisplayName(path)
            : displayName;

        Bookmarks.Add(new BookmarkItem
        {
            Name = name,
            Path = path
        });

        if (save)
            SaveBookmarks();

        return true;
    }

    [RelayCommand]
    private void ExportBookmarks(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        try
        {
            var payload = Bookmarks
                .Select(BookmarkService.MapBookmarkToRecord)
                .ToList();

            File.WriteAllText(filePath, JsonSerializer.Serialize(payload, BookmarkService.JsonOptions));
            _dialogService.ShowMessage($"Exported {payload.Count} root bookmarks.", "Export Successful", System.Windows.MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessage($"Failed to export bookmarks: {ex.Message}", "Export Error", System.Windows.MessageBoxImage.Error);
        }
    }

    private void TryAddBookmark(string path, string? displayName = null, bool save = true)
    {
        if (!_fileSystemService.DirectoryExists(path)) return;
        if (Bookmarks.Any(b => string.Equals(b.Path, path, StringComparison.OrdinalIgnoreCase))) return;

        var name = string.IsNullOrWhiteSpace(displayName)
            ? GetDisplayName(path)
            : displayName;

        Bookmarks.Add(new BookmarkItem
        {
            Name = name,
            Path = path
        });

        if (save)
            SaveBookmarks();
    }

    private void SaveBookmarks()
    {
        if (_bookmarkService != null)
            _ = _bookmarkService.SaveAsync(Bookmarks);
    }

    public void SaveBookmarksPublic() => SaveBookmarks();

    public void Dispose()
    {
        _suppressRecentlyClosedTabTracking = true;
        _fileOperationQueueService.PropertyChanged -= OnFileOperationQueuePropertyChanged;

        if (_settingsService != null)
            _settingsService.SettingsChanged -= OnExternalSettingsChanged;

        if (_bookmarkService != null)
        {
            _bookmarkService.BookmarksChanged -= OnExternalBookmarksChanged;
            // Persist expansion state (the old app saved "isopen" at exit).
            _bookmarkService.Save(Bookmarks);
        }

        DropStackItems.CollectionChanged -= _dropStackCollectionChangedHandler;

        foreach (var tab in Tabs.ToArray())
            DetachTab(tab);

        Tabs.Clear();

        if (_rightPaneTab != null)
        {
            _rightPaneTab.Dispose();
            _rightPaneTab = null;
        }
    }

    private void RemoveTab(TabViewModel tab, bool trackForUndo)
    {
        var index = Tabs.IndexOf(tab);
        if (index < 0)
            return;

        if (trackForUndo)
            TrackClosedTab(tab, index);

        DetachTab(tab);
        Tabs.RemoveAt(index);
    }

    private void TrackClosedTab(TabViewModel tab, int index)
    {
        if (_suppressRecentlyClosedTabTracking || string.IsNullOrWhiteSpace(tab.CurrentPath))
            return;

        _recentlyClosedTabs.Add(new ClosedTabState(index, CloneTabItem(tab.ToPersistedItem())));
        if (_recentlyClosedTabs.Count > MaxRecentlyClosedTabs)
            _recentlyClosedTabs.RemoveAt(0);

        RaiseRecentlyClosedTabsChanged();
    }

    private void RaiseRecentlyClosedTabsChanged()
    {
        OnPropertyChanged(nameof(HasRecentlyClosedTabs));
        UndoCloseTabCommand.NotifyCanExecuteChanged();
    }

    private T SuppressRecentlyClosedTabTracking<T>(Func<T> action)
    {
        var previous = _suppressRecentlyClosedTabTracking;
        _suppressRecentlyClosedTabTracking = true;
        try
        {
            return action();
        }
        finally
        {
            _suppressRecentlyClosedTabTracking = previous;
        }
    }

    private void SuppressRecentlyClosedTabTracking(Action action)
    {
        SuppressRecentlyClosedTabTracking(() =>
        {
            action();
            return true;
        });
    }

    private sealed record ClosedTabState(int Index, TabItem Tab);
    private sealed class SavedSearchRecord
    {
        public string Name { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public string Term { get; set; } = string.Empty;
        public NameMatchMode MatchMode { get; set; } = NameMatchMode.Contains;
        public bool IncludeContent { get; set; }
        public string ContentTerm { get; set; } = string.Empty;
        public bool IncludeHidden { get; set; }
        public bool IncludeSystem { get; set; }
        public bool ReadOnlyOnly { get; set; }
        public bool ArchiveOnly { get; set; }
        public long? MinSize { get; set; }
        public long? MaxSize { get; set; }
        public DateTime? MinDate { get; set; }
        public DateTime? MaxDate { get; set; }
    }

    // --- Dual Pane ---

    [RelayCommand]
    private void ToggleDualPane()
    {
        IsDualPaneMode = !IsDualPaneMode;
        if (IsDualPaneMode && _rightPaneTab == null)
        {
            _rightPaneTab = new TabViewModel(_fileSystemService, _clipboardService, _fileOperationQueueService, _dialogService);
            AttachTab(_rightPaneTab);
            OnPropertyChanged(nameof(RightPaneTab));

            if (ActiveTab != null && !string.IsNullOrWhiteSpace(ActiveTab.CurrentPath))
                _rightPaneTab.NavigateTo(ActiveTab.CurrentPath);
        }
        else if (!IsDualPaneMode)
        {
            IsRightPaneActive = false;
        }

        if (IsDualPaneMode)
            RefreshPaneIfStale(_rightPaneTab);

        RefreshCurrentPaneState();
        DualPaneModeChanged?.Invoke(this, EventArgs.Empty);
    }

    // --- Preview ---

    [RelayCommand]
    private void TogglePreview()
    {
        IsPreviewVisible = !IsPreviewVisible;
        PreviewModeChanged?.Invoke(this, EventArgs.Empty);
        if (IsPreviewVisible)
            UpdatePreview();
    }

    [RelayCommand]
    private void OpenPreferences()
    {
        OpenPreferencesRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void OpenSplitFileTool()
    {
        SplitFileRequested?.Invoke(this, GetSingleSelectedFilePath());
    }

    [RelayCommand]
    private void OpenJoinFileTool()
    {
        JoinFileRequested?.Invoke(this, GetSingleSelectedFilePath(IsNumberedChunkPath));
    }

    [RelayCommand]
    private void OpenChecksumTool()
    {
        ChecksumRequested?.Invoke(this, GetSingleSelectedFilePath());
    }

    [RelayCommand]
    private void EmptyRecycleBin()
    {
        try
        {
            _fileSystemService.EmptyRecycleBin();
            StatusText = "Recycle Bin emptied.";
        }
        catch (Exception ex)
        {
            StatusText = $"Failed to empty Recycle Bin: {ex.Message}";
        }
    }

    public async Task<IReadOnlyList<string>> SplitFileAsync(string sourcePath, long chunkSizeBytes, string outputDirectory)
    {
        var sanitizedOutputDirectory = _fileSystemService.EnsureDirectoryExists(outputDirectory);
        if (string.IsNullOrWhiteSpace(sanitizedOutputDirectory))
            throw new InvalidOperationException("The output directory is invalid.");

        var sourceName = Path.GetFileName(sourcePath);
        try
        {
            var chunks = await _fileOperationQueueService.EnqueueAsync(
                $"Splitting {sourceName}",
                context => _fileSystemService.SplitFile(sourcePath, chunkSizeBytes, sanitizedOutputDirectory, context));
            StatusText = $"Split {sourceName} into {chunks.Count} chunk(s).";
            RefreshOpenPanesForDirectories([sanitizedOutputDirectory]);
            return chunks;
        }
        catch (OperationCanceledException)
        {
            StatusText = $"Canceled split for {sourceName}.";
            throw;
        }
    }

    public async Task<string> JoinFileAsync(string firstChunkPath, string outputPath)
    {
        var outputDirectory = Path.GetDirectoryName(outputPath);
        if (string.IsNullOrWhiteSpace(outputDirectory))
            throw new InvalidOperationException("The output path is invalid.");

        var sourceName = Path.GetFileName(firstChunkPath);
        try
        {
            var joinedFile = await _fileOperationQueueService.EnqueueAsync(
                $"Joining {sourceName}",
                context => _fileSystemService.JoinFile(firstChunkPath, outputPath, context));
            StatusText = $"Joined chunks into {Path.GetFileName(joinedFile)}.";
            RefreshOpenPanesForDirectories([outputDirectory]);
            return joinedFile;
        }
        catch (OperationCanceledException)
        {
            StatusText = $"Canceled join for {sourceName}.";
            throw;
        }
    }

    public async Task<FileChecksumSet> ComputeChecksumsAsync(string path)
    {
        var fileName = Path.GetFileName(path);
        try
        {
            var checksums = await _fileOperationQueueService.EnqueueAsync(
                $"Checksumming {fileName}",
                context => _fileSystemService.ComputeChecksums(path, context));
            StatusText = $"Computed checksums for {fileName}.";
            return checksums;
        }
        catch (OperationCanceledException)
        {
            StatusText = $"Canceled checksum for {fileName}.";
            throw;
        }
    }

    [RelayCommand]
    private void CreateFileFromTemplate(NewFileTemplateItem? template)
    {
        if (template == null
            || string.IsNullOrWhiteSpace(template.TemplatePath)
            || string.IsNullOrWhiteSpace(template.DefaultFileName))
        {
            return;
        }

        ExecuteOnCurrentPaneFileList(fileList =>
            fileList.NewFileFromTemplateWithHistory(template.TemplatePath, template.DefaultFileName));
    }

    [RelayCommand]
    private void OpenNewFileTemplatesFolder()
    {
        var path = _fileSystemService.EnsureDirectoryExists(_userSettings.NewFileTemplatesPath);
        if (!string.IsNullOrWhiteSpace(path))
            _fileSystemService.OpenInDefaultApp(path);
    }

    [RelayCommand]
    private void RefreshNewFileTemplates()
    {
        RefreshNewFileTemplatesCatalog();
    }

    private bool CanUpdateCurrentNamedSession() => !string.IsNullOrWhiteSpace(CurrentNamedSessionName);

    [RelayCommand(CanExecute = nameof(CanUpdateCurrentNamedSession))]
    private void UpdateCurrentNamedSession()
    {
        SaveNamedSession(CurrentNamedSessionName, overwriteExisting: true);
    }

    public void ApplyAndSaveSettings(Models.UserSettings newSettings)
    {
        var showHiddenChanged = _userSettings.ShowHiddenFiles != newSettings.ShowHiddenFiles;
        _userSettings.DefaultViewMode = newSettings.DefaultViewMode;
        _userSettings.ShowHiddenFiles = newSettings.ShowHiddenFiles;
        _userSettings.StartupFolder = newSettings.StartupFolder;
        _userSettings.NewFileTemplatesPath = NormalizeNewFileTemplatesPath(newSettings.NewFileTemplatesPath);
        _userSettings.StartInDualPane = newSettings.StartInDualPane;
        _userSettings.StartWithPreview = newSettings.StartWithPreview;
        _userSettings.UseShellContextMenu = newSettings.UseShellContextMenu;
        _userSettings.ExternalTools = NormalizeExternalTools(newSettings.ExternalTools);
        _userSettings.FilterMatchMode = newSettings.FilterMatchMode;
        _userSettings.SearchMatchMode = newSettings.SearchMatchMode;
        _userSettings.ClearFilterOnFolderChange = newSettings.ClearFilterOnFolderChange;
        _userSettings.FilterHistory = newSettings.FilterHistory ?? [];
        _userSettings.DetailsColumns = NormalizeDetailsColumnSettings(newSettings.DetailsColumns);
        _userSettings.ManualSortFolders = NormalizeManualSortFolders(newSettings.ManualSortFolders);
        RefreshNewFileTemplatesCatalog();
        RefreshExternalToolsFromSettings();
        ApplyFilterPreferencesToAllTabs();
        OnPropertyChanged(nameof(DetailsColumnSettings));
        _settingsService?.Save(_userSettings);

        if (showHiddenChanged)
            RefreshFolderTreeForHiddenChange();
    }

    // The file list just read a folder (after one of its own operations, F5, or browsing):
    // the tree node of that folder takes over the sub-folders of that listing.
    private void OnFileListDirectoryListed(object? sender, DirectoryListedEventArgs e)
    {
        // The listing must have been made with the tree's own hidden-files setting.
        if (sender is FileListViewModel fileList)
        {
            // It has just read its folder itself (the tab was browsed elsewhere or refreshed).
            _stalePanes.Remove(fileList);
            if (fileList.ShowHiddenFiles != _userSettings.ShowHiddenFiles)
                return;
        }

        FindFolderTreeNode(e.Path)?.SyncChildren(e.Folders);
    }

    // One list finished an operation: every other tab / pane showing a folder it changed re-lists.
    private void OnFileListFoldersChanged(object? sender, IReadOnlyList<string> folders)
    {
        RefreshOpenPanesForDirectories(folders, except: sender as FileListViewModel);
    }

    /// <summary>
    /// Folders were changed by something other than a file list's own operation (the Windows
    /// shell menu, files dragged out and moved by Explorer): the panes showing them re-list,
    /// and the folder tree refreshes the ones no visible pane just listed for it.
    /// </summary>
    public void RefreshPanesShowing(IEnumerable<string?> folders, FileListViewModel? except = null)
    {
        var changed = folders
            .Where(static folder => !string.IsNullOrWhiteSpace(folder))
            .Select(static folder => folder!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var listed = RefreshOpenPanesForDirectories(changed, except);
        if (except != null)
            listed.Add(except.CurrentPath.TrimEnd('\\'));
        RefreshFolderTreeFolders(changed.Where(folder => !listed.Contains(folder.TrimEnd('\\'))));
    }

    private void OnFileListOtherFoldersChanged(object? sender, IReadOnlyList<string> folders)
    {
        RefreshFolderTreeFolders(folders);
    }

    private void RefreshFolderTreeFolders(IEnumerable<string> folders)
    {
        foreach (var folder in folders)
            _ = FindFolderTreeNode(folder)?.RefreshAsync();
    }

    // Only looks at nodes the tree already has; loads nothing.
    private FolderTreeNodeViewModel? FindFolderTreeNode(string path)
    {
        var node = FolderTreeRoots.FirstOrDefault(root => IsSameOrChildPath(root.FullPath, path));
        while (node != null && !IsSameOrChildPath(path, node.FullPath))
            node = node.Children.FirstOrDefault(child => !child.IsPlaceholder && IsSameOrChildPath(child.FullPath, path));

        return node;
    }

    private void RefreshFolderTreeForHiddenChange()
    {
        foreach (var root in FolderTreeRoots)
        {
            _ = root.ReloadChildrenAsync();
        }
    }

    public void RefreshNewFileTemplatesCatalog()
    {
        NewFileTemplates.Clear();

        var templateDirectory = _fileSystemService.EnsureDirectoryExists(_userSettings.NewFileTemplatesPath);
        if (string.IsNullOrWhiteSpace(templateDirectory))
            return;

        foreach (var templatePath in _fileSystemService.GetFiles(templateDirectory)
                     .OrderBy(static path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
        {
            var fileName = Path.GetFileName(templatePath);
            if (string.IsNullOrWhiteSpace(fileName))
                continue;

            NewFileTemplates.Add(new NewFileTemplateItem
            {
                DisplayName = BuildTemplateDisplayName(fileName),
                TemplatePath = templatePath,
                DefaultFileName = fileName
            });
        }
    }

    private static string BuildTemplateDisplayName(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        var baseName = Path.GetFileNameWithoutExtension(fileName);
        if (string.IsNullOrWhiteSpace(extension))
            return fileName;

        return $"{baseName} ({extension})";
    }

    public bool CanRunExternalTool(ExternalTool? tool)
    {
        return tool != null
            && !string.IsNullOrWhiteSpace(tool.Name)
            && !string.IsNullOrWhiteSpace(tool.ToolPath)
            && !string.IsNullOrWhiteSpace(GetSingleSelectedFilePath());
    }

    public string BuildExternalToolArguments(ExternalTool tool, string selectedFilePath)
        => BuildExternalToolArguments(tool.Arguments, selectedFilePath);

    private static string BuildExternalToolArguments(string? argumentTemplate, string selectedFilePath)
    {
        var quotedPath = QuoteCommandLineArgument(selectedFilePath);
        var template = argumentTemplate?.Trim() ?? string.Empty;
        return template.Contains("%p", StringComparison.OrdinalIgnoreCase)
            ? template.Replace("%p", quotedPath, StringComparison.OrdinalIgnoreCase)
            : string.IsNullOrWhiteSpace(template)
                ? quotedPath
                : $"{template} {quotedPath}";
    }

    private static string QuoteCommandLineArgument(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "\"\"";

        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');
        var backslashCount = 0;

        foreach (var ch in value)
        {
            if (ch == '\\')
            {
                backslashCount++;
                continue;
            }

            if (ch == '"')
            {
                builder.Append('\\', backslashCount * 2 + 1);
                builder.Append('"');
                backslashCount = 0;
                continue;
            }

            if (backslashCount > 0)
            {
                builder.Append('\\', backslashCount);
                backslashCount = 0;
            }

            builder.Append(ch);
        }

        if (backslashCount > 0)
            builder.Append('\\', backslashCount * 2);

        builder.Append('"');
        return builder.ToString();
    }

    private static bool IsSameOrChildPath(string basePath, string candidatePath)
    {
        var normalizedBase = basePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedCandidate = candidatePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (string.Equals(normalizedBase, normalizedCandidate, StringComparison.OrdinalIgnoreCase))
            return true;

        return normalizedCandidate.StartsWith(
            normalizedBase + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
    }

    private int _previewGeneration;

    public void UpdatePreview()
    {
        _previewGeneration++;
        var generation = _previewGeneration;

        PreviewFileName = string.Empty;
        PreviewFileInfo = string.Empty;
        PreviewText = string.Empty;
        HasPreviewText = false;
        PreviewFlowDocument = null;
        HasPreviewRichText = false;
        PreviewImageSource = null;
        HasPreviewImage = false;
        PreviewStatusText = string.Empty;
        HasPreviewStatus = false;

        if (!IsPreviewVisible) return;

        var item = CurrentPaneFileList?.SelectedItem;
        if (item == null)
        {
            PreviewStatusText = "Select a file or folder to preview.";
            HasPreviewStatus = true;
            return;
        }

        PreviewFileName = item.Name;

        if (item.ItemType == FileSystemItemType.Directory)
        {
            PreviewFileInfo = item.TypeDescription;
            LoadFolderPreviewAsync(item.FullPath, generation);
            return;
        }

        PreviewFileInfo = $"{item.TypeDescription}\n{item.DisplaySize}";

        var ext = item.Extension.ToLowerInvariant();

        if (IsImageExtension(ext))
        {
            LoadImagePreviewAsync(item.FullPath, generation);
        }
        else if (IsPdfExtension(ext))
        {
            LoadPdfPreviewAsync(item.FullPath, generation);
        }
        else if (IsArchiveExtension(ext))
        {
            LoadArchivePreviewAsync(item.FullPath, generation);
        }
        else if (IsMediaExtension(ext))
        {
            LoadMediaPreviewAsync(item.FullPath, generation);
        }
        else if (IsTextExtension(ext))
        {
            if (item.Size > 1024 * 1024)
            {
                PreviewStatusText = "Preview is limited to files up to 1 MB.";
                HasPreviewStatus = true;
                return;
            }

            if (ext == ".md" || IsCodeExtension(ext))
            {
                LoadRichPreviewAsync(item.FullPath, generation);
            }
            else
            {
                LoadTextPreviewAsync(item.FullPath, generation);
            }
        }
        else if (item.Size <= 4 * 1024)
        {
            LoadBinaryPreviewAsync(item.FullPath, generation);
        }
        else
        {
            ShowFileMetadata(item.FullPath);
        }
    }

    private async void LoadRichPreviewAsync(string path, int generation)
    {
        try
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            var doc = await Task.Run(() =>
            {
                if (ext == ".md")
                    return RenderMarkdown(path);
                else
                    return RenderSourceCode(path, ext);
            });

            if (_previewGeneration != generation) return;

            PreviewFlowDocument = doc;
            HasPreviewRichText = true;
            PreviewStatusText = BuildRichPreviewStatus(path, ext);
            HasPreviewStatus = true;
        }
        catch
        {
            if (_previewGeneration != generation) return;
            LoadTextPreviewAsync(path, generation);
        }
    }

    private FlowDocument RenderMarkdown(string path)
    {
        var doc = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12,
            PagePadding = new Thickness(10)
        };

        var lines = File.ReadLines(path).Take(500); // Performance limit
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                doc.Blocks.Add(new Paragraph(new Run(" ")));
                continue;
            }

            var p = new Paragraph();

            // Headers
            if (line.StartsWith("### "))
            {
                p.Inlines.Add(new Run(line[4..]) { FontWeight = FontWeights.Bold, FontSize = 14 });
                doc.Blocks.Add(p);
                continue;
            }
            if (line.StartsWith("## "))
            {
                p.Inlines.Add(new Run(line[3..]) { FontWeight = FontWeights.Bold, FontSize = 16 });
                doc.Blocks.Add(p);
                continue;
            }
            if (line.StartsWith("# "))
            {
                p.Inlines.Add(new Run(line[2..]) { FontWeight = FontWeights.Bold, FontSize = 18 });
                doc.Blocks.Add(p);
                continue;
            }

            // Simple bold/italic and lists
            var text = line;
            if (text.StartsWith("- ") || text.StartsWith("* "))
            {
                p.Margin = new Thickness(10, 0, 0, 0);
                text = "• " + text[2..];
            }

            // Handle basic bold **text**
            var parts = text.Split("**");
            for (int i = 0; i < parts.Length; i++)
            {
                if (i % 2 == 1)
                    p.Inlines.Add(new Run(parts[i]) { FontWeight = FontWeights.Bold });
                else
                    p.Inlines.Add(new Run(parts[i]));
            }

            doc.Blocks.Add(p);
        }

        return doc;
    }

    private FlowDocument RenderSourceCode(string path, string ext)
    {
        var doc = new FlowDocument
        {
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11,
            PagePadding = new Thickness(10),
            Background = new SolidColorBrush(Color.FromRgb(250, 250, 250))
        };

        var content = File.ReadAllText(path);
        if (content.Length > 64 * 1024) content = content[..(64 * 1024)] + "\n... (truncated)";

        var p = new Paragraph();
        
        // Very basic regex-based syntax highlighting for common keywords
        string keywordPattern;
        if (ext == ".xml" || ext == ".xaml" || ext == ".csproj")
            keywordPattern = @"(</?[\w:]+)|([\w:]+=)|("".*?"")|<!--.*?-->";
        else if (ext == ".json")
            keywordPattern = @"("".*?""\s*:)|("".*?"")|([-+]?\d*\.?\d+)|(true|false|null)";
        else // C#, Python, etc.
            keywordPattern = @"\b(public|private|protected|internal|class|struct|interface|enum|static|void|string|int|var|if|else|for|foreach|while|return|using|namespace|import|def|async|await)\b|(""[^""]*"")|(\/\/.*)|(#.*)";

        var regex = new System.Text.RegularExpressions.Regex(keywordPattern);
        int lastIndex = 0;

        foreach (System.Text.RegularExpressions.Match match in regex.Matches(content))
        {
            // Normal text before match
            if (match.Index > lastIndex)
                p.Inlines.Add(new Run(content[lastIndex..match.Index]));

            var run = new Run(match.Value);
            if (match.Value.StartsWith("\"") || (match.Value.Contains("\"") && ext == ".json"))
                run.Foreground = Brushes.Brown;
            else if (match.Value.StartsWith("//") || match.Value.StartsWith("#") || (match.Value.StartsWith("<!--") && match.Value.EndsWith("-->")))
                run.Foreground = Brushes.Green;
            else if (ext == ".xml" || ext == ".xaml" || ext == ".csproj")
            {
                if (match.Value.StartsWith("<")) run.Foreground = Brushes.Blue;
                else run.Foreground = Brushes.DarkRed; // Attribute names
            }
            else
                run.Foreground = Brushes.Blue;

            p.Inlines.Add(run);
            lastIndex = match.Index + match.Length;
        }

        if (lastIndex < content.Length)
            p.Inlines.Add(new Run(content[lastIndex..]));

        doc.Blocks.Add(p);
        return doc;
    }

    private string BuildRichPreviewStatus(string path, string ext)
    {
        var kind = ext == ".md" ? "Markdown document" : "Source code";
        return $"{kind}\n\n{GetBasicFileMetadata(path)}";
    }

    private static bool IsCodeExtension(string ext) => ext is
        ".cs" or ".xaml" or ".csproj" or ".xml" or ".json" or ".py" or
        ".js" or ".ts" or ".cpp" or ".h" or ".java" or ".rs" or ".py" or ".sh" or ".ps1" or ".sql";

    private async void LoadImagePreviewAsync(string path, int generation)
    {
        try
        {
            var bitmap = await Task.Run(() =>
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path);
                bmp.DecodePixelWidth = 280;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            });
            if (_previewGeneration != generation) return;
            PreviewImageSource = bitmap;
            HasPreviewImage = true;
            ShowImageMetadata(path, bitmap.PixelWidth, bitmap.PixelHeight);
        }
        catch
        {
            if (_previewGeneration != generation) return;
            PreviewStatusText = "Image preview unavailable.";
            HasPreviewStatus = true;
        }
    }

    private async void LoadTextPreviewAsync(string path, int generation)
    {
        try
        {
            var preview = await Task.Run(() => ReadTextPreview(path));
            if (_previewGeneration != generation) return;
            PreviewText = preview.Text;
            HasPreviewText = true;
            PreviewStatusText = BuildTextPreviewStatus(path, preview);
            HasPreviewStatus = true;
        }
        catch
        {
            if (_previewGeneration != generation) return;
            PreviewStatusText = "Text preview unavailable.";
            HasPreviewStatus = true;
        }
    }

    private async void LoadBinaryPreviewAsync(string path, int generation)
    {
        try
        {
            var preview = await Task.Run(() => BuildHexPreview(path));
            if (_previewGeneration != generation) return;
            PreviewText = preview;
            HasPreviewText = true;
            PreviewStatusText = $"Binary preview (hex)\nShowing {new FileInfo(path).Length} byte(s)\n\n{GetBasicFileMetadata(path)}";
            HasPreviewStatus = true;
        }
        catch
        {
            if (_previewGeneration != generation) return;
            ShowFileMetadata(path);
        }
    }

    private async void LoadFolderPreviewAsync(string path, int generation)
    {
        try
        {
            var info = await Task.Run(() =>
            {
                var di = new DirectoryInfo(path);
                int files = 0, folders = 0;
                foreach (var entry in di.EnumerateFileSystemInfos())
                {
                    if (entry is DirectoryInfo) folders++;
                    else files++;
                }
                var created = di.CreationTime.ToString("g");
                var modified = di.LastWriteTime.ToString("g");
                return (files, folders, created, modified);
            });
            if (_previewGeneration != generation) return;
            var parts = new List<string>();
            if (info.folders > 0) parts.Add($"{info.folders} folder{(info.folders != 1 ? "s" : "")}");
            if (info.files > 0) parts.Add($"{info.files} file{(info.files != 1 ? "s" : "")}");
            var summary = parts.Count > 0 ? string.Join(", ", parts) : "Empty folder";
            PreviewStatusText = $"{summary}\n\nCreated: {info.created}\nModified: {info.modified}";
            HasPreviewStatus = true;
        }
        catch
        {
            if (_previewGeneration != generation) return;
            PreviewStatusText = "Folder preview is not available.";
            HasPreviewStatus = true;
        }
    }

    private async void LoadPdfPreviewAsync(string path, int generation)
    {
        try
        {
            var metadata = await Task.Run(() => ReadPdfMetadata(path));
            if (_previewGeneration != generation) return;

            var details = new List<string> { "PDF document" };
            if (!string.IsNullOrWhiteSpace(metadata.Version))
                details.Add($"Version: {metadata.Version}");
            if (metadata.ApproxPageCount > 0)
                details.Add($"Approx. pages: {metadata.ApproxPageCount}");
            if (metadata.IsEncrypted)
                details.Add("Encrypted: Yes");

            PreviewStatusText = string.Join("\n", details) + "\n\n" + GetBasicFileMetadata(path);
            HasPreviewStatus = true;
        }
        catch
        {
            if (_previewGeneration != generation) return;
            ShowFileMetadata(path);
        }
    }

    private async void LoadMediaPreviewAsync(string path, int generation)
    {
        try
        {
            var media = await TryReadMediaMetadataAsync(path);
            if (_previewGeneration != generation) return;

            var details = new List<string> { "Media file" };
            var mediaKind = GetMediaKind(path);
            if (!string.IsNullOrWhiteSpace(mediaKind))
                details.Add(mediaKind);
            if (media.Duration is { } duration && duration > TimeSpan.Zero)
                details.Add($"Duration: {FormatDuration(duration)}");
            if (media.Width > 0 && media.Height > 0)
                details.Add($"Dimensions: {media.Width} x {media.Height}");

            PreviewStatusText = string.Join("\n", details) + "\n\n" + GetBasicFileMetadata(path);
            HasPreviewStatus = true;
        }
        catch
        {
            if (_previewGeneration != generation) return;
            ShowFileMetadata(path);
        }
    }

    private async void LoadArchivePreviewAsync(string path, int generation)
    {
        try
        {
            var entries = await Task.Run(() => _fileSystemService.GetArchiveEntries(path, maxEntries: 8));
            if (_previewGeneration != generation) return;

            var fileCount = entries.Count(static entry => !entry.IsDirectory);
            var folderCount = entries.Count(static entry => entry.IsDirectory);
            var details = new List<string> { "ZIP archive" };
            details.Add($"Entries: {entries.Count}");
            details.Add("Preview: first 8 entries");
            if (folderCount > 0)
                details.Add($"Folders: {folderCount}");
            if (fileCount > 0)
                details.Add($"Files: {fileCount}");

            if (entries.Count > 0)
            {
                PreviewText = string.Join("\n", entries.Select(static entry => entry.FullName));
                HasPreviewText = true;
            }

            PreviewStatusText = string.Join("\n", details) + "\n\n" + GetBasicFileMetadata(path);
            HasPreviewStatus = true;
        }
        catch
        {
            if (_previewGeneration != generation) return;
            ShowFileMetadata(path);
        }
    }

    private void ShowFileMetadata(string path)
    {
        try
        {
            PreviewStatusText = GetBasicFileMetadata(path);
            HasPreviewStatus = true;
        }
        catch
        {
            PreviewStatusText = "No preview available for this file type.";
            HasPreviewStatus = true;
        }
    }

    private void ShowImageMetadata(string path, int width, int height)
    {
        var details = new List<string> { "Image file" };
        if (width > 0 && height > 0)
            details.Add($"Dimensions: {width} x {height}");

        PreviewStatusText = string.Join("\n", details) + "\n\n" + GetBasicFileMetadata(path);
        HasPreviewStatus = true;
    }

    private static string GetBasicFileMetadata(string path)
    {
        var fi = new FileInfo(path);
        var text = $"Created: {fi.CreationTime:g}\nModified: {fi.LastWriteTime:g}\nAccessed: {fi.LastAccessTime:g}";
        if (fi.IsReadOnly)
            text += "\nRead-only";

        return text;
    }

    private static TextPreviewResult ReadTextPreview(string path)
    {
        const int maxLines = 200;
        const int maxCharacters = 64 * 1024;

        using var reader = new StreamReader(path, detectEncodingFromByteOrderMarks: true);
        var lines = new List<string>(capacity: Math.Min(maxLines, 32));
        var totalCharacters = 0;
        var wasTruncated = false;

        while (!reader.EndOfStream && lines.Count < maxLines && totalCharacters < maxCharacters)
        {
            var line = reader.ReadLine() ?? string.Empty;
            lines.Add(line);
            totalCharacters += line.Length + Environment.NewLine.Length;
        }

        if (!reader.EndOfStream)
            wasTruncated = true;

        return new TextPreviewResult(
            string.Join("\n", lines),
            lines.Count,
            totalCharacters,
            wasTruncated,
            reader.CurrentEncoding.WebName);
    }

    private static string BuildTextPreviewStatus(string path, TextPreviewResult preview)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var details = new List<string> { GetTextPreviewKind(extension) };
        details.Add($"Encoding: {preview.EncodingName}");
        details.Add($"Lines shown: {preview.LineCount}");
        if (preview.WasTruncated)
            details.Add("Preview truncated");

        return string.Join("\n", details) + "\n\n" + GetBasicFileMetadata(path);
    }

    private static string GetTextPreviewKind(string extension) => extension switch
    {
        ".json" => "JSON document",
        ".xml" => "XML document",
        ".md" => "Markdown document",
        ".csv" or ".tsv" => "Delimited text",
        ".cs" or ".xaml" or ".js" or ".ts" or ".py" or ".cpp" or ".h" => "Source code",
        ".log" => "Log file",
        _ => "Text file"
    };

    private static string GetMediaKind(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".mp3" or ".wav" or ".flac" or ".aac" or ".m4a" or ".ogg" or ".wma" => "Audio",
            ".mp4" or ".mkv" or ".avi" or ".mov" or ".wmv" or ".webm" or ".m4v" => "Video",
            _ => string.Empty
        };
    }

    private static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalHours >= 1)
            return duration.ToString(@"h\:mm\:ss");
        return duration.ToString(@"m\:ss");
    }

    private static string BuildHexPreview(string path)
    {
        const int bytesPerLine = 16;
        var bytes = File.ReadAllBytes(path);
        var lines = new List<string>();

        for (var offset = 0; offset < bytes.Length; offset += bytesPerLine)
        {
            var lineBytes = bytes.Skip(offset).Take(bytesPerLine).ToArray();
            var hex = string.Join(" ", lineBytes.Select(static b => b.ToString("X2")));
            var ascii = new string(lineBytes
                .Select(static b => b >= 32 && b <= 126 ? (char)b : '.')
                .ToArray());
            lines.Add($"{offset:X4}: {hex.PadRight(bytesPerLine * 3 - 1)}  {ascii}");
        }

        return string.Join("\n", lines);
    }

    private static (string Version, int ApproxPageCount, bool IsEncrypted) ReadPdfMetadata(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        var versionBuffer = new byte[Math.Min(1024, (int)stream.Length)];
        _ = stream.Read(versionBuffer, 0, versionBuffer.Length);
        var header = Encoding.ASCII.GetString(versionBuffer);
        var version = string.Empty;
        var marker = "%PDF-";
        var index = header.IndexOf(marker, StringComparison.Ordinal);
        if (index >= 0)
        {
            var start = index + marker.Length;
            var end = start;
            while (end < header.Length && (char.IsDigit(header[end]) || header[end] == '.'))
                end++;
            version = header[start..end];
        }

        const int tailBytes = 2 * 1024 * 1024;
        var readLength = (int)Math.Min(stream.Length, tailBytes);
        stream.Seek(-readLength, SeekOrigin.End);
        var tailBuffer = new byte[readLength];
        _ = stream.Read(tailBuffer, 0, readLength);
        var tailText = Encoding.ASCII.GetString(tailBuffer);

        var pageCount = CountOccurrences(tailText, "/Type /Page")
            + CountOccurrences(tailText, "/Type/Page");
        var isEncrypted = tailText.Contains("/Encrypt", StringComparison.Ordinal);

        return (version, pageCount, isEncrypted);
    }

    private static int CountOccurrences(string text, string token)
    {
        var count = 0;
        var start = 0;
        while (true)
        {
            var index = text.IndexOf(token, start, StringComparison.Ordinal);
            if (index < 0)
                break;
            count++;
            start = index + token.Length;
        }

        return count;
    }

    private static async Task<(TimeSpan? Duration, int Width, int Height)> TryReadMediaMetadataAsync(string path)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null)
            return (null, 0, 0);

        var tcs = new TaskCompletionSource<(TimeSpan? Duration, int Width, int Height)>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        await dispatcher.InvokeAsync(() =>
        {
            var player = new MediaPlayer();
            var settled = false;

            void Finish((TimeSpan? Duration, int Width, int Height) result)
            {
                if (settled) return;
                settled = true;
                player.MediaOpened -= MediaOpened;
                player.MediaFailed -= MediaFailed;
                player.Close();
                tcs.TrySetResult(result);
            }

            void MediaOpened(object? _, EventArgs __)
            {
                var duration = player.NaturalDuration.HasTimeSpan
                    ? player.NaturalDuration.TimeSpan
                    : (TimeSpan?)null;
                Finish((duration, player.NaturalVideoWidth, player.NaturalVideoHeight));
            }

            void MediaFailed(object? _, ExceptionEventArgs __)
            {
                Finish((null, 0, 0));
            }

            player.MediaOpened += MediaOpened;
            player.MediaFailed += MediaFailed;
            player.Open(new Uri(path));
        });

        var completed = await Task.WhenAny(tcs.Task, Task.Delay(2500)).ConfigureAwait(false);
        if (completed != tcs.Task)
            return (null, 0, 0);

        return await tcs.Task.ConfigureAwait(false);
    }

    private static bool IsImageExtension(string ext) => ext is
        ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".ico" or
        ".tiff" or ".tif" or ".webp";

    private static bool IsPdfExtension(string ext) => ext is ".pdf";

    private static bool IsArchiveExtension(string ext) => ext is ".zip";

    private static bool IsMediaExtension(string ext) => ext is
        ".mp3" or ".wav" or ".flac" or ".aac" or ".m4a" or ".ogg" or ".wma" or
        ".mp4" or ".mkv" or ".avi" or ".mov" or ".wmv" or ".webm" or ".m4v";

    private static bool IsTextExtension(string ext) => ext is
        ".txt" or ".cs" or ".xml" or ".json" or ".md" or ".log" or
        ".ini" or ".cfg" or ".yaml" or ".yml" or ".html" or ".htm" or
        ".css" or ".js" or ".ts" or ".tsx" or ".jsx" or
        ".py" or ".bat" or ".cmd" or ".ps1" or
        ".xaml" or ".csproj" or ".sln" or ".gitignore" or ".editorconfig" or
        ".csv" or ".tsv" or ".sql" or ".sh" or ".toml" or ".env" or ".h" or
        ".c" or ".cpp" or ".hpp" or ".java" or ".go" or ".rs" or ".rb" or ".php" or
        ".swift" or ".kt" or ".scala" or ".r" or ".m" or ".mm" or
        ".dockerfile" or ".makefile" or ".gradle" or ".properties" or
        ".reg" or ".inf" or ".manifest" or ".targets" or ".props";

    private sealed record TextPreviewResult(
        string Text,
        int LineCount,
        int CharacterCount,
        bool WasTruncated,
        string EncodingName);

    // --- Address Autocomplete ---

    private CancellationTokenSource? _suggestionCts;
    private CancellationTokenSource? _rightPaneSuggestionCts;

    public void UpdateAddressSuggestions()
    {
        _suggestionCts?.Cancel();
        UpdateSuggestionsCore(AddressBarText, AddressSuggestions,
            open => IsAddressSuggestionsOpen = open, ref _suggestionCts);
    }

    public void UpdateRightPaneAddressSuggestions()
    {
        _rightPaneSuggestionCts?.Cancel();
        UpdateSuggestionsCore(RightPaneAddressText, RightPaneAddressSuggestions,
            open => IsRightPaneSuggestionsOpen = open, ref _rightPaneSuggestionCts);
    }

    private void UpdateSuggestionsCore(string text, ObservableCollection<string> suggestions,
        Action<bool> setOpen, ref CancellationTokenSource? cts)
    {
        suggestions.Clear();
        if (string.IsNullOrWhiteSpace(text))
        {
            setOpen(false);
            return;
        }

        // Drive-root completion: "C" → "C:\", "C:" → "C:\"
        if (text.Length <= 2 && char.IsLetter(text[0]) && (text.Length == 1 || text[1] == ':'))
        {
            var driveLetter = char.ToUpperInvariant(text[0]);
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady && char.ToUpperInvariant(drive.Name[0]) == driveLetter)
                    suggestions.Add(drive.RootDirectory.FullName);
            }
            if (text.Length == 1)
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.IsReady && char.ToUpperInvariant(drive.Name[0]) != driveLetter)
                        suggestions.Add(drive.RootDirectory.FullName);
                }
            }
            setOpen(suggestions.Count > 0);
            return;
        }

        if (!text.Contains('\\') && !text.Contains('/'))
        {
            foreach (var suggestion in GetKnownFolderSuggestions(text))
                suggestions.Add(suggestion);

            if (suggestions.Count > 0)
            {
                setOpen(true);
                return;
            }
        }

        // Debounced async lookup for directory suggestions
        if (Application.Current == null)
        {
            PopulateSuggestions(text, suggestions, setOpen);
            return;
        }

        var newCts = new CancellationTokenSource();
        cts = newCts;
        var uiDispatcher = Application.Current.Dispatcher;
        LoadSuggestionsAsync(text, suggestions, setOpen, uiDispatcher, newCts.Token);
    }

    private async void LoadSuggestionsAsync(string text, ObservableCollection<string> suggestions,
        Action<bool> setOpen, System.Windows.Threading.Dispatcher uiDispatcher, CancellationToken token)
    {
        // Debounce: wait 100ms before querying the filesystem
        await Task.Delay(100, token).ConfigureAwait(false);
        if (token.IsCancellationRequested) return;

        List<string>? results = null;
        try
        {
            var query = ParseSuggestionQuery(text);
            results = await Task.Run(() => GetDirectorySuggestions(query.ParentDirectory, query.Prefix), token);
        }
        catch (OperationCanceledException) { return; }
        catch { /* filesystem error — ignore */ }

        if (token.IsCancellationRequested) return;

        await uiDispatcher.InvokeAsync(() =>
        {
            if (token.IsCancellationRequested) return;

            SetSuggestions(suggestions, setOpen, results);
        });
    }

    private void PopulateSuggestions(string text, ObservableCollection<string> suggestions, Action<bool> setOpen)
    {
        var query = ParseSuggestionQuery(text);
        var results = GetDirectorySuggestions(query.ParentDirectory, query.Prefix);
        SetSuggestions(suggestions, setOpen, results);
    }

    private static (string ParentDirectory, string Prefix) ParseSuggestionQuery(string text)
    {
        if (text.EndsWith('\\') || text.EndsWith('/'))
            return (text, string.Empty);

        return (Path.GetDirectoryName(text) ?? string.Empty, Path.GetFileName(text));
    }

    private List<string> GetKnownFolderSuggestions(string text)
    {
        var normalized = text.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            return [];

        var aliases = new[]
        {
            "Desktop",
            "Documents",
            "Downloads",
            "Pictures",
            "Music",
            "Videos",
            "Home",
            "Profile"
        };

        return aliases
            .Where(alias => alias.StartsWith(normalized, StringComparison.OrdinalIgnoreCase))
            .Select(alias => _fileSystemService.ResolveDirectoryPath(alias))
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private List<string> GetDirectorySuggestions(string parentDirectory, string prefix)
    {
        if (!_fileSystemService.DirectoryExists(parentDirectory))
            return [];

        return _fileSystemService.GetSubDirectories(parentDirectory)
            .Where(d => string.IsNullOrEmpty(prefix)
                || d.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Take(15)
            .Select(d => d.FullPath)
            .ToList();
    }

    private static void SetSuggestions(ObservableCollection<string> suggestions, Action<bool> setOpen, List<string>? results)
    {
        suggestions.Clear();
        if (results is { Count: > 0 })
        {
            foreach (var dir in results)
                suggestions.Add(dir);
        }

        setOpen(suggestions.Count > 0);
    }

    // --- Recent Folders Persistence ---

    private static string GetRecentFoldersPath() => GetAppDataPath("recent.json");

    private string? GetSingleSelectedFilePath(Func<string, bool>? predicate = null)
    {
        var fileList = CurrentPaneFileList;
        if (fileList == null)
            return null;

        FileSystemItem? candidate = null;
        if (fileList.SelectedItems.Count == 1)
            candidate = fileList.SelectedItems[0];
        else if (fileList.SelectedItems.Count == 0)
            candidate = fileList.SelectedItem;

        if (candidate?.ItemType != FileSystemItemType.File || string.IsNullOrWhiteSpace(candidate.FullPath))
            return null;

        return predicate == null || predicate(candidate.FullPath)
            ? candidate.FullPath
            : null;
    }

    private static bool IsNumberedChunkPath(string path)
    {
        var extension = Path.GetExtension(path);
        return !string.IsNullOrWhiteSpace(extension)
            && extension.Length > 1
            && extension[1..].All(char.IsDigit);
    }

    // File lists that show a folder an operation changed but are not on screen (background
    // tabs, the right pane while dual pane is off): they re-list when they are shown.
    private readonly HashSet<FileListViewModel> _stalePanes = [];

    // Re-lists every tab / pane whose folder is one of the directories: the ones on screen
    // now (one listing each), the others when they come to the front. Returns the folders
    // that were re-listed now.
    private HashSet<string> RefreshOpenPanesForDirectories(IEnumerable<string> directories, FileListViewModel? except = null)
    {
        var listedNow = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedDirectories = directories
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Select(static path => path.TrimEnd('\\'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (normalizedDirectories.Count == 0)
            return listedNow;

        IEnumerable<TabViewModel> panes = _rightPaneTab != null && !Tabs.Contains(_rightPaneTab)
            ? Tabs.Append(_rightPaneTab)
            : Tabs;
        foreach (var tab in panes)
        {
            var fileList = tab.FileList;
            var path = tab.CurrentPath.TrimEnd('\\');
            if (ReferenceEquals(fileList, except) || !normalizedDirectories.Contains(path))
                continue;

            if (IsPaneOnScreen(tab))
            {
                if (RefreshPane(fileList))
                    listedNow.Add(path);
            }
            else
            {
                _stalePanes.Add(fileList);
            }
        }

        return listedNow;
    }

    private bool IsPaneOnScreen(TabViewModel tab)
        => ReferenceEquals(tab, ActiveTab) || (IsDualPaneMode && ReferenceEquals(tab, _rightPaneTab));

    // Search results are left alone: re-listing the folder would throw them away.
    private bool RefreshPane(FileListViewModel fileList)
    {
        _stalePanes.Remove(fileList);
        if (fileList.IsShowingSearchResults || string.IsNullOrWhiteSpace(fileList.CurrentPath))
            return false;

        fileList.RefreshCommand.Execute(null);
        return true;
    }

    private void RefreshPaneIfStale(TabViewModel? tab)
    {
        if (tab != null && _stalePanes.Contains(tab.FileList))
            RefreshPane(tab.FileList);
    }

    private static string GetSavedSearchesPath()
    {
        var overridePath = Environment.GetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath))
            return overridePath;

        return GetAppDataPath("saved-searches.json");
    }

    private void LoadRecentFolders()
    {
        try
        {
            var path = GetRecentFoldersPath();
            if (!File.Exists(path)) return;

            var json = File.ReadAllText(path);
            var paths = JsonSerializer.Deserialize<List<string>>(json);
            if (paths == null) return;

            foreach (var folderPath in paths.Take(MaxRecentFolders))
            {
                if (string.IsNullOrWhiteSpace(folderPath)) continue;

                RecentFolders.Add(new RecentFolderItem
                {
                    DisplayName = GetDisplayName(folderPath),
                    FullPath = folderPath
                });
            }
        }
        catch
        {
            // Non-critical — ignore corrupted recent data.
        }
    }

    private async void SaveRecentFolders()
    {
        try
        {
            var filePath = GetRecentFoldersPath();
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            var payload = RecentFolders.Select(static r => r.FullPath).ToList();
            var json = JsonSerializer.Serialize(payload);
            await File.WriteAllTextAsync(filePath, json);
        }
        catch
        {
            // Non-critical.
        }
    }

    private void LoadSavedSearches()
    {
        try
        {
            var path = GetSavedSearchesPath();
            if (!File.Exists(path)) return;

            var json = File.ReadAllText(path);
            var savedSearches = JsonSerializer.Deserialize<List<SavedSearchRecord>>(json);
            if (savedSearches == null) return;

            foreach (var savedSearch in savedSearches)
            {
                if (string.IsNullOrWhiteSpace(savedSearch.Path))
                    continue;

                if (string.IsNullOrWhiteSpace(savedSearch.Term)
                    && (!savedSearch.IncludeContent || string.IsNullOrWhiteSpace(savedSearch.ContentTerm))
                    && !savedSearch.IncludeHidden
                    && !savedSearch.IncludeSystem
                    && !savedSearch.ReadOnlyOnly
                    && !savedSearch.ArchiveOnly
                    && !savedSearch.MinSize.HasValue
                    && !savedSearch.MaxSize.HasValue
                    && !savedSearch.MinDate.HasValue
                    && !savedSearch.MaxDate.HasValue)
                {
                    continue;
                }

                SavedSearches.Add(new SavedSearchItem
                {
                    Name = string.IsNullOrWhiteSpace(savedSearch.Name)
                        ? BuildSavedSearchDisplayName(savedSearch)
                        : savedSearch.Name,
                    SearchPath = savedSearch.Path,
                    SearchTerm = savedSearch.Term,
                    MatchMode = savedSearch.MatchMode,
                    IncludeContent = savedSearch.IncludeContent,
                    ContentSearchTerm = savedSearch.ContentTerm,
                    IncludeHidden = savedSearch.IncludeHidden,
                    IncludeSystem = savedSearch.IncludeSystem,
                    ReadOnlyOnly = savedSearch.ReadOnlyOnly,
                    ArchiveOnly = savedSearch.ArchiveOnly,
                    MinSize = savedSearch.MinSize,
                    MaxSize = savedSearch.MaxSize,
                    MinDate = savedSearch.MinDate,
                    MaxDate = savedSearch.MaxDate
                });
            }
        }
        catch
        {
            // Ignore corrupted saved search persistence.
        }
    }

    private string BuildSavedSearchDisplayName(SavedSearchRecord savedSearch)
    {
        var pathDisplayName = GetDisplayName(savedSearch.Path);
        var criteria = new List<string>();

        if (!string.IsNullOrWhiteSpace(savedSearch.Term))
            criteria.Add(savedSearch.Term);
        if (savedSearch.IncludeContent && !string.IsNullOrWhiteSpace(savedSearch.ContentTerm))
            criteria.Add($"text:{savedSearch.ContentTerm}");
        if (savedSearch.IncludeHidden)
            criteria.Add("hidden");
        if (savedSearch.IncludeSystem)
            criteria.Add("system");
        if (savedSearch.ReadOnlyOnly)
            criteria.Add("read-only");
        if (savedSearch.ArchiveOnly)
            criteria.Add("archive");
        if (savedSearch.MinSize.HasValue)
            criteria.Add($">={savedSearch.MinSize.Value}");
        if (savedSearch.MaxSize.HasValue)
            criteria.Add($"<={savedSearch.MaxSize.Value}");
        if (savedSearch.MinDate.HasValue)
            criteria.Add($"from:{savedSearch.MinDate.Value:yyyy-MM-dd}");
        if (savedSearch.MaxDate.HasValue)
            criteria.Add($"to:{savedSearch.MaxDate.Value:yyyy-MM-dd}");

        var suffix = criteria.Count == 0 ? "Advanced Filter" : string.Join(" | ", criteria);
        return $"{pathDisplayName}: {suffix}";
    }

    private void SaveSavedSearches()
    {
        try
        {
            var path = GetSavedSearchesPath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            var payload = SavedSearches
                .Select(static s => new SavedSearchRecord
                {
                    Name = s.Name,
                    Path = s.SearchPath,
                    Term = s.SearchTerm,
                    MatchMode = s.MatchMode,
                    IncludeContent = s.IncludeContent,
                    ContentTerm = s.ContentSearchTerm,
                    IncludeHidden = s.IncludeHidden,
                    IncludeSystem = s.IncludeSystem,
                    ReadOnlyOnly = s.ReadOnlyOnly,
                    ArchiveOnly = s.ArchiveOnly,
                    MinSize = s.MinSize,
                    MaxSize = s.MaxSize,
                    MinDate = s.MinDate,
                    MaxDate = s.MaxDate
                })
                .ToList();
            File.WriteAllText(path, JsonSerializer.Serialize(payload, IndentedJsonOptions));
        }
        catch
        {
            // Non-critical.
        }
    }

    public void RenameSavedSearch(SavedSearchItem savedSearch, string newName)
    {
        if (savedSearch == null || string.IsNullOrWhiteSpace(newName))
            return;

        savedSearch.Name = newName.Trim();
        OnPropertyChanged(nameof(SavedSearches));
        SaveSavedSearches();
    }

    partial void OnSidebarWidthChanged(double value) { _userSettings.SidebarWidth = value; SaveSettings(); }
    partial void OnPreviewWidthChanged(double value) { _userSettings.PreviewWidth = value; SaveSettings(); }

    private void SaveSettings()
    {
        if (Tabs.Count > 0)
        {
            _userSettings.OpenTabs = Tabs.Select(t => t.CurrentPath).ToList();
            _userSettings.OpenTabItems = Tabs.Select(static t => t.ToPersistedItem()).ToList();
            _userSettings.ActiveTabIndex = ActiveTab != null ? Tabs.IndexOf(ActiveTab) : 0;
        }
        _userSettings.RightPanePath = _rightPaneTab?.CurrentPath ?? string.Empty;
        _userSettings.NamedSessions = NamedSessions.Select(CloneNamedSession).ToList();
        _userSettings.WindowLayouts = WindowLayouts.Select(CloneWindowLayout).ToList();
        _userSettings.FilterHistory = GetFilterHistorySnapshot();
        _userSettings.DetailsColumns = NormalizeDetailsColumnSettings(_userSettings.DetailsColumns);
        _userSettings.ManualSortFolders = NormalizeManualSortFolders(_userSettings.ManualSortFolders);
        if (_settingsService != null)
            _ = _settingsService.SaveAsync(_userSettings);
    }

    partial void OnIsToolbarVisibleChanged(bool value) { _userSettings.ShowToolbar = value; SaveSettings(); }
    partial void OnIsAddressBarVisibleChanged(bool value) { _userSettings.ShowAddressBar = value; SaveSettings(); }
    partial void OnIsAddressBarEditModeChanged(bool value) { _userSettings.AddressBarEditMode = value; SaveSettings(); }
    partial void OnIsStatusBarVisibleChanged(bool value) { _userSettings.ShowStatusBar = value; SaveSettings(); }
    partial void OnIsDrivesVisibleChanged(bool value) { _userSettings.ShowDrives = value; SaveSettings(); }
    partial void OnIsTabsVisibleChanged(bool value) { _userSettings.ShowTabs = value; SaveSettings(); }
    partial void OnIsRecentFoldersVisibleChanged(bool value) { _userSettings.ShowRecentFolders = value; SaveSettings(); }
    partial void OnIsBookmarksVisibleChanged(bool value) { _userSettings.ShowBookmarks = value; SaveSettings(); }
    partial void OnIsBookmarksBarVisibleChanged(bool value) { _userSettings.ShowBookmarksBar = value; SaveSettings(); }
    partial void OnIsSavedSearchesVisibleChanged(bool value) { _userSettings.ShowSavedSearches = value; SaveSettings(); }
    partial void OnIsDropStackVisibleChanged(bool value) { _userSettings.ShowDropStack = value; SaveSettings(); }
    partial void OnIsFoldersVisibleChanged(bool value) { _userSettings.ShowFolders = value; SaveSettings(); }
    partial void OnIsFiltersVisibleChanged(bool value) { _userSettings.ShowFilters = value; SaveSettings(); }
}
