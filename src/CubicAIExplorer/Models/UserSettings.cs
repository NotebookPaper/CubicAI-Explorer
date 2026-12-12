using System.IO;

namespace CubicAIExplorer.Models;

public sealed class UserSettings
{
    public static string GetDefaultNewFileTemplatesPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var fallbackPath = Path.Combine(appData, "CubicAIExplorer", "NewFileTemplates");
        var overridePath = Environment.GetEnvironmentVariable("CUBICAI_NEWFILE_TEMPLATES_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath))
            return Services.PathSecurityHelper.SanitizePathOrFallback(overridePath, fallbackPath);

        return fallbackPath;
    }

    public List<DetailsColumnSetting> DetailsColumns { get; set; } = [];
    public string DefaultViewMode { get; set; } = "Details";
    public bool ShowHiddenFiles { get; set; }
    public string StartupFolder { get; set; } = string.Empty;
    public string NewFileTemplatesPath { get; set; } = GetDefaultNewFileTemplatesPath();
    public bool StartInDualPane { get; set; }
    public bool StartWithPreview { get; set; }
    public bool UseShellContextMenu { get; set; } = true;

    /// <summary>
    /// Version of the default panel arrangement these settings were written with.
    /// Files saved before the original-style layout have no value; see
    /// <see cref="ApplyOriginalLayoutDefaults"/>.
    /// </summary>
    public int LayoutVersion { get; set; } = CurrentLayoutVersion;

    public const int CurrentLayoutVersion = 1;

    /// <summary>
    /// One-time reset to the original CubicExplorer arrangement: Bookmarks and Stack
    /// tabs above Folders, no bookmarks toolbar, no Recent/Searches panels. Everything
    /// stays switchable from the View menu.
    /// </summary>
    public void ApplyOriginalLayoutDefaults()
    {
        ShowFolders = true;
        ShowBookmarks = true;
        ShowFilters = true;
        ShowDropStack = true;
        ShowBookmarksBar = false;
        ShowRecentFolders = false;
        ShowSavedSearches = false;
        AddressBarEditMode = true;
        LayoutVersion = CurrentLayoutVersion;
    }

    // UI Visibility
    public bool ShowToolbar { get; set; } = true;
    public bool ShowAddressBar { get; set; } = true;
    public bool ShowStatusBar { get; set; } = true;
    public bool ShowDrives { get; set; } = true;
    public bool ShowTabs { get; set; } = true;
    public bool ShowRecentFolders { get; set; }
    public bool ShowBookmarks { get; set; } = true;
    public bool ShowBookmarksBar { get; set; }
    public bool ShowSavedSearches { get; set; }
    public bool ShowDropStack { get; set; } = true;
    public bool ShowFolders { get; set; } = true;
    public bool ShowFilters { get; set; } = true;
    public List<ExternalTool> ExternalTools { get; set; } = [];
    public NameMatchMode FilterMatchMode { get; set; } = NameMatchMode.Contains;
    public NameMatchMode SearchMatchMode { get; set; } = NameMatchMode.Contains;
    public bool ClearFilterOnFolderChange { get; set; }
    public List<string> FilterHistory { get; set; } = [];
    public List<ManualSortFolderOrder> ManualSortFolders { get; set; } = [];

    /// <summary>True = path shown as editable text (the original's default); false = breadcrumbs.</summary>
    public bool AddressBarEditMode { get; set; } = true;

    // Window State
    public double SidebarWidth { get; set; } = 241;
    public double PreviewWidth { get; set; } = 300;
    public List<string> OpenTabs { get; set; } = [];
    public List<TabItem> OpenTabItems { get; set; } = [];
    public int ActiveTabIndex { get; set; } = 0;
    public string RightPanePath { get; set; } = string.Empty;
    public List<NamedSession> NamedSessions { get; set; } = [];
    public List<WindowLayout> WindowLayouts { get; set; } = [];
    public string StartupSessionName { get; set; } = string.Empty;
}
