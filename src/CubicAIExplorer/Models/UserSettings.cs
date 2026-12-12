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

    // UI Visibility
    public bool ShowToolbar { get; set; } = true;
    public bool ShowAddressBar { get; set; } = true;
    public bool ShowStatusBar { get; set; } = true;
    public bool ShowDrives { get; set; } = true;
    public bool ShowTabs { get; set; } = true;
    public bool ShowRecentFolders { get; set; } = true;
    public bool ShowBookmarks { get; set; } = true;
    public bool ShowBookmarksBar { get; set; } = true;
    public bool ShowSavedSearches { get; set; } = true;
    public bool ShowDropStack { get; set; }
    public bool ShowFolders { get; set; } = true;
    public List<ExternalTool> ExternalTools { get; set; } = [];
    public NameMatchMode FilterMatchMode { get; set; } = NameMatchMode.Contains;
    public NameMatchMode SearchMatchMode { get; set; } = NameMatchMode.Contains;
    public bool ClearFilterOnFolderChange { get; set; }
    public List<string> FilterHistory { get; set; } = [];
    public List<ManualSortFolderOrder> ManualSortFolders { get; set; } = [];

    public bool AddressBarEditMode { get; set; }

    // Window State
    public double SidebarWidth { get; set; } = 250;
    public double PreviewWidth { get; set; } = 300;
    public List<string> OpenTabs { get; set; } = [];
    public List<TabItem> OpenTabItems { get; set; } = [];
    public int ActiveTabIndex { get; set; } = 0;
    public string RightPanePath { get; set; } = string.Empty;
    public List<NamedSession> NamedSessions { get; set; } = [];
    public List<WindowLayout> WindowLayouts { get; set; } = [];
    public string StartupSessionName { get; set; } = string.Empty;
}
