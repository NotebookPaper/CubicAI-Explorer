using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CubicAIExplorer.Services;

namespace CubicAIExplorer.ViewModels;

public partial class TabViewModel : ObservableObject, IDisposable
{
    private readonly NavigationService _navigation = new();
    private readonly IFileSystemService _fileSystemService;
    private readonly IFileOperationQueueService _fileOperationQueueService;
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    private string _title = "New Tab";

    [ObservableProperty]
    private string _currentPath = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GoBackCommand))]
    [NotifyCanExecuteChangedFor(nameof(GoForwardCommand))]
    private bool _canGoBack;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GoBackCommand))]
    [NotifyCanExecuteChangedFor(nameof(GoForwardCommand))]
    private bool _canGoForward;

    [ObservableProperty]
    private bool _isLocked;

    [ObservableProperty]
    private string _lockedRootPath = string.Empty;

    [ObservableProperty]
    private string _tabColor = string.Empty;

    public Guid Id { get; } = Guid.NewGuid();
    public FileListViewModel FileList { get; }
    public Brush TabHeaderBackground => CreateTabBrush(TabColor, defaultOpacity: 0.22);
    public Brush TabAccentBrush => CreateTabBrush(TabColor, defaultOpacity: 0.9);
    public bool HasTabColor => !string.IsNullOrWhiteSpace(TabColor);
    public event EventHandler<string>? NavigateRequested;

    public TabViewModel(
        IFileSystemService fileSystemService,
        IClipboardService clipboardService,
        IFileOperationQueueService? fileOperationQueueService = null,
        IDialogService? dialogService = null)
    {
        _fileSystemService = fileSystemService;
        _fileOperationQueueService = fileOperationQueueService ?? new FileOperationQueueService();
        _dialogService = dialogService ?? HeadlessDialogService.Instance;
        FileList = new FileListViewModel(fileSystemService, clipboardService, _fileOperationQueueService, _dialogService);
        FileList.NavigateRequested += OnFileListNavigateRequested;
        _navigation.Navigated += OnNavigationServiceNavigated;
    }

    public void NavigateTo(string path)
    {
        _navigation.NavigateTo(path);
    }

    public async Task NavigateToAsync(string path)
    {
        _navigation.NavigateTo(path);
        await FileList.CurrentLoadTask.ConfigureAwait(true);
    }

    public string? PeekBackPath() => _navigation.BackPath;

    public string? PeekForwardPath() => _navigation.ForwardPath;

    // Back / Forward drop-down lists: the folders in each direction, nearest first,
    // and a jump of several entries at once.
    public IReadOnlyList<string> BackHistory => _navigation.BackHistory;

    public IReadOnlyList<string> ForwardHistory => _navigation.ForwardHistory;

    public void GoBackBy(int steps) => _navigation.GoBack(steps);

    public void GoForwardBy(int steps) => _navigation.GoForward(steps);

    public bool AllowsPathWithinLock(string path)
    {
        if (!IsLocked)
            return true;

        var root = LockedRootPath?.TrimEnd('\\') ?? string.Empty;
        if (string.IsNullOrWhiteSpace(root))
            return true;

        var candidate = path.TrimEnd('\\');
        if (string.Equals(candidate, root, StringComparison.OrdinalIgnoreCase))
            return true;

        return candidate.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);
    }

    public void SetLockState(bool isLocked)
    {
        IsLocked = isLocked;
        LockedRootPath = isLocked
            ? (CurrentPath?.TrimEnd('\\') ?? string.Empty)
            : string.Empty;
    }

    public void ApplyPersistedState(Models.TabItem? tabState)
    {
        if (tabState == null)
            return;

        IsLocked = tabState.IsLocked;
        LockedRootPath = tabState.LockedRootPath?.TrimEnd('\\') ?? string.Empty;
        TabColor = tabState.TabColor?.Trim() ?? string.Empty;
    }

    public Models.TabItem ToPersistedItem()
    {
        return new Models.TabItem
        {
            Id = Id,
            Path = CurrentPath,
            Title = Title,
            IsLocked = IsLocked,
            LockedRootPath = LockedRootPath,
            TabColor = TabColor
        };
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void GoBack()
    {
        _navigation.GoBack();
    }

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private void GoForward()
    {
        _navigation.GoForward();
    }

    private void OnNavigated(string path)
    {
        CurrentPath = path;
        Title = _fileSystemService.GetDisplayName(path);
        if (IsLocked && string.IsNullOrWhiteSpace(LockedRootPath))
            LockedRootPath = path.TrimEnd('\\');

        if (Application.Current == null)
        {
            FileList.LoadDirectory(path);
        }
        else
        {
            ObserveNavigationLoad(FileList.LoadDirectoryAsync(path));
        }

        CanGoBack = _navigation.CanGoBack;
        CanGoForward = _navigation.CanGoForward;
    }

    public void Dispose()
    {
        FileList.NavigateRequested -= OnFileListNavigateRequested;
        _navigation.Navigated -= OnNavigationServiceNavigated;
        FileList.Dispose();
    }

    private void OnFileListNavigateRequested(object? sender, string path) => NavigateRequested?.Invoke(this, path);

    private void OnNavigationServiceNavigated(object? sender, string path) => OnNavigated(path);

    private async void ObserveNavigationLoad(Task loadTask)
    {
        try
        {
            await loadTask.ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            FileList.StatusText = $"Load failed: {ex.Message}";
        }
    }

    partial void OnTabColorChanged(string value)
    {
        OnPropertyChanged(nameof(HasTabColor));
        OnPropertyChanged(nameof(TabHeaderBackground));
        OnPropertyChanged(nameof(TabAccentBrush));
    }

    private static Brush CreateTabBrush(string tabColor, double defaultOpacity)
    {
        if (string.IsNullOrWhiteSpace(tabColor))
            return Brushes.Transparent;

        try
        {
            if (ColorConverter.ConvertFromString(tabColor) is Color color)
            {
                color.A = (byte)Math.Clamp((int)Math.Round(255 * defaultOpacity), 0, 255);
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }
        }
        catch
        {
        }

        return Brushes.Transparent;
    }
}
