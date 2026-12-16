using System.IO;
using System.Text.Json;
using System.Windows;
using CubicAIExplorer.Converters;
using CubicAIExplorer.Models;
using CubicAIExplorer.Services;
using CubicAIExplorer.ViewModels;

namespace CubicAIExplorer;

public partial class App : Application
{
    private SingleInstanceService? _singleInstance;
    private SettingsService? _settingsService;
    private BookmarkService? _bookmarkService;
    private MainViewModel? _mainViewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // The smoke test harness instantiates this App class for its XAML
        // resources. Production startup must not run there: it would race the
        // single-instance mutex against a real running instance (shutting the
        // test host down and poking the user's window) and write real AppData.
        if (Environment.GetEnvironmentVariable("CUBICAI_SMOKE_MODE") == "1")
            return;

        InstallCrashHandlers();

        _singleInstance = new SingleInstanceService();
        if (!_singleInstance.TryAcquire())
        {
            SingleInstanceService.SendArgumentsToRunningInstance(e.Args);
            Shutdown();
            return;
        }

        _settingsService = new SettingsService();
        var settings = _settingsService.Load();

        var fileSystemService = new FileSystemService();
        var clipboardService = new ClipboardService();
        var fileOperationQueueService = new FileOperationQueueService();
        _bookmarkService = new BookmarkService();
        var shellIconService = new ShellIconService();
        var dialogService = new WpfDialogService();
        ShellIconConverter.IconService = shellIconService;
        _mainViewModel = new MainViewModel(
            fileSystemService,
            clipboardService,
            _settingsService,
            settings,
            fileOperationQueueService,
            _bookmarkService,
            dialogService);

        var mainWindow = new MainWindow
        {
            DataContext = _mainViewModel
        };

        _singleInstance.ArgumentsReceived += (_, args) =>
        {
            Dispatcher.Invoke(() =>
            {
                mainWindow.Activate();
                var resolvedPath = args.Length > 0 ? fileSystemService.ResolveDirectoryPath(args[0]) : null;
                if (!string.IsNullOrWhiteSpace(resolvedPath))
                {
                    _mainViewModel.NavigateToPath(resolvedPath);
                }
            });
        };

        // Navigate to command-line path if provided
        var startupPath = e.Args.Length > 0 ? fileSystemService.ResolveDirectoryPath(e.Args[0]) : null;
        if (!string.IsNullOrWhiteSpace(startupPath))
        {
            _mainViewModel.NavigateToPath(startupPath);
        }

        // Apply startup preferences
        if (settings.StartInDualPane)
            _mainViewModel.ToggleDualPaneCommand.Execute(null);
        if (settings.StartWithPreview)
            _mainViewModel.TogglePreviewCommand.Execute(null);

        RestoreWindowBounds(mainWindow);
        mainWindow.Closing += (_, _) => SaveWindowBounds(mainWindow);
        mainWindow.Show();
    }

    // Without these any unhandled exception closed the window with no trace of why.
    private void InstallCrashHandlers()
    {
        // UI thread: log, tell the user, and keep running.
        DispatcherUnhandledException += (_, args) =>
        {
            CrashLog.Write("Dispatcher (UI thread) unhandled exception", args.Exception);
            args.Handled = true;
            ShowCrashMessage(args.Exception);
        };

        // Any other thread: the runtime is already terminating, so this can only log.
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            CrashLog.Write(
                $"AppDomain unhandled exception (terminating: {args.IsTerminating})",
                args.ExceptionObject as Exception);

        // A faulted task nobody awaited: never fatal, but worth knowing about.
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            CrashLog.Write("Unobserved task exception", args.Exception);
            args.SetObserved();
        };
    }

    private bool _isShowingCrashMessage;

    private void ShowCrashMessage(Exception exception)
    {
        // An error that repeats (in layout, say) must not stack message boxes: the
        // box pumps messages, so the next failure arrives while this one is open.
        if (_isShowingCrashMessage)
            return;

        _isShowingCrashMessage = true;
        try
        {
            MessageBox.Show(
                $"An unexpected error occurred:\n\n{exception.GetType().Name}: {exception.Message}\n\n" +
                $"CubicAI Explorer will keep running. Details were written to:\n{CrashLog.DefaultPath}",
                "CubicAI Explorer",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch
        {
            // Reporting the error must not raise another one.
        }
        finally
        {
            _isShowingCrashMessage = false;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _mainViewModel?.Dispose();
        _bookmarkService?.Dispose();
        _settingsService?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private static string GetSettingsPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "CubicAIExplorer", "window.json");
    }

    private static void SaveWindowBounds(Window window)
    {
        try
        {
            var bounds = new WindowBounds
            {
                Left = window.Left,
                Top = window.Top,
                Width = window.Width,
                Height = window.Height,
                IsMaximized = window.WindowState == WindowState.Maximized
            };

            var path = GetSettingsPath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(path, JsonSerializer.Serialize(bounds));
        }
        catch
        {
            // Persistence failures should not prevent shutdown.
        }
    }

    private static void RestoreWindowBounds(Window window)
    {
        try
        {
            var path = GetSettingsPath();
            if (!File.Exists(path)) return;

            var json = File.ReadAllText(path);
            var bounds = JsonSerializer.Deserialize<WindowBounds>(json);
            if (bounds == null) return;

            // Validate bounds are within screen area
            var screenWidth = SystemParameters.VirtualScreenWidth;
            var screenHeight = SystemParameters.VirtualScreenHeight;

            if (bounds.Left >= 0 && bounds.Left < screenWidth
                && bounds.Top >= 0 && bounds.Top < screenHeight
                && bounds.Width > 100 && bounds.Height > 100)
            {
                window.Left = bounds.Left;
                window.Top = bounds.Top;
                window.Width = Math.Min(bounds.Width, screenWidth);
                window.Height = Math.Min(bounds.Height, screenHeight);
                window.WindowStartupLocation = WindowStartupLocation.Manual;

                if (bounds.IsMaximized)
                    window.WindowState = WindowState.Maximized;
            }
        }
        catch
        {
            // Fall back to default position.
        }
    }

    private sealed class WindowBounds
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool IsMaximized { get; set; }
    }
}
