using System.IO;
using System.ComponentModel;
using System.Collections.Specialized;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using CubicAIExplorer.Models;
using CubicAIExplorer.Services;
using CubicAIExplorer.ViewModels;
using CubicAIExplorer.Views;

namespace CubicAIExplorer;

public partial class MainWindow : Window
{
    private static readonly DetailsColumnId[] DetailsColumnOrder =
    [
        DetailsColumnId.Name,
        DetailsColumnId.Size,
        DetailsColumnId.Type,
        DetailsColumnId.DateModified,
        DetailsColumnId.Company,
        DetailsColumnId.Version,
        DetailsColumnId.Dimensions,
        DetailsColumnId.Duration
    ];

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    private GridViewColumnHeader? _lastHeaderClicked;
    private ListSortDirection _lastDirection = ListSortDirection.Ascending;
    private GridViewColumnHeader? _lastRightHeaderClicked;
    private ListSortDirection _lastRightDirection = ListSortDirection.Ascending;
    private MainViewModel? _boundViewModel;
    private FileListViewModel? _boundFileListViewModel;
    private FileListViewModel? _boundRightFileListViewModel;
    private FileSystemItem? _inlineRenameItem;
    private FileListViewModel? _inlineRenameFileListViewModel;
    private ListView? _inlineRenameListView;
    private ScrollViewer? _tabHeaderScrollViewer;
    private Button? _tabScrollLeftButton;
    private Button? _tabScrollRightButton;
    private Button? _tabOverflowButton;
    private ContextMenu? _tabOverflowMenu;
    private Point _dragStartPoint;
    private Point _rightPaneDragStartPoint;
    private bool _suppressAutoComplete;
    // Address bar display preference: text mode (the original's default) keeps the
    // path text box permanently visible; breadcrumb mode shows path segments and
    // only swaps the text box in while a path is being typed.
    private bool IsAddressTextMode { get => ViewModel.IsAddressBarEditMode; set => ViewModel.IsAddressBarEditMode = value; }
    private bool _suppressRightPaneAutoComplete;
    private bool _isApplyingDetailsLayout;
    private readonly System.Windows.Threading.DispatcherTimer _bookmarkHoverExpandTimer;
    private TreeViewItem? _bookmarkPendingExpandItem;
    private BookmarkItem? _bookmarkPendingExpandBookmark;

    private const string InternalDragFormat = "CubicAIExplorer_InternalDrag";
    private const string InternalManualReorderFormat = "CubicAIExplorer_ManualReorder";
    private static readonly Brush ActivePaneBrush = CreateFrozenBrush(new SolidColorBrush(Color.FromRgb(0x33, 0x66, 0xAA)));
    private static readonly Brush InactivePaneBrush = CreateFrozenBrush(new SolidColorBrush(Color.FromRgb(0x9F, 0xB7, 0xD6)));
    private static readonly Brush ActiveHeaderGradient = CreateFrozenBrush(
        new LinearGradientBrush(Color.FromRgb(0xF0, 0xF6, 0xFF), Color.FromRgb(0xCF, 0xE0, 0xF8), 90));

    private static Brush CreateFrozenBrush(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    public MainWindow()
    {
        InitializeComponent();
        Title = AppTitle;
        _bookmarkHoverExpandTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(650)
        };
        _bookmarkHoverExpandTimer.Tick += BookmarkHoverExpandTimer_Tick;
        _tabDragHoverTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1000)
        };
        _tabDragHoverTimer.Tick += TabDragHoverTimer_Tick;
        DataContextChanged += MainWindow_DataContextChanged;
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        PreviewMouseDown += MainWindow_PreviewMouseDown;
        Closing += MainWindow_Closing;
        Loaded += MainWindow_Loaded;
        SizeChanged += MainWindow_SizeChanged;
    }

    // Drives plugged in or removed after startup: Windows tells every top-level window
    // (WM_DEVICECHANGE). Several messages come per device, so the refresh waits until
    // they have stopped for a moment. Network drives mapped or disconnected elsewhere are
    // often not announced: those are caught when the window is activated, by comparing
    // the drive letters in use (which asks no drive anything).
    private System.Windows.Threading.DispatcherTimer? _driveRefreshTimer;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        (PresentationSource.FromVisual(this) as HwndSource)?.AddHook(DeviceChangeHook);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (DataContext is MainViewModel viewModel)
            _ = viewModel.RefreshDrivesIfLettersChangedAsync();
    }

    private IntPtr DeviceChangeHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != DriveChange.WM_DEVICECHANGE)
            return IntPtr.Zero;

        var eventCode = (int)(wParam.ToInt64() & 0xFFFF);
        int? deviceType = lParam == IntPtr.Zero ? null : Marshal.ReadInt32(lParam, DriveChange.DeviceTypeOffset);
        if (DriveChange.IsVolumeArrivalOrRemoval(eventCode, deviceType))
        {
            _driveRefreshTimer ??= CreateDriveRefreshTimer();
            _driveRefreshTimer.Stop();
            _driveRefreshTimer.Start();
        }

        return IntPtr.Zero;
    }

    private System.Windows.Threading.DispatcherTimer CreateDriveRefreshTimer()
    {
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (DataContext is MainViewModel viewModel)
                _ = viewModel.RefreshDrivesAsync();
        };
        return timer;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        EnsureTabStripParts();
        QueueTabStripUpdate(scrollActiveIntoView: true);
        QueueFilePaneVisibilityCheck();
        if (IsAddressTextMode)
            ShowAddressTextBox(focus: false);
    }

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        QueueTabStripUpdate(scrollActiveIntoView: false);
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Ctrl+1..5 toggle the panels, in the original's order:
        // Folders, Bookmarks, Quickview, Filters, Stack.
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.D1:
                    ViewModel.IsFoldersVisible = !ViewModel.IsFoldersVisible;
                    e.Handled = true;
                    return;
                case Key.D2:
                    ViewModel.IsBookmarksVisible = !ViewModel.IsBookmarksVisible;
                    e.Handled = true;
                    return;
                case Key.D3:
                    ViewModel.TogglePreviewCommand.Execute(null);
                    e.Handled = true;
                    return;
                case Key.D4:
                    ViewModel.IsFiltersVisible = !ViewModel.IsFiltersVisible;
                    if (ViewModel.IsFiltersVisible)
                    {
                        // The text box only exists once its tab has been laid out.
                        Dispatcher.BeginInvoke(() =>
                        {
                            FilterTextBox.Focus();
                            FilterTextBox.SelectAll();
                        }, System.Windows.Threading.DispatcherPriority.Input);
                    }
                    e.Handled = true;
                    return;
                case Key.D5:
                    ViewModel.IsDropStackVisible = !ViewModel.IsDropStackVisible;
                    e.Handled = true;
                    return;
            }
        }

        // Ctrl+Tab / Ctrl+Shift+Tab: next / previous tab
        if (e.Key == Key.Tab && (Keyboard.Modifiers & ModifierKeys.Control) != 0
            && (Keyboard.Modifiers & ModifierKeys.Alt) == 0)
        {
            SelectAdjacentTab(forward: (Keyboard.Modifiers & ModifierKeys.Shift) == 0);
            e.Handled = true;
            return;
        }

        // Ctrl+PgDn / Ctrl+PgUp: the original's second pair of tab-switching keys
        if ((e.Key == Key.PageDown || e.Key == Key.PageUp) && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SelectAdjacentTab(forward: e.Key == Key.PageDown);
            e.Handled = true;
            return;
        }

        // F11: fullscreen
        if (e.Key == Key.F11 && Keyboard.Modifiers == ModifierKeys.None)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        // Ctrl+L / Alt+D / F4: switch to address bar edit mode
        if ((e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
            || (e.Key == Key.F4 && Keyboard.Modifiers == ModifierKeys.None)
            || ((e.Key == Key.D || e.SystemKey == Key.D) && Keyboard.Modifiers == ModifierKeys.Alt))
        {
            SwitchToEditMode();
            e.Handled = true;
            return;
        }

        // Ctrl+Shift+L: switch to right-pane address edit mode
        if (e.Key == Key.L
            && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)
            && ViewModel.IsDualPaneMode && ViewModel.RightPaneTab != null)
        {
            SwitchToRightPaneAddressEditMode();
            e.Handled = true;
            return;
        }

        // The original's ArrowBrowse default: in Details view, Left goes up a folder
        // and Right enters the selected folder.
        if ((e.Key == Key.Left || e.Key == Key.Right) && Keyboard.Modifiers == ModifierKeys.None
            && (FileListView.IsKeyboardFocusWithin || RightPaneListView.IsKeyboardFocusWithin)
            && Keyboard.FocusedElement is not TextBox
            && ViewModel.CurrentPaneFileList is { ViewMode: "Details" } arrowFileList)
        {
            if (e.Key == Key.Left)
            {
                ViewModel.NavigateUpCommand.Execute(null);
                e.Handled = true;
            }
            else if (arrowFileList.SelectedItem is { ItemType: FileSystemItemType.Directory } folder)
            {
                arrowFileList.OpenItemCommand.Execute(folder);
                e.Handled = true;
            }
            return;
        }

        // Enter: open selected item (only when file list has focus)
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None
            && (FileListView.IsKeyboardFocusWithin || RightPaneListView.IsKeyboardFocusWithin))
        {
            var item = ViewModel.CurrentPaneFileList?.SelectedItem;
            if (item != null)
            {
                ViewModel.CurrentPaneFileList!.OpenItemCommand.Execute(item);
                e.Handled = true;
            }
        }
    }

    // Every key press passes here after the control with the focus has had it and before
    // the window's key bindings (the file commands) get it. A text box takes the editing
    // keys it can use itself; the ones it leaves - F2, Ctrl+D, Ctrl+N, Ctrl+R and whatever
    // else it may decline - stop here instead of renaming, duplicating or creating files.
    // TextBoxKeys lists the few shortcuts that do reach the window while typing.
    private void RootPanel_KeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is not (TextBoxBase or PasswordBox))
            return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (TextBoxKeys.BelongsToTextBox(key, Keyboard.Modifiers))
            e.Handled = true;
    }

    private WindowState _stateBeforeFullscreen;
    private WindowStyle _styleBeforeFullscreen;
    private bool _isFullscreen;

    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _stateBeforeFullscreen = WindowState;
            _styleBeforeFullscreen = WindowStyle;
            // Leave the maximized state first so the borderless window covers the taskbar.
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            _isFullscreen = true;
        }
        else
        {
            WindowStyle = _styleBeforeFullscreen;
            WindowState = WindowState.Normal;
            WindowState = _stateBeforeFullscreen;
            _isFullscreen = false;
        }
    }

    private void MainWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Mouse back / forward buttons walk the folder history.
        if (e.ChangedButton == MouseButton.XButton1)
        {
            ViewModel.GoBackCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.ChangedButton == MouseButton.XButton2)
        {
            ViewModel.GoForwardCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void AddressBar_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (AddressAutoCompletePopup.IsOpen && AutoCompleteList.SelectedItem is string selected)
            {
                AcceptAutoCompleteSuggestion(selected);
            }
            else
            {
                AddressAutoCompletePopup.IsOpen = false;
                ViewModel.NavigateToAddressCommand.Execute(null);
                EndAddressEdit(restoreText: false);
                FocusCurrentFileList();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (AddressAutoCompletePopup.IsOpen)
            {
                AddressAutoCompletePopup.IsOpen = false;
            }
            else
            {
                EndAddressEdit(restoreText: true);
                FocusCurrentFileList();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Down && AddressAutoCompletePopup.IsOpen)
        {
            AutoCompleteList.SelectedIndex = Math.Min(
                AutoCompleteList.SelectedIndex + 1,
                AutoCompleteList.Items.Count - 1);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && AddressAutoCompletePopup.IsOpen)
        {
            AutoCompleteList.SelectedIndex = Math.Max(AutoCompleteList.SelectedIndex - 1, 0);
            e.Handled = true;
        }
        else if (e.Key == Key.Tab && AddressAutoCompletePopup.IsOpen
            && AutoCompleteList.SelectedItem is string tabSelected)
        {
            // Tab fills the path and continues drilling (appends \ and shows subdirectories)
            var path = tabSelected.TrimEnd('\\') + "\\";
            _suppressAutoComplete = true;
            ViewModel.AddressBarText = path;
            AddressBar.CaretIndex = path.Length;
            _suppressAutoComplete = false;
            ViewModel.UpdateAddressSuggestions();
            AddressAutoCompletePopup.IsOpen = ViewModel.IsAddressSuggestionsOpen;
            e.Handled = true;
        }
    }

    private void AddressBar_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressAutoComplete) return;

        // Suggestions are for typing only. In text mode the box also shows the current
        // folder, so every navigation changes its text; that must not pop the list open.
        if (!AddressBar.IsKeyboardFocused || AddressBar.Text == ViewModel.CurrentPanePath)
        {
            AddressAutoCompletePopup.IsOpen = false;
            return;
        }

        ViewModel.UpdateAddressSuggestions();
        AddressAutoCompletePopup.IsOpen = ViewModel.IsAddressSuggestionsOpen;
        if (AddressAutoCompletePopup.IsOpen && AutoCompleteList.Items.Count > 0)
            AutoCompleteList.SelectedIndex = 0;
    }

    private void AutoComplete_Select(object sender, MouseButtonEventArgs e)
    {
        if (AutoCompleteList.SelectedItem is string path)
        {
            AcceptAutoCompleteSuggestion(path);
        }
    }

    private void AcceptAutoCompleteSuggestion(string path)
    {
        _suppressAutoComplete = true;
        ViewModel.AddressBarText = path;
        AddressBar.CaretIndex = path.Length;
        _suppressAutoComplete = false;
        AddressAutoCompletePopup.IsOpen = false;

        ViewModel.NavigateCurrentPaneToPath(path);
        EndAddressEdit(restoreText: false);
    }

    private void AddressBar_LostFocus(object sender, RoutedEventArgs e)
    {
        if (AddressAutoCompletePopup.IsMouseOver) return;

        // Switching to another application is not leaving the box: focus comes back
        // to it with the window, and the half-typed path should still be there.
        if (e is KeyboardFocusChangedEventArgs { NewFocus: null }) return;

        // Leaving the box abandons whatever was typed. Focus is never pulled back:
        // text mode used to re-focus the address bar on every focus change, which
        // trapped the keyboard there until Enter or Esc.
        EndAddressEdit(restoreText: true);
    }

    private void AddressBarGo_Click(object sender, RoutedEventArgs e)
    {
        // Runs before the button's navigate command; just closes a temporary edit.
        EndAddressEdit(restoreText: false);
    }

    private void SwitchToBreadcrumb_Click(object sender, RoutedEventArgs e)
    {
        IsAddressTextMode = false;
        EndAddressEdit(restoreText: true);
    }

    private void BreadcrumbBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        // Triple-click anywhere on the breadcrumb bar (even on a segment button)
        // switches to edit mode with the full path selected for easy copying.
        if (e.ClickCount >= 3)
        {
            SwitchToEditMode();
            // Defer SelectAll so it runs after the TextBox processes the click event
            Dispatcher.BeginInvoke(() => AddressBar.SelectAll(),
                System.Windows.Threading.DispatcherPriority.Input);
            e.Handled = true;
            return;
        }

        // Any click in the breadcrumb chrome that is not on an actual button should
        // switch to editable path mode so the full path can be copied/pasted quickly.
        if (FindVisualParent<System.Windows.Controls.Button>(e.OriginalSource as DependencyObject) != null)
            return;

        SwitchToEditMode();
        e.Handled = true;
    }

    private void BreadcrumbSegment_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string path)
        {
            ViewModel.NavigateCurrentPaneToPath(path);
        }
    }

    private async void BreadcrumbDropdownButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button
            || button.DataContext is not BreadcrumbSegment segment
            || button.ContextMenu is not ContextMenu menu)
        {
            return;
        }

        menu.PlacementTarget = button;
        menu.IsOpen = true;
        await ViewModel.LoadBreadcrumbDropdownAsync(segment);
        e.Handled = true;
    }

    private void BreadcrumbDropdownItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem menuItem
            && menuItem.DataContext is BreadcrumbDropdownItem item)
        {
            ViewModel.NavigateBreadcrumbDropdownItem(item);
            e.Handled = true;
        }
    }

    private void SwitchToEditMode_Click(object sender, RoutedEventArgs e)
    {
        IsAddressTextMode = true;
        ShowAddressTextBox(focus: true);
    }

    private void AddressBar_GotFocus(object sender, RoutedEventArgs e)
    {
        AddressBar.SelectAll();
    }

    private void AddressBar_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount >= 3 && e.ChangedButton == MouseButton.Left)
        {
            AddressBar.SelectAll();
            e.Handled = true;
        }
    }

    /// <summary>Starts typing a path (Alt+D, Ctrl+L, click on the breadcrumb chrome).</summary>
    private void SwitchToEditMode() => ShowAddressTextBox(focus: true);

    private void ShowAddressTextBox(bool focus)
    {
        BreadcrumbBar.Visibility = Visibility.Collapsed;
        AddressBarPanel.Visibility = Visibility.Visible;
        if (focus)
        {
            AddressBar.Focus();
            AddressBar.SelectAll();
        }
    }

    /// <summary>
    /// Finishes a path edit. In breadcrumb mode the segments come back; in text mode
    /// the box stays, optionally reset to the current folder.
    /// </summary>
    private void EndAddressEdit(bool restoreText)
    {
        AddressAutoCompletePopup.IsOpen = false;

        if (!IsAddressTextMode)
        {
            AddressBarPanel.Visibility = Visibility.Collapsed;
            BreadcrumbBar.Visibility = Visibility.Visible;
        }

        if (restoreText && ViewModel.AddressBarText != ViewModel.CurrentPanePath)
        {
            _suppressAutoComplete = true;
            ViewModel.AddressBarText = ViewModel.CurrentPanePath;
            _suppressAutoComplete = false;
        }
    }

    private void FocusCurrentFileList()
    {
        if (ViewModel.IsDualPaneMode && ViewModel.IsRightPaneActive)
            RightPaneListView.Focus();
        else
            FileListView.Focus();
    }

    private void SwitchToRightPaneAddressEditMode()
    {
        ViewModel.ActivateRightPane();
        RightPaneAddressDisplay.Visibility = Visibility.Collapsed;
        RightPaneStatusBlock.Visibility = Visibility.Collapsed;
        RightPaneAddressEditorPanel.Visibility = Visibility.Visible;
        RightPaneAddressBox.Focus();
        RightPaneAddressBox.SelectAll();
    }

    private void ExitRightPaneAddressEditMode()
    {
        RightPaneAutoCompletePopup.IsOpen = false;
        RightPaneAddressEditorPanel.Visibility = Visibility.Collapsed;
        RightPaneAddressDisplay.Visibility = Visibility.Visible;
        RightPaneStatusBlock.Visibility = Visibility.Visible;
    }

    private void CommitRightPaneAddressEdit()
    {
        RightPaneAutoCompletePopup.IsOpen = false;
        ViewModel.ActivateRightPane();
        ViewModel.NavigateCurrentPaneToPath(ViewModel.RightPaneAddressText);
        ExitRightPaneAddressEditMode();
        RightPaneListView.Focus();
    }

    private void CancelRightPaneAddressEdit()
    {
        ViewModel.RightPaneAddressText = ViewModel.RightPaneTab?.CurrentPath ?? string.Empty;
        ExitRightPaneAddressEditMode();
    }

    private void RecentFolders_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.ListBox lb
            && lb.SelectedItem is Models.RecentFolderItem recent)
        {
            ViewModel.NavigateCurrentPaneToPath(recent.FullPath);
            EndAddressEdit(restoreText: false);
            lb.SelectedItem = null; // Reset selection so clicking the same item again works
        }
    }

    private void RecentFolders_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (sender is not ListBox { SelectedItem: RecentFolderItem recent }) return;

        ViewModel.NavigateCurrentPaneToPath(recent.FullPath);
        e.Handled = true;
    }

    private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ViewModel.ExecuteSearchCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ViewModel.CloseSearchCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void RightPaneHeader_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (RightPaneAddressEditorPanel.Visibility == Visibility.Visible)
            return;

        ViewModel.ActivateRightPane();
        if (e.ClickCount >= 2)
        {
            SwitchToRightPaneAddressEditMode();
        }
        else
        {
            RightPaneListView.Focus();
        }
        e.Handled = true;
    }

    private void RightPaneAddressBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (RightPaneAutoCompletePopup.IsOpen && RightPaneAutoCompleteList.SelectedItem is string selected)
            {
                AcceptRightPaneAutoCompleteSuggestion(selected);
            }
            else
            {
                CommitRightPaneAddressEdit();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (RightPaneAutoCompletePopup.IsOpen)
            {
                RightPaneAutoCompletePopup.IsOpen = false;
            }
            else
            {
                CancelRightPaneAddressEdit();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Down && RightPaneAutoCompletePopup.IsOpen)
        {
            RightPaneAutoCompleteList.SelectedIndex = Math.Min(
                RightPaneAutoCompleteList.SelectedIndex + 1,
                RightPaneAutoCompleteList.Items.Count - 1);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && RightPaneAutoCompletePopup.IsOpen)
        {
            RightPaneAutoCompleteList.SelectedIndex = Math.Max(
                RightPaneAutoCompleteList.SelectedIndex - 1, 0);
            e.Handled = true;
        }
        else if (e.Key == Key.Tab && RightPaneAutoCompletePopup.IsOpen
            && RightPaneAutoCompleteList.SelectedItem is string tabSelected)
        {
            // Tab fills the path and continues drilling
            var path = tabSelected.TrimEnd('\\') + "\\";
            _suppressRightPaneAutoComplete = true;
            ViewModel.RightPaneAddressText = path;
            RightPaneAddressBox.CaretIndex = path.Length;
            _suppressRightPaneAutoComplete = false;
            ViewModel.UpdateRightPaneAddressSuggestions();
            RightPaneAutoCompletePopup.IsOpen = ViewModel.IsRightPaneSuggestionsOpen;
            e.Handled = true;
        }
    }

    private void RightPaneAddressBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressRightPaneAutoComplete) return;
        ViewModel.UpdateRightPaneAddressSuggestions();
        RightPaneAutoCompletePopup.IsOpen = ViewModel.IsRightPaneSuggestionsOpen;
        if (RightPaneAutoCompletePopup.IsOpen && RightPaneAutoCompleteList.Items.Count > 0)
            RightPaneAutoCompleteList.SelectedIndex = 0;
    }

    private void RightPaneAutoComplete_Select(object sender, MouseButtonEventArgs e)
    {
        if (RightPaneAutoCompleteList.SelectedItem is string path)
        {
            AcceptRightPaneAutoCompleteSuggestion(path);
        }
    }

    private void AcceptRightPaneAutoCompleteSuggestion(string path)
    {
        _suppressRightPaneAutoComplete = true;
        ViewModel.RightPaneAddressText = path;
        RightPaneAddressBox.CaretIndex = path.Length;
        _suppressRightPaneAutoComplete = false;
        RightPaneAutoCompletePopup.IsOpen = false;

        ViewModel.ActivateRightPane();
        ViewModel.NavigateCurrentPaneToPath(path);
        ExitRightPaneAddressEditMode();
        RightPaneListView.Focus();
    }

    private void RightPaneAddressBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (RightPaneAddressEditorPanel.IsKeyboardFocusWithin
            || RightPaneAutoCompletePopup.IsMouseOver)
            return;

        CancelRightPaneAddressEdit();
    }

    private void RightPaneAddressGo_Click(object sender, RoutedEventArgs e)
    {
        CommitRightPaneAddressEdit();
    }

    private bool _suppressFolderTreeNavigation;
    private bool _suppressBookmarkNavigation;

    private void TreeViewItem_Selected(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TreeViewItem item && item.DataContext is FolderTreeNodeViewModel node)
        {
            if (!node.IsPlaceholder
                && !_suppressFolderTreeNavigation
                && Mouse.RightButton != MouseButtonState.Pressed)
            {
                ViewModel.SelectTreeNode(node);
            }
            e.Handled = true;
        }
    }

    private void BookmarkItem_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is TreeViewItem item && item.DataContext is BookmarkItem bookmark)
        {
            if (!bookmark.IsFolder || !string.IsNullOrWhiteSpace(bookmark.Path))
            {
                ViewModel.OpenBookmarkCommand.Execute(bookmark);
                e.Handled = true;
            }
        }
    }

    private void BookmarkItem_Selected(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TreeViewItem item && item.DataContext is BookmarkItem bookmark)
        {
            ViewModel.SelectedBookmark = bookmark;
            // A left click is acted on at mouse-up (BookmarkTree_PreviewMouseLeftButtonUp), where
            // Alt+click and a drag-reorder can be told apart from a plain click. Navigating here
            // as well would browse the current tab before Alt+click opens its new tab.
            if (!_suppressBookmarkNavigation
                && Mouse.LeftButton != MouseButtonState.Pressed
                && Mouse.RightButton != MouseButtonState.Pressed
                && !string.IsNullOrWhiteSpace(bookmark.Path))
            {
                ViewModel.NavigateBookmarkCommand.Execute(bookmark);
            }
            e.Handled = true;
        }
    }

    private void FolderTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var treeItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (treeItem?.DataContext is not FolderTreeNodeViewModel node)
            return;
        if (node.IsPlaceholder)
            return;

        _suppressFolderTreeNavigation = true;
        treeItem.IsSelected = true;
        ViewModel.SelectedTreeNode = node;
        _suppressFolderTreeNavigation = false;
    }

    // Middle-click a folder in the tree: open it in a new tab, as the original does.
    private void FolderTree_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle) return;
        var treeItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (treeItem?.DataContext is FolderTreeNodeViewModel { IsPlaceholder: false } node
            && !string.IsNullOrWhiteSpace(node.FullPath))
        {
            ViewModel.OpenPathInNewTab(node.FullPath);
            e.Handled = true;
        }
    }

    private void BookmarkBarButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: BookmarkItem bookmark })
        {
            ViewModel.OpenBookmarkCommand.Execute(bookmark);
            e.Handled = true;
        }
    }

    private void BookmarkBarOpen_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetBookmarkBarContextBookmark(sender, out var bookmark))
        {
            ViewModel.OpenBookmarkCommand.Execute(bookmark);
            e.Handled = true;
        }
    }

    private void BookmarkBarOpenInNewTab_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetBookmarkBarContextBookmark(sender, out var bookmark))
        {
            ViewModel.OpenBookmarkInNewTabCommand.Execute(bookmark);
            e.Handled = true;
        }
    }

    private void BookmarkBarRename_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetBookmarkBarContextBookmark(sender, out var bookmark))
        {
            ViewModel.RenameBookmarkCommand.Execute(bookmark);
            e.Handled = true;
        }
    }

    private void BookmarkBarDelete_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetBookmarkBarContextBookmark(sender, out var bookmark))
        {
            ViewModel.RemoveBookmarkCommand.Execute(bookmark);
            e.Handled = true;
        }
    }

    private static bool TryGetBookmarkBarContextBookmark(object sender, out BookmarkItem? bookmark)
    {
        bookmark = (sender as FrameworkElement)?.DataContext as BookmarkItem;
        if (bookmark != null)
            return true;

        if (sender is MenuItem { Parent: ContextMenu { PlacementTarget: FrameworkElement target } })
        {
            bookmark = target.DataContext as BookmarkItem;
            return bookmark != null;
        }

        return false;
    }

    // --- Middle-click support ---

    private void BookmarkTree_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle) return;
        var treeItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (treeItem?.DataContext is BookmarkItem bookmark && !string.IsNullOrWhiteSpace(bookmark.Path))
        {
            ViewModel.OpenBookmarkInNewTabCommand.Execute(bookmark);
            e.Handled = true;
        }
    }

    private void BookmarkBar_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle &&
            sender is Button { DataContext: BookmarkItem bookmark } &&
            !string.IsNullOrWhiteSpace(bookmark.Path))
        {
            ViewModel.OpenBookmarkInNewTabCommand.Execute(bookmark);
            e.Handled = true;
        }
    }

    // --- Bookmark tree keyboard shortcuts ---

    private void BookmarkTree_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && ViewModel.SelectedBookmark != null)
        {
            ViewModel.RemoveBookmarkCommand.Execute(ViewModel.SelectedBookmark);
            e.Handled = true;
        }
        else if (e.Key == Key.F2 && ViewModel.SelectedBookmark != null)
        {
            ViewModel.RenameBookmarkCommand.Execute(ViewModel.SelectedBookmark);
            e.Handled = true;
        }
    }

    // --- Bookmarks bar drag reorder ---

    private Point _bookmarkBarDragStart;
    private BookmarkItem? _bookmarkBarDragItem;

    private void BookmarkBar_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Button { DataContext: BookmarkItem bookmark })
        {
            _bookmarkBarDragStart = e.GetPosition(BookmarksBarDropZone);
            _bookmarkBarDragItem = bookmark;
        }
    }

    private void BookmarkBar_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _bookmarkBarDragItem == null)
            return;

        var pos = e.GetPosition(BookmarksBarDropZone);
        var delta = pos - _bookmarkBarDragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var data = new DataObject();
        data.SetData("BookmarkBarItem", _bookmarkBarDragItem);
        var dragItem = _bookmarkBarDragItem;
        _bookmarkBarDragItem = null;
        DragDrop.DoDragDrop((DependencyObject)sender, data, DragDropEffects.Move);
    }

    private void BookmarkTree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _bookmarkDragStart = e.GetPosition(BookmarkTree);
        var treeItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        _bookmarkClickedItem = treeItem?.DataContext as BookmarkItem;
        _isBookmarkMouseDragging = false;
    }

    private Point _bookmarkDragStart;
    private BookmarkItem? _bookmarkClickedItem;
    private bool _isBookmarkMouseDragging;

    private void BookmarkTree_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _bookmarkClickedItem == null) return;

        var pos = e.GetPosition(BookmarkTree);
        var delta = pos - _bookmarkDragStart;
        if (!_isBookmarkMouseDragging
            && Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        if (!_isBookmarkMouseDragging)
        {
            _isBookmarkMouseDragging = true;
            BookmarkTree.CaptureMouse();
        }

        var dropTarget = ResolveBookmarkDropTarget(pos);
        UpdateBookmarkHoverExpand(dropTarget);
        ViewModel.UpdateBookmarkDragFeedback(_bookmarkClickedItem, dropTarget.Target, dropTarget.Placement);

        e.Handled = true;
    }

    private void BookmarkTree_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isBookmarkMouseDragging && _bookmarkClickedItem != null)
        {
            var dropTarget = ResolveBookmarkDropTarget(e.GetPosition(BookmarkTree));

            if (ViewModel.CanDropBookmark(_bookmarkClickedItem, dropTarget.Target, dropTarget.Placement))
            {
                ViewModel.MoveBookmark(_bookmarkClickedItem, dropTarget.Target, dropTarget.Placement);
            }

            e.Handled = true;
        }
        else if (_bookmarkClickedItem is { TargetIsFile: false } clicked
                 && !string.IsNullOrWhiteSpace(clicked.Path)
                 && FindVisualParent<System.Windows.Controls.Primitives.ToggleButton>(e.OriginalSource as DependencyObject) == null)
        {
            // The original's SingleClickMode default: one click on a folder bookmark browses
            // to it, Alt+click opens it in a new tab. File bookmarks still need a double-click.
            if (Keyboard.Modifiers == ModifierKeys.None)
                ViewModel.OpenBookmarkCommand.Execute(clicked);
            else if (Keyboard.Modifiers == ModifierKeys.Alt)
                ViewModel.OpenBookmarkInNewTabCommand.Execute(clicked);
        }

        CancelBookmarkMouseDrag();
    }

    private void BookmarkTree_MouseLeave(object sender, MouseEventArgs e)
    {
        // Don't interfere if a context menu is open
        if (BookmarkTree.ContextMenu?.IsOpen == true)
            return;
        // Also check any TreeViewItem context menus
        var focused = Keyboard.FocusedElement as FrameworkElement;
        if (focused is MenuItem)
            return;
        // Don't cancel if we have capture — we're still dragging
        if (!BookmarkTree.IsMouseCaptured)
            CancelBookmarkMouseDrag();
    }

    private void CancelBookmarkMouseDrag()
    {
        if (_isBookmarkMouseDragging)
            BookmarkTree.ReleaseMouseCapture();
        ResetBookmarkHoverExpand();
        _isBookmarkMouseDragging = false;
        _bookmarkClickedItem = null;
        ViewModel.ClearBookmarkDragFeedback();
    }

    // DragOver/Drop still needed for external drops (e.g., folders from folder tree)
    private void BookmarkTree_DragOver(object sender, DragEventArgs e)
    {
        if (GetDroppedDirectories(e).Any())
        {
            e.Effects = DragDropEffects.Copy;
            var dropTarget = ResolveBookmarkDropTarget(e.GetPosition(BookmarkTree));
            UpdateBookmarkHoverExpand(dropTarget);
            ViewModel.UpdateBookmarkDragFeedback(null, dropTarget.Target, dropTarget.Placement, isExternalDrop: true);
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void BookmarkTree_DragLeave(object sender, DragEventArgs e)
    {
        ViewModel.ClearBookmarkDragFeedback();
        ResetBookmarkHoverExpand();
        e.Handled = true;
    }

    private void BookmarkTree_Drop(object sender, DragEventArgs e)
    {
        var dropTarget = ResolveBookmarkDropTarget(e.GetPosition(BookmarkTree));

        foreach (var path in GetDroppedDirectories(e))
            ViewModel.AddBookmarkFromPath(path, dropTarget.Target, dropTarget.Placement);

        ViewModel.ClearBookmarkDragFeedback();
        ResetBookmarkHoverExpand();
        e.Handled = true;
    }

    private void BookmarkHoverExpandTimer_Tick(object? sender, EventArgs e)
    {
        _bookmarkHoverExpandTimer.Stop();
        if (_bookmarkPendingExpandItem?.DataContext == _bookmarkPendingExpandBookmark
            && _bookmarkPendingExpandBookmark is { IsFolder: true, IsExpanded: false })
        {
            _bookmarkPendingExpandBookmark.IsExpanded = true;
        }
    }

    private void UpdateBookmarkHoverExpand((BookmarkItem? Target, BookmarkDropPlacement Placement, TreeViewItem? Container) dropTarget)
    {
        if (dropTarget.Placement == BookmarkDropPlacement.Into
            && dropTarget.Target is { IsFolder: true, IsExpanded: false }
            && dropTarget.Container != null)
        {
            if (_bookmarkPendingExpandBookmark == dropTarget.Target)
                return;

            _bookmarkPendingExpandBookmark = dropTarget.Target;
            _bookmarkPendingExpandItem = dropTarget.Container;
            _bookmarkHoverExpandTimer.Stop();
            _bookmarkHoverExpandTimer.Start();
            return;
        }

        ResetBookmarkHoverExpand();
    }

    private void ResetBookmarkHoverExpand()
    {
        _bookmarkHoverExpandTimer.Stop();
        _bookmarkPendingExpandBookmark = null;
        _bookmarkPendingExpandItem = null;
    }

    private (BookmarkItem? Target, BookmarkDropPlacement Placement, TreeViewItem? Container) ResolveBookmarkDropTarget(Point position)
    {
        // Mouse capture during internal bookmark drags can cause InputHitTest to
        // resolve the TreeView itself instead of the row under the pointer.
        var hit = VisualTreeHelper.HitTest(BookmarkTree, position)?.VisualHit;
        var targetItem = hit != null ? FindVisualParent<TreeViewItem>(hit) : null;
        var target = targetItem?.DataContext as BookmarkItem;
        if (targetItem == null || target == null)
            return (null, BookmarkDropPlacement.Root, null);

        var relativePosition = position;
        if (targetItem.IsVisible)
            relativePosition = BookmarkTree.TranslatePoint(position, targetItem);

        // A TreeViewItem's ActualHeight includes its entire expanded subtree, not
        // just the header row. Using it for the drop-zone math would make Into/After
        // unreachable on expanded folders, so measure only the header row's height.
        var rowHeight = GetTreeViewItemHeaderHeight(targetItem);

        if (target.IsFolder)
        {
            var topZone = rowHeight * 0.25;
            var bottomZone = rowHeight * 0.75;
            if (relativePosition.Y < topZone)
                return (target, BookmarkDropPlacement.Before, targetItem);
            if (relativePosition.Y <= bottomZone)
                return (target, BookmarkDropPlacement.Into, targetItem);
            return (target, BookmarkDropPlacement.After, targetItem);
        }

        // Non-folder items: top half = before, bottom half = after
        if (relativePosition.Y < rowHeight * 0.5)
            return (target, BookmarkDropPlacement.Before, targetItem);
        return (target, BookmarkDropPlacement.After, targetItem);
    }

    // Returns the height of a TreeViewItem's header row alone, excluding any
    // expanded child rows that ActualHeight would otherwise fold in.
    private static double GetTreeViewItemHeaderHeight(TreeViewItem item)
    {
        if (item.Template?.FindName("PART_Header", item) is FrameworkElement header
            && header.ActualHeight > 0)
        {
            return header.ActualHeight;
        }

        // Collapsed folders and leaves have no child rows, so ActualHeight is
        // already just the header; fall back to it when the part isn't found.
        return item.ActualHeight;
    }

    private void ImportBookmarks_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import Bookmarks",
            Filter = "Cubic Explorer Bookmarks (*.xml)|*.xml|JSON Bookmarks (*.json)|*.json|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            ViewModel.ImportBookmarksCommand.Execute(dialog.FileName);
        }
    }

    private void ExportBookmarks_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Bookmarks",
            Filter = "JSON Bookmarks (*.json)|*.json|All Files (*.*)|*.*",
            FileName = "bookmarks.json"
        };

        if (dialog.ShowDialog(this) == true)
        {
            ViewModel.ExportBookmarksCommand.Execute(dialog.FileName);
        }
    }

    private void SavedSearchList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel.SelectedSavedSearch is { } savedSearch)
            ViewModel.RunSavedSearchCommand.Execute(savedSearch);
    }

    private void SavedSearchList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Keep selection for context actions; execution is explicit via Enter, double-click, or the context menu.
    }

    private void SavedSearchList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ViewModel.SelectedSavedSearch is { } savedSearch)
        {
            ViewModel.RunSavedSearchCommand.Execute(savedSearch);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Delete && ViewModel.SelectedSavedSearch is { } selected)
        {
            ViewModel.RemoveSavedSearchCommand.Execute(selected);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F2 && ViewModel.SelectedSavedSearch is { } renameTarget)
        {
            ViewModel.RenameSavedSearchCommand.Execute(renameTarget);
            e.Handled = true;
        }
    }

    private void FileList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        ViewModel.ActivateLeftPane();
        HandleFileListDoubleClick(ViewModel.ActiveTab?.FileList, e);
    }

    // Double-click opens the item under the pointer. On empty space it goes up one
    // folder (the original's FolderUpOnDblClick); on a column header, scroll bar or
    // group header it does nothing, so resizing a column never opens the selection.
    private void HandleFileListDoubleClick(FileListViewModel? fileList, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        var source = e.OriginalSource as DependencyObject;
        if (FindVisualParent<ListViewItem>(source) != null)
        {
            OpenSelectedInPane(fileList);
            return;
        }

        if (FindVisualParent<GridViewColumnHeader>(source) != null
            || FindVisualParent<ScrollBar>(source) != null
            || FindVisualParent<GroupItem>(source) != null)
        {
            return;
        }

        if (fileList is { IsShowingSearchResults: false })
            ViewModel.NavigateUpCommand.Execute(null);
    }

    private void FileList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ViewModel.ActivateLeftPane();
        _dragStartPoint = e.GetPosition(FileListView);
        _dragStartedOnItem = FindVisualParent<ListViewItem>(e.OriginalSource as DependencyObject) != null;
        KeepSelectionForDrag(FileListView, e);
    }

    private void FileList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        CollapseSelectionAfterClick(FileListView);
    }

    private void FileList_MouseMove(object sender, MouseEventArgs e)
    {
        TryInitiateDrag(e, FileListView, _dragStartPoint, ViewModel.ActiveTab?.FileList);
    }

    private void FileList_DragEnter(object sender, DragEventArgs e)
    {
        UpdateDragEffects(e, ViewModel.ActiveTab?.FileList);
    }

    private void FileList_DragOver(object sender, DragEventArgs e)
    {
        UpdateDragEffects(e, ViewModel.ActiveTab?.FileList);
    }

    private void FileList_Drop(object sender, DragEventArgs e)
    {
        HandleDrop(e, ViewModel.ActiveTab?.FileList);
    }

    private void FileListHeader_Click(object sender, RoutedEventArgs e)
    {
        SortListViewColumn(FileListView, e, ref _lastHeaderClicked, ref _lastDirection);
    }

    private void RightPaneHeader_Click(object sender, RoutedEventArgs e)
    {
        SortListViewColumn(RightPaneListView, e, ref _lastRightHeaderClicked, ref _lastRightDirection);
    }

    private void SortListViewColumn(
        ListView listView,
        RoutedEventArgs e,
        ref GridViewColumnHeader? lastHeaderClicked,
        ref ListSortDirection lastDirection)
    {
        if (e.OriginalSource is not GridViewColumnHeader header)
            return;
        if (header.Role == GridViewColumnHeaderRole.Padding)
            return;

        var fileList = GetPaneFileListViewModel(listView);
        if (fileList == null)
            return;

        var headerText = header.Content?.ToString()?.TrimEnd(" \u25B2\u25BC".ToCharArray()) ?? string.Empty;
        var sortMode = headerText switch
        {
            "Name" => FileListSortMode.Name,
            "Size" => FileListSortMode.Size,
            "Item type" => FileListSortMode.Type,
            "Date modified" => FileListSortMode.DateModified,
            "Company" => FileListSortMode.Company,
            "Version" => FileListSortMode.Version,
            "Dimensions" => FileListSortMode.Dimensions,
            "Duration" => FileListSortMode.Duration,
            _ => (FileListSortMode?)null
        };

        if (sortMode == null)
            return;

        fileList.ToggleSort(sortMode.Value);
        ApplyGrouping(listView, fileList);
        UpdateSortIndicators(listView, fileList);

        lastHeaderClicked = header;
        lastDirection = fileList.IsSortDescending ? ListSortDirection.Descending : ListSortDirection.Ascending;
    }

    private void FileList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel.ActivateLeftPane();
        SyncSelection(FileListView, ViewModel.ActiveTab?.FileList);
    }

    private void FileList_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        ViewModel.ActivateLeftPane();
    }

    private void FolderTree_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (FolderTree.SelectedItem is not FolderTreeNodeViewModel node || node.IsPlaceholder || string.IsNullOrWhiteSpace(node.FullPath))
        {
            e.Handled = true;
            return;
        }

        if (ViewModel.CurrentSettings.UseShellContextMenu)
        {
            if (ShowShellContextMenuForPaths(new List<string> { node.FullPath }, ViewModel.ActiveTab?.FileList))
            {
                e.Handled = true;
                return;
            }
        }
    }

    private void BookmarkTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var treeItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (treeItem == null || treeItem.DataContext is not BookmarkItem bookmark)
            return;

        // Select without navigating
        _suppressBookmarkNavigation = true;
        treeItem.IsSelected = true;
        ViewModel.SelectedBookmark = bookmark;
        _suppressBookmarkNavigation = false;
    }

    private void BookmarkTree_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        // The original shows its own bookmark menu here (UseSystemPopupMenu is off by
        // default), never the shell menu: Rename/Delete/Add Category must stay reachable
        // for bookmarks whose target exists. Right-clicking empty space falls through to
        // the tree's background menu.
        var overItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject) != null;
        if (overItem && BookmarkTree.SelectedItem is not BookmarkItem)
            e.Handled = true;
    }

    private void FileList_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        ViewModel.ActivateLeftPane();

        if (ViewModel.CurrentSettings.UseShellContextMenu)
        {
            if (ShowShellContextMenu(FileListView, ViewModel.ActiveTab?.FileList, e))
            {
                e.Handled = true;
                return;
            }
        }

        ConfigureContextMenu(e, ViewModel.ActiveTab?.FileList,
            OpenMenuItem, BrowseArchiveMenuItem, ItemSeparator1, CutMenuItem, CopyMenuItem, ItemSeparator2,
            DeleteMenuItem, RenameMenuItem, NewMenuItem, OpenWithToolsMenuItem, RefreshMenuItem,
            PasteMenuItem, ExtractArchiveMenuItem, PropertiesSeparator, PropertiesMenuItem, OpenInExplorerMenuItem);
    }

    private void RightPane_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        ViewModel.ActivateRightPane();

        if (ViewModel.CurrentSettings.UseShellContextMenu)
        {
            if (ShowShellContextMenu(RightPaneListView, ViewModel.RightPaneTab?.FileList, e))
            {
                e.Handled = true;
                return;
            }
        }

        ConfigureContextMenu(e, ViewModel.RightPaneTab?.FileList,
            RightOpenMenuItem, RightBrowseArchiveMenuItem, RightItemSeparator1, RightCutMenuItem, RightCopyMenuItem, RightItemSeparator2,
            RightDeleteMenuItem, RightRenameMenuItem, RightNewMenuItem, RightOpenWithToolsMenuItem, RightRefreshMenuItem,
            RightPasteMenuItem, RightExtractArchiveMenuItem, RightPropertiesSeparator, RightPropertiesMenuItem, RightOpenInExplorerMenuItem);
    }

    private bool ShowShellContextMenu(ListView listView, FileListViewModel? fileList, ContextMenuEventArgs e)
    {
        if (fileList == null) return false;

        // Determine if an item was clicked or if it's background
        bool isBackground = true;
        if (e.OriginalSource is DependencyObject dep)
        {
            var item = FindVisualParent<ListViewItem>(dep);
            if (item != null)
            {
                isBackground = false;
            }
        }

        if (isBackground)
        {
            if (string.IsNullOrWhiteSpace(fileList.CurrentPath)) return false;

            try
            {
                var cursor = GetCursorPos();
                var shown = ShellContextMenuHelper.ShowBackgroundContextMenu(
                    new WindowInteropHelper(this).Handle,
                    fileList.CurrentPath,
                    cursor.X,
                    cursor.Y,
                    out var commandInvoked);
                RefreshAfterShellCommand(fileList, commandInvoked);
                return shown;
            }
            catch
            {
                return false;
            }
        }

        var paths = fileList.SelectedItems.Count > 0
            ? fileList.SelectedItems.Select(static i => i.FullPath).ToList()
            : !string.IsNullOrWhiteSpace(fileList.CurrentPath)
                ? [fileList.CurrentPath]
                : new List<string>();

        return ShowShellContextMenuForPaths(paths, fileList);
    }

    private bool ShowShellContextMenuForPaths(List<string> paths, FileListViewModel? fileListToRefresh)
    {
        if (paths.Count == 0) return false;

        try
        {
            var cursor = GetCursorPos();
            
            var shown = ShellContextMenuHelper.ShowContextMenu(
                new WindowInteropHelper(this).Handle,
                paths,
                cursor.X,
                cursor.Y,
                out var commandInvoked);
            RefreshAfterShellCommand(fileListToRefresh, commandInvoked);
            return shown;
        }
        catch
        {
            return false;
        }
    }

    // The shell ran the command (New folder, Delete, Paste, ...) behind the file list's
    // back, and nothing watches the folder: reload it so the result shows.
    private void RefreshAfterShellCommand(FileListViewModel? fileList, bool commandInvoked)
    {
        if (commandInvoked && fileList != null && !string.IsNullOrWhiteSpace(fileList.CurrentPath))
        {
            fileList.RefreshCommand.Execute(null);
            // Other tabs / the other pane showing the same folder.
            ViewModel.RefreshPanesShowing([fileList.CurrentPath], except: fileList);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    private static POINT GetCursorPos()
    {
        GetCursorPos(out var lpPoint);
        return lpPoint;
    }

    private void ConfigureContextMenu(
        ContextMenuEventArgs e, FileListViewModel? fileList,
        FrameworkElement open, FrameworkElement browseArchive, FrameworkElement sep1, FrameworkElement cut, FrameworkElement copy,
        FrameworkElement sep2, FrameworkElement delete, FrameworkElement rename,
        FrameworkElement newMenu, FrameworkElement openWithTools, FrameworkElement refresh, FrameworkElement paste, FrameworkElement extractArchive,
        FrameworkElement propsSep, FrameworkElement props, FrameworkElement openInExplorer)
    {
        if (fileList == null) return;

        var originalSource = e.OriginalSource as DependencyObject;
        var clickedItem = FindVisualParent<ListViewItem>(originalSource);
        var hasSelection = clickedItem != null
            && (fileList.SelectedItems.Count > 0 || fileList.SelectedItem != null);

        var itemVisibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
        var emptyVisibility = hasSelection ? Visibility.Collapsed : Visibility.Visible;
        var selectedArchive = fileList.SelectedItems.Count == 1
            ? fileList.SelectedItems[0]
            : fileList.SelectedItems.Count == 0
                ? fileList.SelectedItem
                : null;
        var canShowExternalTools = selectedArchive?.ItemType == FileSystemItemType.File
            && ViewModel.ExternalTools.Count > 0;
        var archiveVisibility = FileListViewModel.IsArchiveItem(selectedArchive)
            ? Visibility.Visible
            : Visibility.Collapsed;

        open.Visibility = itemVisibility;
        browseArchive.Visibility = archiveVisibility;
        sep1.Visibility = itemVisibility;
        cut.Visibility = itemVisibility;
        copy.Visibility = itemVisibility;
        sep2.Visibility = itemVisibility;
        delete.Visibility = itemVisibility;
        rename.Visibility = itemVisibility;

        newMenu.Visibility = emptyVisibility;
        // Filled here, not on SubmenuOpened: a MenuItem without items has no submenu to open,
        // so the pane's "New" stayed empty and did nothing.
        if (!hasSelection && newMenu is MenuItem newMenuItem)
            PopulateNewMenu(newMenuItem, isMainMenu: false);
        openWithTools.Visibility = canShowExternalTools ? itemVisibility : Visibility.Collapsed;
        refresh.Visibility = emptyVisibility;
        paste.Visibility = Visibility.Visible;
        extractArchive.Visibility = archiveVisibility;
        propsSep.Visibility = Visibility.Visible;
        props.Visibility = itemVisibility;
        openInExplorer.Visibility = Visibility.Visible;
    }

    private void ViewMode_Details_Click(object sender, RoutedEventArgs e) => SetViewMode("Details");
    private void ViewMode_List_Click(object sender, RoutedEventArgs e) => SetViewMode("List");
    private void ViewMode_Tiles_Click(object sender, RoutedEventArgs e) => SetViewMode("Tiles");

    private void EditNewMenuItem_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem menuItem)
            PopulateNewMenu(menuItem, isMainMenu: true);
    }

    private void PaneNewMenuItem_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem menuItem)
            PopulateNewMenu(menuItem, isMainMenu: false);
    }

    private void ExternalToolsMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem menuItem)
            PopulateExternalToolsMenu(menuItem);
    }

    private void PaneExternalToolsMenuItem_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem menuItem)
            PopulateExternalToolsMenu(menuItem);
    }

    private void PopulateNewMenu(MenuItem menuItem, bool isMainMenu)
    {
        ViewModel.RefreshNewFileTemplatesCatalog();

        menuItem.Items.Clear();
        menuItem.Items.Add(new MenuItem
        {
            Header = "_Folder",
            InputGestureText = isMainMenu ? "Ctrl+N" : string.Empty,
            Command = ViewModel.NewFolderCommand
        });
        menuItem.Items.Add(new MenuItem
        {
            Header = "_File",
            Command = ViewModel.NewFileCommand
        });
        menuItem.Items.Add(new Separator());

        if (ViewModel.NewFileTemplates.Count == 0)
        {
            menuItem.Items.Add(new MenuItem
            {
                Header = "No Templates Found",
                IsEnabled = false
            });
        }
        else
        {
            foreach (var template in ViewModel.NewFileTemplates)
            {
                menuItem.Items.Add(new MenuItem
                {
                    Header = template.DisplayName,
                    Command = ViewModel.CreateFileFromTemplateCommand,
                    CommandParameter = template
                });
            }
        }

        menuItem.Items.Add(new Separator());
        menuItem.Items.Add(new MenuItem
        {
            Header = "Open Templates Folder",
            Command = ViewModel.OpenNewFileTemplatesFolderCommand
        });
        menuItem.Items.Add(new MenuItem
        {
            Header = "Refresh Templates",
            Command = ViewModel.RefreshNewFileTemplatesCommand
        });
    }

    private void PopulateExternalToolsMenu(MenuItem menuItem)
    {
        menuItem.Items.Clear();

        if (ViewModel.ExternalTools.Count == 0)
        {
            menuItem.Items.Add(new MenuItem
            {
                Header = "No External Tools Configured",
                IsEnabled = false
            });
            return;
        }

        foreach (var tool in ViewModel.ExternalTools)
        {
            var toolItem = new MenuItem
            {
                Header = tool.Name,
                ToolTip = string.IsNullOrWhiteSpace(tool.Arguments)
                    ? tool.ToolPath
                    : $"{tool.ToolPath} {tool.Arguments}",
                IsEnabled = ViewModel.CanRunExternalTool(tool),
                Command = ViewModel.RunExternalToolCommand,
                CommandParameter = tool
            };
            menuItem.Items.Add(toolItem);
        }
    }

    private void SetViewMode(string mode)
    {
        PersistDetailsColumnLayout(saveImmediately: false);
        if (ViewModel.CurrentPaneFileList != null)
            ViewModel.CurrentPaneFileList.ViewMode = mode;
    }

    private void ViewMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        var fileList = ViewModel.CurrentPaneFileList;
        if (fileList == null)
            return;

        GroupByNoneMenuItem.IsChecked = fileList.GroupByMode == FileListGroupMode.None;
        GroupByNameMenuItem.IsChecked = fileList.GroupByMode == FileListGroupMode.Name;
        GroupByTypeMenuItem.IsChecked = fileList.GroupByMode == FileListGroupMode.Type;
        GroupBySizeMenuItem.IsChecked = fileList.GroupByMode == FileListGroupMode.Size;
        GroupByDateMenuItem.IsChecked = fileList.GroupByMode == FileListGroupMode.DateModified;
        ManualSortingMenuItem.IsChecked = fileList.SortMode == FileListSortMode.Manual;
        ArrangeByNameMenuItem.IsChecked = fileList.SortMode == FileListSortMode.Name;
        ArrangeBySizeMenuItem.IsChecked = fileList.SortMode == FileListSortMode.Size;
        ArrangeByTypeMenuItem.IsChecked = fileList.SortMode == FileListSortMode.Type;
        ArrangeByDateMenuItem.IsChecked = fileList.SortMode == FileListSortMode.DateModified;
        ViewStyleListMenuItem.IsChecked = fileList.ViewMode == "List";
        ViewStyleDetailsMenuItem.IsChecked = fileList.ViewMode == "Details";
        ViewStyleTilesMenuItem.IsChecked = fileList.ViewMode == "Tiles";
    }

    private void Fullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void AlwaysOnTop_Click(object sender, RoutedEventArgs e)
        => Topmost = sender is MenuItem { IsChecked: true };

    // Tools > Map / Disconnect Network Drive: the standard Windows dialogs, as in the original.
    private const int ResourceTypeDisk = 1;

    [DllImport("mpr.dll")]
    private static extern int WNetConnectionDialog(IntPtr hwnd, int type);

    [DllImport("mpr.dll")]
    private static extern int WNetDisconnectDialog(IntPtr hwnd, int type);

    private void MapNetworkDrive_Click(object sender, RoutedEventArgs e)
    {
        WNetConnectionDialog(new WindowInteropHelper(this).Handle, ResourceTypeDisk);
        _ = ViewModel.RefreshDrivesAsync();
    }

    private void DisconnectNetworkDrive_Click(object sender, RoutedEventArgs e)
    {
        WNetDisconnectDialog(new WindowInteropHelper(this).Handle, ResourceTypeDisk);
        _ = ViewModel.RefreshDrivesAsync();
    }

    // The arrow beside Back / Forward lists that direction's history, nearest folder first,
    // and jumps straight to the entry picked (as the original's split buttons do).
    private void HistoryDropDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string direction } button)
            return;

        var forward = direction == "Forward";
        var history = ViewModel.GetCurrentPaneHistory(forward);
        if (history.Count == 0)
            return;

        var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
        for (var i = 0; i < history.Count; i++)
        {
            var path = history[i];
            var steps = i + 1;
            var name = Path.GetFileName(path.TrimEnd('\\'));
            var item = new MenuItem
            {
                // Folder names are literal text, not access-key markup.
                Header = new TextBlock { Text = string.IsNullOrEmpty(name) ? path : name },
                ToolTip = path,
                Icon = new Image
                {
                    Width = 16,
                    Height = 16,
                    Source = BookmarkIconConverter.Convert(path, typeof(ImageSource), null!, System.Globalization.CultureInfo.CurrentCulture) as ImageSource
                }
            };
            item.Click += (_, _) => ViewModel.GoHistoryOnCurrentPane(forward, steps);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private void DuplicateActiveTab_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.ActiveTab != null)
            ViewModel.DuplicateTab(ViewModel.ActiveTab);
    }

    // The Bookmarks menu lists the bookmark tree below its fixed commands, like the
    // original: categories become submenus with "Open All in Tabs" on top.
    private void BookmarksMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, BookmarksMenuItem))
            return;

        var items = BookmarksMenuItem.Items;
        var fixedCount = items.IndexOf(BookmarksMenuListSeparator) + 1;
        while (items.Count > fixedCount)
            items.RemoveAt(items.Count - 1);

        BookmarksMenuListSeparator.Visibility = ViewModel.Bookmarks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var bookmark in ViewModel.Bookmarks)
            items.Add(CreateBookmarkMenuItem(bookmark));
    }

    private MenuItem CreateBookmarkMenuItem(BookmarkItem bookmark)
    {
        var item = new MenuItem
        {
            // Bookmark names are literal text, not access-key markup.
            Header = new TextBlock { Text = bookmark.Name },
            Icon = new Image
            {
                Width = 16,
                Height = 16,
                Source = BookmarkIconConverter.Convert(bookmark, typeof(ImageSource), null!, System.Globalization.CultureInfo.CurrentCulture) as ImageSource
            }
        };

        if (bookmark.IsFolder)
        {
            var openAll = new MenuItem { Header = "Open All in Tabs" };
            openAll.Click += (_, _) => ViewModel.OpenAllInTabsCommand.Execute(bookmark);
            item.Items.Add(openAll);

            if (bookmark.Children.Count > 0)
                item.Items.Add(new Separator());

            foreach (var child in bookmark.Children)
                item.Items.Add(CreateBookmarkMenuItem(child));
        }
        else
        {
            item.Click += (_, _) => ViewModel.OpenBookmarkCommand.Execute(bookmark);
        }

        return item;
    }

    private IValueConverter BookmarkIconConverter => (IValueConverter)FindResource("ShellIconConverter");

    private void GroupByNone_Click(object sender, RoutedEventArgs e) => SetGroupByMode(FileListGroupMode.None);
    private void GroupByName_Click(object sender, RoutedEventArgs e) => SetGroupByMode(FileListGroupMode.Name);
    private void GroupByType_Click(object sender, RoutedEventArgs e) => SetGroupByMode(FileListGroupMode.Type);
    private void GroupBySize_Click(object sender, RoutedEventArgs e) => SetGroupByMode(FileListGroupMode.Size);
    private void GroupByDate_Click(object sender, RoutedEventArgs e) => SetGroupByMode(FileListGroupMode.DateModified);

    // View > Arrange By: sorts ascending by the chosen column, as the original's menu does.
    private void ArrangeBy_Click(object sender, RoutedEventArgs e)
    {
        var fileList = ViewModel.CurrentPaneFileList;
        if (fileList == null
            || sender is not MenuItem { Tag: string tag }
            || !Enum.TryParse<FileListSortMode>(tag, out var mode))
            return;

        fileList.SortMode = mode;
        fileList.IsSortDescending = false;
        ApplyGroupingToCurrentPane();
        UpdateSortIndicatorsForCurrentPane();
    }

    private void ManualSorting_Click(object sender, RoutedEventArgs e)
    {
        var fileList = ViewModel.CurrentPaneFileList;
        if (fileList == null)
            return;

        fileList.ToggleManualSort();
        ApplyGroupingToCurrentPane();
        UpdateSortIndicatorsForCurrentPane();
        ViewMenu_SubmenuOpened(sender, e);
    }

    private void SetGroupByMode(FileListGroupMode mode)
    {
        var fileList = ViewModel.CurrentPaneFileList;
        if (fileList == null)
            return;

        fileList.SetGroupByMode(mode);
        ApplyGroupingToCurrentPane();
    }

    private void DetailsColumnsMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        var settings = GetDetailsColumnSettings();
        NameColumnMenuItem.IsChecked = settings.Any(static setting => setting.ColumnId == DetailsColumnId.Name && setting.IsVisible);
        SizeColumnMenuItem.IsChecked = settings.Any(static setting => setting.ColumnId == DetailsColumnId.Size && setting.IsVisible);
        TypeColumnMenuItem.IsChecked = settings.Any(static setting => setting.ColumnId == DetailsColumnId.Type && setting.IsVisible);
        DateModifiedColumnMenuItem.IsChecked = settings.Any(static setting => setting.ColumnId == DetailsColumnId.DateModified && setting.IsVisible);
        CompanyColumnMenuItem.IsChecked = settings.Any(static setting => setting.ColumnId == DetailsColumnId.Company && setting.IsVisible);
        VersionColumnMenuItem.IsChecked = settings.Any(static setting => setting.ColumnId == DetailsColumnId.Version && setting.IsVisible);
        DimensionsColumnMenuItem.IsChecked = settings.Any(static setting => setting.ColumnId == DetailsColumnId.Dimensions && setting.IsVisible);
        DurationColumnMenuItem.IsChecked = settings.Any(static setting => setting.ColumnId == DetailsColumnId.Duration && setting.IsVisible);
    }

    private void DetailsColumnVisibility_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string rawColumnId })
            return;
        if (!Enum.TryParse<DetailsColumnId>(rawColumnId, ignoreCase: true, out var columnId))
            return;

        PersistDetailsColumnLayout(saveImmediately: false);
        var settings = GetDetailsColumnSettings().ToList();
        var target = settings.FirstOrDefault(setting => setting.ColumnId == columnId);
        if (target == null)
            return;

        var visibleCount = settings.Count(static setting => setting.IsVisible);
        if (target.IsVisible && visibleCount == 1)
        {
            DetailsColumnsMenu_SubmenuOpened(sender, e);
            MessageBox.Show(
                "At least one details column must remain visible.",
                "Columns",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        target.IsVisible = !target.IsVisible;
        ViewModel.SaveDetailsColumnSettings(settings);
        ApplyDetailsLayoutToBothPanes();
        DetailsColumnsMenu_SubmenuOpened(sender, e);
    }

    private void AutoSizeVisibleColumns_Click(object sender, RoutedEventArgs e)
    {
        AutoSizeVisibleColumns(FileListView);
        AutoSizeVisibleColumns(RightPaneListView);
        PersistDetailsColumnLayout(saveImmediately: true);
    }

    private void MoveDetailsColumn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string rawTag })
            return;

        var parts = rawTag.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
            return;
        if (!Enum.TryParse<DetailsColumnId>(parts[0], ignoreCase: true, out var columnId))
            return;
        if (!int.TryParse(parts[1], out var delta))
            return;

        PersistDetailsColumnLayout(saveImmediately: false);
        var settings = GetDetailsColumnSettings().ToList();
        var index = settings.FindIndex(setting => setting.ColumnId == columnId);
        if (index < 0)
            return;

        var targetIndex = Math.Clamp(index + delta, 0, settings.Count - 1);
        if (targetIndex == index)
            return;

        var moved = settings[index];
        settings.RemoveAt(index);
        settings.Insert(targetIndex, moved);
        for (var i = 0; i < settings.Count; i++)
            settings[i].DisplayOrder = i;

        ViewModel.SaveDetailsColumnSettings(settings);
        ApplyDetailsLayoutToBothPanes();
    }

    private void ResetDetailsColumns_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SaveDetailsColumnSettings([]);
        ApplyDetailsLayoutToBothPanes();
        DetailsColumnsMenu_SubmenuOpened(sender, e);
    }

    private Point _folderTreeDragStart;
    private bool _folderTreeDragStarting;

    private void FolderTree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _folderTreeDragStart = e.GetPosition(FolderTree);
        _folderTreeDragStarting = true;
    }

    private void FolderTree_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || !_folderTreeDragStarting) return;

        var delta = e.GetPosition(FolderTree) - _folderTreeDragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        _folderTreeDragStarting = false;

        var treeItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (treeItem?.DataContext is FolderTreeNodeViewModel node && !node.IsPlaceholder && !string.IsNullOrEmpty(node.FullPath))
        {
            var data = new DataObject(DataFormats.FileDrop, new[] { node.FullPath });
            DragDrop.DoDragDrop(FolderTree, data, DragDropEffects.Copy | DragDropEffects.Link);
            _dragSession.End();
        }
    }

    private void FolderTree_DragOver(object sender, DragEventArgs e)
    {
        var treeItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        e.Effects = treeItem?.DataContext is FolderTreeNodeViewModel dragOverNode && !dragOverNode.IsPlaceholder
            ? ChooseFileDropEffect(e, dragOverNode.FullPath)
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void FolderTree_Drop(object sender, DragEventArgs e)
    {
        var fileList = ViewModel.ActiveTab?.FileList;
        var treeItem = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (fileList == null || treeItem?.DataContext is not FolderTreeNodeViewModel targetNode || targetNode.IsPlaceholder)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        // Started, never waited for: the copy reports progress through the dispatcher,
        // so blocking on it here would lock the UI thread and the copy against each other.
        StartFileDrop(e, fileList, targetNode.FullPath);
    }

    private void OpenInExplorer_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.OpenInExplorerCommand.Execute(null);
    }

    private void FolderTreeOpen_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetSelectedFolderTreePath(out var path))
            ViewModel.NavigateCurrentPaneToPath(path);
    }

    private void AddTab_Click(object sender, RoutedEventArgs e)
        => ViewModel.NewTabCommand.Execute(null);

    private void UndoTabClose_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.UndoCloseTabCommand.CanExecute(null))
            ViewModel.UndoCloseTabCommand.Execute(null);
    }

    private void FolderTreeOpenInNewTab_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetSelectedFolderTreePath(out var path))
            ViewModel.OpenPathInNewTab(path);
    }

    private void FolderTreeAddBookmark_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetSelectedFolderTreePath(out var path))
            ViewModel.AddBookmarkFromPath(path, null);
    }

    private void FolderTreeCopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetSelectedFolderTreePath(out var path))
            Clipboard.SetText(path);
    }

    private void FolderTreeOpenInExplorer_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetSelectedFolderTreePath(out var path))
            ViewModel.FileSystemService.OpenInDefaultApp(path);
    }

    private void OpenInNewWindow_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.OpenInNewWindowCommand.Execute(null);
    }

    private void RunAsAdministrator_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.RunAsAdministratorCommand.Execute(null);
    }

    private void OnExitClick(object sender, RoutedEventArgs e) => Close();

    private void SessionsMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(sender, e.OriginalSource))
            return;

        PopulateLoadSessionMenu();
        PopulateDeleteSessionMenu();
        PopulateStartupSessionMenu();
    }

    private void LayoutsMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(sender, e.OriginalSource))
            return;

        PopulateLayoutsMenu();
    }

    private void SaveCurrentSessionAs_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new NewFolderDialog
        {
            Title = "Save Session As",
            Message = "Enter session name:"
        };

        if (dialog.ShowDialog() != true)
            return;

        var sessionName = dialog.FolderName.Trim();
        if (string.IsNullOrWhiteSpace(sessionName))
        {
            MessageBox.Show(
                "Session name cannot be empty.",
                "Session Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var existing = ViewModel.NamedSessions.Any(session =>
            string.Equals(session.Name, sessionName, StringComparison.OrdinalIgnoreCase));
        var overwriteExisting = false;

        if (existing)
        {
            overwriteExisting = MessageBox.Show(
                $"Overwrite the existing session '{sessionName}'?",
                "Session Manager",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes;

            if (!overwriteExisting)
                return;
        }

        if (!ViewModel.SaveNamedSession(sessionName, overwriteExisting))
        {
            MessageBox.Show(
                "Unable to save the session.",
                "Session Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void PopulateLoadSessionMenu()
    {
        LoadSessionMenuItem.Items.Clear();
        if (ViewModel.NamedSessions.Count == 0)
        {
            LoadSessionMenuItem.Items.Add(new MenuItem
            {
                Header = "No Saved Sessions",
                IsEnabled = false
            });
            return;
        }

        foreach (var session in ViewModel.NamedSessions)
        {
            var sessionName = session.Name;
            var item = new MenuItem { Header = sessionName };
            item.Click += (_, _) =>
            {
                if (!ViewModel.LoadNamedSession(sessionName))
                {
                    MessageBox.Show(
                        $"Unable to load session '{sessionName}'.",
                        "Session Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            };
            LoadSessionMenuItem.Items.Add(item);
        }
    }

    private void PopulateDeleteSessionMenu()
    {
        DeleteSessionMenuItem.Items.Clear();
        if (ViewModel.NamedSessions.Count == 0)
        {
            DeleteSessionMenuItem.Items.Add(new MenuItem
            {
                Header = "No Saved Sessions",
                IsEnabled = false
            });
            return;
        }

        foreach (var session in ViewModel.NamedSessions)
        {
            var sessionName = session.Name;
            var item = new MenuItem { Header = sessionName };
            item.Click += (_, _) =>
            {
                var confirmed = MessageBox.Show(
                    $"Delete session '{sessionName}'?",
                    "Session Manager",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (confirmed != MessageBoxResult.Yes)
                    return;

                ViewModel.DeleteNamedSession(sessionName);
            };
            DeleteSessionMenuItem.Items.Add(item);
        }
    }

    private void PopulateStartupSessionMenu()
    {
        StartupSessionMenuItem.Items.Clear();

        var startupSessionName = ViewModel.GetStartupSessionName();
        var autoRestoreItem = new MenuItem
        {
            Header = "Auto Restore Last State",
            IsCheckable = true,
            IsChecked = string.IsNullOrWhiteSpace(startupSessionName)
        };
        autoRestoreItem.Click += (_, _) => ViewModel.SetStartupSession(null);
        StartupSessionMenuItem.Items.Add(autoRestoreItem);

        if (ViewModel.NamedSessions.Count == 0)
            return;

        StartupSessionMenuItem.Items.Add(new Separator());

        foreach (var session in ViewModel.NamedSessions)
        {
            var sessionName = session.Name;
            var item = new MenuItem
            {
                Header = sessionName,
                IsCheckable = true,
                IsChecked = string.Equals(startupSessionName, sessionName, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) => ViewModel.SetStartupSession(sessionName);
            StartupSessionMenuItem.Items.Add(item);
        }
    }

    private void DuplicateTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: TabViewModel tab })
        {
            ViewModel.DuplicateTab(tab);
        }
    }

    private void SaveCurrentLayoutAs_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new NewFolderDialog
        {
            Title = "Save Layout As",
            Message = "Enter layout name:"
        };

        if (dialog.ShowDialog() != true)
            return;

        var layoutName = dialog.FolderName.Trim();
        if (string.IsNullOrWhiteSpace(layoutName))
        {
            MessageBox.Show(
                "Layout name cannot be empty.",
                "Layout Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var existing = ViewModel.WindowLayouts.Any(layout =>
            string.Equals(layout.Name, layoutName, StringComparison.OrdinalIgnoreCase));
        var overwriteExisting = false;

        if (existing)
        {
            overwriteExisting = MessageBox.Show(
                $"Overwrite the existing layout '{layoutName}'?",
                "Layout Manager",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes;

            if (!overwriteExisting)
                return;
        }

        if (!ViewModel.SaveWindowLayout(layoutName, overwriteExisting))
        {
            MessageBox.Show(
                "Unable to save the layout.",
                "Layout Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ManageLayouts_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ManageLayoutsDialog(
            ViewModel.WindowLayouts.Select(static layout => new WindowLayout
            {
                Name = layout.Name,
                SidebarWidth = layout.SidebarWidth,
                PreviewWidth = layout.PreviewWidth,
                IsDualPaneMode = layout.IsDualPaneMode,
                IsPreviewVisible = layout.IsPreviewVisible,
                ShowDrives = layout.ShowDrives,
                ShowRecentFolders = layout.ShowRecentFolders,
                ShowBookmarks = layout.ShowBookmarks,
                ShowBookmarksBar = layout.ShowBookmarksBar,
                ShowSavedSearches = layout.ShowSavedSearches,
                ViewMode = layout.ViewMode
            }),
            ViewModel.CurrentWindowLayoutName,
            layoutName =>
            {
                if (!ViewModel.ApplyWindowLayout(layoutName))
                {
                    MessageBox.Show(
                        $"Unable to apply layout '{layoutName}'.",
                        "Layout Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            },
            layoutName =>
            {
                var confirmed = MessageBox.Show(
                    $"Delete layout '{layoutName}'?",
                    "Layout Manager",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                return confirmed == MessageBoxResult.Yes && ViewModel.DeleteWindowLayout(layoutName);
            })
        {
            Owner = this
        };

        dialog.ShowDialog();
    }

    private void PopulateLayoutsMenu()
    {
        while (LayoutsMenuItem.Items.Count > 3)
            LayoutsMenuItem.Items.RemoveAt(LayoutsMenuItem.Items.Count - 1);

        if (ViewModel.WindowLayouts.Count == 0)
        {
            LayoutsMenuItem.Items.Add(new MenuItem
            {
                Header = "No Saved Layouts",
                IsEnabled = false
            });
            return;
        }

        foreach (var layout in ViewModel.WindowLayouts)
        {
            var layoutName = layout.Name;
            var item = new MenuItem
            {
                Header = layoutName,
                IsCheckable = true,
                IsChecked = string.Equals(ViewModel.CurrentWindowLayoutName, layoutName, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) =>
            {
                if (!ViewModel.ApplyWindowLayout(layoutName))
                {
                    MessageBox.Show(
                        $"Unable to apply layout '{layoutName}'.",
                        "Layout Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            };
            LayoutsMenuItem.Items.Add(item);
        }
    }

    private void ToggleTabLock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: TabViewModel tab })
        {
            ViewModel.ToggleTabLock(tab);
        }
    }

    private void SetTabColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem)
            return;

        var parent = ItemsControl.ItemsControlFromItemContainer(menuItem);
        while (parent is MenuItem parentMenuItem)
            parent = ItemsControl.ItemsControlFromItemContainer(parentMenuItem);

        var tab = ((parent as ContextMenu)?.PlacementTarget as FrameworkElement)?.DataContext as TabViewModel;
        if (tab == null)
            return;

        ViewModel.SetTabColor(tab, menuItem.Tag as string);
    }

    private void CloseTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: TabViewModel tab })
        {
            ViewModel.CloseTabCommand.Execute(tab);
        }
    }

    private void CloseTabsToLeft_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: TabViewModel tab })
        {
            ViewModel.CloseTabsToLeft(tab);
        }
    }

    private void CloseTabsToRight_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: TabViewModel tab })
        {
            ViewModel.CloseTabsToRight(tab);
        }
    }

    private void CloseOtherTabs_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: TabViewModel tab })
        {
            ViewModel.CloseOtherTabs(tab);
        }
    }

    private const string AppTitle = "CubicAI Explorer";

    private static string AppVersion
        => System.Reflection.Assembly.GetExecutingAssembly()
            .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    // "<current folder path> - CubicAI Explorer", like the original's PathInTitle default.
    private void UpdateWindowTitle()
    {
        var path = _boundViewModel?.CurrentPanePath;
        Title = string.IsNullOrWhiteSpace(path) ? AppTitle : $"{path} - {AppTitle}";
    }

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            $"CubicAI Explorer v{AppVersion}\n\n" +
            "A modern Windows file manager\n" +
            "inspired by CubicExplorer by Marko Savolainen.\n\n" +
            "Built with the assistance of Claude AI.",
            "About CubicAI Explorer",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void EmptyRecycleBin_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            "Empty the Recycle Bin for all drives?",
            "Empty Recycle Bin",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (result != MessageBoxResult.Yes)
            return;

        ViewModel.EmptyRecycleBinCommand.Execute(null);
    }

    private void MainWindow_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_boundViewModel != null)
        {
            _boundViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            _boundViewModel.Tabs.CollectionChanged -= Tabs_CollectionChanged;
            _boundViewModel.DualPaneModeChanged -= ViewModel_DualPaneModeChanged;
            _boundViewModel.OpenPreferencesRequested -= ViewModel_OpenPreferencesRequested;
            _boundViewModel.SplitFileRequested -= ViewModel_SplitFileRequested;
            _boundViewModel.JoinFileRequested -= ViewModel_JoinFileRequested;
            _boundViewModel.ChecksumRequested -= ViewModel_ChecksumRequested;
            _boundViewModel.ScrollToSelectedRequested -= MainWindow_ScrollToSelectedRequested;
            _boundViewModel.ScrollToSelectedBookmarkRequested -= MainWindow_ScrollToSelectedBookmarkRequested;
            _boundViewModel.BookmarkPropertiesRequested -= ViewModel_BookmarkPropertiesRequested;
        }

        _boundViewModel = e.NewValue as MainViewModel;
        if (_boundViewModel != null)
        {
            _boundViewModel.PropertyChanged += ViewModel_PropertyChanged;
            _boundViewModel.Tabs.CollectionChanged += Tabs_CollectionChanged;
            _boundViewModel.DualPaneModeChanged += ViewModel_DualPaneModeChanged;
            _boundViewModel.OpenPreferencesRequested += ViewModel_OpenPreferencesRequested;
            _boundViewModel.SplitFileRequested += ViewModel_SplitFileRequested;
            _boundViewModel.JoinFileRequested += ViewModel_JoinFileRequested;
            _boundViewModel.ChecksumRequested += ViewModel_ChecksumRequested;
            _boundViewModel.ScrollToSelectedRequested += MainWindow_ScrollToSelectedRequested;
            _boundViewModel.ScrollToSelectedBookmarkRequested += MainWindow_ScrollToSelectedBookmarkRequested;
            _boundViewModel.BookmarkPropertiesRequested += ViewModel_BookmarkPropertiesRequested;
            HookFileListViewModel(_boundViewModel.ActiveTab?.FileList);
            HookRightFileListViewModel(_boundViewModel.RightPaneTab?.FileList);
            ApplyDetailsLayoutToBothPanes();
            UpdatePaneHighlight();
            UpdateSidebarLayout();
            UpdateWindowTitle();
            QueueTabStripUpdate(scrollActiveIntoView: true);
            QueueFilePaneVisibilityCheck();
        }
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        PersistDetailsColumnLayout(saveImmediately: true);
        _boundViewModel?.Dispose();
    }

    private void MainWindow_ScrollToSelectedRequested(object? sender, FolderTreeNodeViewModel node)
    {
        // We might need a few attempts as containers are generated
        int attempts = 0;
        void TryScroll()
        {
            var selectedContainer = FindSelectedTreeViewItem(FolderTree);
            if (selectedContainer != null)
            {
                CenterFolderTreeItem(selectedContainer);
            }
            else if (attempts < 10)
            {
                attempts++;
                Dispatcher.BeginInvoke(new Action(TryScroll), System.Windows.Threading.DispatcherPriority.Background);
            }
        }

        Dispatcher.BeginInvoke(new Action(TryScroll), System.Windows.Threading.DispatcherPriority.Background);
    }

    // The original's CenterOnBrowse: the browsed folder ends up in the middle of the tree,
    // and a deep folder that does not fit is pulled to the left edge.
    private void CenterFolderTreeItem(TreeViewItem item)
    {
        var scrollViewer = FindVisualChild<ScrollViewer>(FolderTree);
        if (scrollViewer == null
            || item.Template?.FindName("PART_Header", item) is not FrameworkElement header
            || !header.IsDescendantOf(scrollViewer))
        {
            item.BringIntoView();
            return;
        }

        scrollViewer.UpdateLayout();
        var position = header.TransformToAncestor(scrollViewer).Transform(new Point(0, 0));
        scrollViewer.ScrollToVerticalOffset(
            scrollViewer.VerticalOffset + position.Y - (scrollViewer.ViewportHeight - header.ActualHeight) / 2);

        const double expanderWidth = 24;
        if (position.X < expanderWidth || position.X + header.ActualWidth > scrollViewer.ViewportWidth)
            scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset + position.X - expanderWidth);
    }

    private void MainWindow_ScrollToSelectedBookmarkRequested(object? sender, BookmarkItem bookmark)
    {
        // The tree only has containers while its panel tab is the one in front.
        if (ViewModel.IsBookmarksVisible)
            SidePanelTabs.SelectedItem = BookmarksPanelTab;

        int attempts = 0;
        void TryScroll()
        {
            var container = FindTreeViewItemByData(BookmarkTree, bookmark);
            if (container != null)
            {
                container.IsSelected = true;
                container.BringIntoView();
            }
            else if (attempts < 10)
            {
                attempts++;
                Dispatcher.BeginInvoke(new Action(TryScroll), System.Windows.Threading.DispatcherPriority.Background);
            }
        }

        Dispatcher.BeginInvoke(new Action(TryScroll), System.Windows.Threading.DispatcherPriority.Background);
    }

    private TreeViewItem? FindSelectedTreeViewItem(ItemsControl parent)
    {
        // Try to find in current items
        foreach (var item in parent.Items)
        {
            var container = parent.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
            if (container == null) continue;

            if (container.IsSelected)
                return container;

            // If it's expanded, we can look deeper
            if (container.IsExpanded)
            {
                var result = FindSelectedTreeViewItem(container);
                if (result != null)
                    return result;
            }
        }
        return null;
    }

    private TreeViewItem? FindTreeViewItemByData(ItemsControl parent, object targetItem)
    {
        foreach (var item in parent.Items)
        {
            var container = parent.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
            if (container == null) continue;

            if (ReferenceEquals(item, targetItem))
                return container;

            var result = FindTreeViewItemByData(container, targetItem);
            if (result != null)
                return result;
        }

        return null;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ActiveTab))
        {
            HookFileListViewModel(_boundViewModel?.ActiveTab?.FileList);
            QueueTabStripUpdate(scrollActiveIntoView: true);
            QueueFilePaneVisibilityCheck();
        }
        else if (e.PropertyName == nameof(MainViewModel.RightPaneTab))
        {
            HookRightFileListViewModel(_boundViewModel?.RightPaneTab?.FileList);
            QueueFilePaneVisibilityCheck();
        }
        else if (e.PropertyName == nameof(MainViewModel.DetailsColumnSettings))
        {
            ApplyDetailsLayoutToBothPanes();
        }
        else if (e.PropertyName == nameof(MainViewModel.CurrentPanePath))
        {
            UpdateWindowTitle();
        }

        if (e.PropertyName == nameof(MainViewModel.IsRightPaneActive)
            || e.PropertyName == nameof(MainViewModel.IsDualPaneMode))
        {
            UpdatePaneHighlight();
        }

        if (IsSidebarLayoutProperty(e.PropertyName))
        {
            UpdateSidebarLayout(e.PropertyName);
        }
    }

    private void Tabs_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        QueueTabStripUpdate(scrollActiveIntoView: true);
    }

    private void EnsureTabStripParts()
    {
        if (_tabHeaderScrollViewer != null && _tabScrollLeftButton != null
            && _tabScrollRightButton != null && _tabOverflowButton != null && _tabOverflowMenu != null)
            return;

        TabsControl.ApplyTemplate();
        _tabHeaderScrollViewer = TabsControl.Template.FindName("TabHeaderScrollViewer", TabsControl) as ScrollViewer;
        _tabScrollLeftButton = TabsControl.Template.FindName("TabScrollLeftButton", TabsControl) as Button;
        _tabScrollRightButton = TabsControl.Template.FindName("TabScrollRightButton", TabsControl) as Button;
        _tabOverflowButton = TabsControl.Template.FindName("TabOverflowButton", TabsControl) as Button;
        _tabOverflowMenu = _tabOverflowButton?.ContextMenu;

        if (_tabHeaderScrollViewer != null)
        {
            _tabHeaderScrollViewer.ScrollChanged -= TabHeaderScrollViewer_ScrollChanged;
            _tabHeaderScrollViewer.ScrollChanged += TabHeaderScrollViewer_ScrollChanged;
        }
    }

    // --- Tab strip mouse behaviour (matches the original tab bar) ---

    private void TabStrip_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        if (FindVisualParent<ButtonBase>(source) != null)
            return; // close / add / scroll buttons handle themselves

        var tab = FindVisualParent<System.Windows.Controls.TabItem>(source)?.DataContext as TabViewModel;

        // Middle-click closes the tab under the pointer.
        if (e.ChangedButton == MouseButton.Middle)
        {
            if (tab != null)
            {
                ViewModel.CloseTabCommand.Execute(tab);
                e.Handled = true;
            }
            return;
        }

        if (e.ChangedButton != MouseButton.Left || e.ClickCount != 2)
            return;

        // Double-click: close the tab (the shipped DblClickCloseTab default),
        // or open a new tab when the empty part of the strip is hit.
        if (tab != null)
            ViewModel.CloseTabCommand.Execute(tab);
        else
            ViewModel.NewTabCommand.Execute(null);

        e.Handled = true;
    }

    private void TabStrip_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0) return;
        SelectAdjacentTab(forward: e.Delta > 0);
        e.Handled = true;
    }

    private void SelectAdjacentTab(bool forward)
    {
        var tabs = ViewModel.Tabs;
        if (tabs.Count < 2 || ViewModel.ActiveTab == null) return;

        var index = tabs.IndexOf(ViewModel.ActiveTab);
        if (index < 0) return;

        var next = (index + (forward ? 1 : tabs.Count - 1)) % tabs.Count;
        ViewModel.ActiveTab = tabs[next];
    }

    private void TabHeaderScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        UpdateTabStripAffordances();
    }

    private void QueueTabStripUpdate(bool scrollActiveIntoView)
    {
        Dispatcher.BeginInvoke(() =>
        {
            EnsureTabStripParts();
            UpdateTabStripAffordances();
            if (scrollActiveIntoView)
                EnsureActiveTabVisible();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void QueueFilePaneVisibilityCheck()
    {
        Dispatcher.BeginInvoke(() =>
        {
            EnsureVisibleFileRows(FileListView, _boundFileListViewModel);
            EnsureVisibleFileRows(RightPaneListView, _boundRightFileListViewModel);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void EnsureVisibleFileRows(ListView listView, FileListViewModel? fileListViewModel)
    {
        if (fileListViewModel == null || listView.Items.Count == 0)
            return;

        // Nudge the virtualizing panel into generating the first row after a
        // pane becomes visible. A missing container here is a transient layout
        // state; it must never mutate user-facing settings such as ViewMode.
        listView.UpdateLayout();
        listView.ScrollIntoView(listView.Items[0]);
        listView.UpdateLayout();
    }

    private void UpdateTabStripAffordances()
    {
        EnsureTabStripParts();
        if (_tabHeaderScrollViewer == null || _tabScrollLeftButton == null
            || _tabScrollRightButton == null || _tabOverflowButton == null)
            return;

        FitTabWidths();
        _tabHeaderScrollViewer.UpdateLayout();
        var hasOverflow = _tabHeaderScrollViewer.ScrollableWidth > 1;
        var overflowVisibility = hasOverflow ? Visibility.Visible : Visibility.Collapsed;
        if (_tabOverflowButton.Visibility != overflowVisibility)
        {
            _tabScrollLeftButton.Visibility = overflowVisibility;
            _tabScrollRightButton.Visibility = overflowVisibility;
            _tabOverflowButton.Visibility = overflowVisibility;

            // The scroll buttons take room from (or give it back to) the strip.
            _tabHeaderScrollViewer.UpdateLayout();
            FitTabWidths();
            _tabHeaderScrollViewer.UpdateLayout();
        }

        _tabScrollLeftButton.IsEnabled = hasOverflow && _tabHeaderScrollViewer.HorizontalOffset > 0.5;
        _tabScrollRightButton.IsEnabled = hasOverflow
            && _tabHeaderScrollViewer.HorizontalOffset < _tabHeaderScrollViewer.ScrollableWidth - 0.5;
    }

    // The original's tab AutoFit: every tab has the same width, 200px (AutoFitMaxSize) until
    // the strip runs out of room. Unlike the original, tabs stop shrinking at a readable
    // width and the strip scrolls instead.
    private void FitTabWidths()
    {
        if (_tabHeaderScrollViewer == null || TabsControl.Items.Count == 0)
            return;

        const double maxTabWidth = 200;
        const double minTabWidth = 90;
        const double addTabButtonWidth = 30;

        var available = _tabHeaderScrollViewer.ViewportWidth - addTabButtonWidth;
        if (available <= 0)
            return;

        var width = Math.Clamp(Math.Floor(available / TabsControl.Items.Count), minTabWidth, maxTabWidth);
        foreach (var item in TabsControl.Items)
        {
            if (TabsControl.ItemContainerGenerator.ContainerFromItem(item) is System.Windows.Controls.TabItem container)
                container.Width = width;
        }
    }

    // Dragging files over the tab strip, as in the original (SwitchTabOnDragHover and
    // AllowDropToTab): resting on a tab for a second brings it forward, dropping on a
    // tab copies or moves into that tab's folder.
    private readonly System.Windows.Threading.DispatcherTimer _tabDragHoverTimer;
    private TabViewModel? _tabDragHoverTab;

    // The tab under a file drag, or null when there is none or the files are already in its folder
    // (dropping a file on its own tab would otherwise make a "name (2)" copy).
    private static TabViewModel? GetFileDropTab(DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } paths
            || FindVisualParent<System.Windows.Controls.TabItem>(e.OriginalSource as DependencyObject)?.DataContext is not TabViewModel tab)
            return null;

        var folder = tab.CurrentPath?.TrimEnd('\\');
        return Array.TrueForAll(paths, p => string.Equals(Path.GetDirectoryName(p)?.TrimEnd('\\'), folder, StringComparison.OrdinalIgnoreCase))
            ? null
            : tab;
    }

    private void StopTabDragHover()
    {
        _tabDragHoverTimer.Stop();
        _tabDragHoverTab = null;
    }

    private void TabsControl_DragOver(object sender, DragEventArgs e)
    {
        var tab = GetFileDropTab(e);
        if (tab == null)
        {
            StopTabDragHover();
            e.Effects = DragDropEffects.None;
        }
        else
        {
            if (!ReferenceEquals(tab, _tabDragHoverTab))
            {
                _tabDragHoverTimer.Stop();
                _tabDragHoverTab = tab;
                _tabDragHoverTimer.Start();
            }

            e.Effects = ChooseFileDropEffect(e, tab.CurrentPath);
        }

        e.Handled = true;
    }

    private void TabsControl_DragLeave(object sender, DragEventArgs e) => StopTabDragHover();

    private void TabDragHoverTimer_Tick(object? sender, EventArgs e)
    {
        var tab = _tabDragHoverTab;
        _tabDragHoverTimer.Stop();
        if (tab != null && ViewModel.Tabs.Contains(tab))
            ViewModel.ActiveTab = tab;
    }

    private void TabsControl_Drop(object sender, DragEventArgs e)
    {
        var tab = GetFileDropTab(e);
        StopTabDragHover();
        if (tab == null || string.IsNullOrWhiteSpace(tab.CurrentPath))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        StartFileDrop(e, tab.FileList, tab.CurrentPath);
    }

    private void EnsureActiveTabVisible()
    {
        EnsureTabStripParts();
        if (_tabHeaderScrollViewer == null || _boundViewModel?.ActiveTab == null)
            return;

        TabsControl.UpdateLayout();
        var container = TabsControl.ItemContainerGenerator.ContainerFromItem(_boundViewModel.ActiveTab) as System.Windows.Controls.TabItem;
        if (container == null)
            return;

        var bounds = container.TransformToAncestor(_tabHeaderScrollViewer)
            .TransformBounds(new Rect(new Point(), container.RenderSize));

        if (bounds.Left < 0)
        {
            _tabHeaderScrollViewer.ScrollToHorizontalOffset(Math.Max(0, _tabHeaderScrollViewer.HorizontalOffset + bounds.Left - 8));
        }
        else if (bounds.Right > _tabHeaderScrollViewer.ViewportWidth)
        {
            var delta = bounds.Right - _tabHeaderScrollViewer.ViewportWidth + 8;
            _tabHeaderScrollViewer.ScrollToHorizontalOffset(
                Math.Min(_tabHeaderScrollViewer.ScrollableWidth, _tabHeaderScrollViewer.HorizontalOffset + delta));
        }

        UpdateTabStripAffordances();
    }

    private void ScrollTabStrip(double direction)
    {
        EnsureTabStripParts();
        if (_tabHeaderScrollViewer == null)
            return;

        var pageWidth = _tabHeaderScrollViewer.ViewportWidth > 0
            ? _tabHeaderScrollViewer.ViewportWidth * 0.65
            : 180;
        var targetOffset = _tabHeaderScrollViewer.HorizontalOffset + (pageWidth * direction);
        targetOffset = Math.Max(0, Math.Min(_tabHeaderScrollViewer.ScrollableWidth, targetOffset));
        _tabHeaderScrollViewer.ScrollToHorizontalOffset(targetOffset);
        UpdateTabStripAffordances();
    }

    private void TabScrollLeftButton_Click(object sender, RoutedEventArgs e)
    {
        ScrollTabStrip(-1);
    }

    private void TabScrollRightButton_Click(object sender, RoutedEventArgs e)
    {
        ScrollTabStrip(1);
    }

    private void TabOverflowButton_Click(object sender, RoutedEventArgs e)
    {
        EnsureTabStripParts();
        if (sender is not Button button || _tabOverflowMenu == null)
            return;

        PopulateTabOverflowMenu(_tabOverflowMenu);
        if (_tabOverflowMenu.Items.Count == 0)
            return;

        _tabOverflowMenu.PlacementTarget = button;
        _tabOverflowMenu.Placement = PlacementMode.Bottom;
        _tabOverflowMenu.IsOpen = true;
    }

    private void PopulateTabOverflowMenu(ContextMenu menu)
    {
        menu.Items.Clear();
        if (_boundViewModel == null)
            return;

        foreach (var tab in _boundViewModel.Tabs)
        {
            var item = new MenuItem
            {
                Header = string.IsNullOrWhiteSpace(tab.Title) ? "(Untitled)" : tab.Title,
                ToolTip = tab.CurrentPath,
                IsCheckable = true,
                IsChecked = ReferenceEquals(tab, _boundViewModel.ActiveTab),
                Tag = tab
            };
            item.Click += TabOverflowItem_Click;
            menu.Items.Add(item);
        }
    }

    private void TabOverflowItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: TabViewModel tab } || _boundViewModel == null)
            return;

        _boundViewModel.ActiveTab = tab;
        QueueTabStripUpdate(scrollActiveIntoView: true);
    }

    private void HookFileListViewModel(FileListViewModel? fileListViewModel)
        => HookPaneFileListViewModel(ref _boundFileListViewModel, fileListViewModel, FileListView);

    private void HookRightFileListViewModel(FileListViewModel? fileListViewModel)
        => HookPaneFileListViewModel(ref _boundRightFileListViewModel, fileListViewModel, RightPaneListView);

    private void HookPaneFileListViewModel(
        ref FileListViewModel? boundField,
        FileListViewModel? newViewModel,
        ListView targetListView)
    {
        if (boundField != null)
        {
            boundField.SelectAllRequested -= FileListViewModel_SelectAllRequested;
            boundField.InvertSelectionRequested -= FileListViewModel_InvertSelectionRequested;
            boundField.InlineRenameRequested -= FileListViewModel_InlineRenameRequested;
            boundField.RevealItemRequested -= FileListViewModel_RevealItemRequested;
            boundField.ViewModeChanged -= FileListViewModel_ViewModeChanged;
            boundField.PropertiesRequested -= FileListViewModel_PropertiesRequested;
            boundField.SearchPanelOpened -= FileListViewModel_SearchPanelOpened;
            boundField.ArchiveBrowseRequested -= FileListViewModel_ArchiveBrowseRequested;
        }

        boundField = newViewModel;
        if (boundField != null)
        {
            boundField.SelectAllRequested += FileListViewModel_SelectAllRequested;
            boundField.InvertSelectionRequested += FileListViewModel_InvertSelectionRequested;
            boundField.InlineRenameRequested += FileListViewModel_InlineRenameRequested;
            boundField.RevealItemRequested += FileListViewModel_RevealItemRequested;
            boundField.ViewModeChanged += FileListViewModel_ViewModeChanged;
            boundField.PropertiesRequested += FileListViewModel_PropertiesRequested;
            boundField.SearchPanelOpened += FileListViewModel_SearchPanelOpened;
            boundField.ArchiveBrowseRequested += FileListViewModel_ArchiveBrowseRequested;
            ApplyViewMode(targetListView, boundField.ViewMode);
            ApplyGrouping(targetListView, boundField);
            UpdateSortIndicators(targetListView, boundField);
        }
    }

    private void FileListViewModel_RevealItemRequested(object? sender, FileSystemItem item)
    {
        var listView = sender == _boundRightFileListViewModel ? RightPaneListView : FileListView;
        // Take the keyboard caret along only when the list had it (or nothing has it,
        // which is where focus lands once the old rows are gone).
        var moveFocus = listView.IsKeyboardFocusWithin || Keyboard.FocusedElement is null or Window;

        Dispatcher.BeginInvoke(() =>
        {
            if (!listView.Items.Contains(item))
                return;

            listView.ScrollIntoView(item);
            listView.UpdateLayout();
            if (moveFocus && listView.ItemContainerGenerator.ContainerFromItem(item) is ListViewItem container)
                container.Focus();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void FileListViewModel_SelectAllRequested(object? sender, EventArgs e)
    {
        if (sender == _boundRightFileListViewModel)
        {
            RightPaneListView.SelectAll();
        }
        else
        {
            FileListView.SelectAll();
        }
    }

    private void FileListViewModel_InvertSelectionRequested(object? sender, EventArgs e)
    {
        var targetListView = sender == _boundRightFileListViewModel ? RightPaneListView : FileListView;
        var selected = targetListView.SelectedItems.Cast<object>().ToList();
        targetListView.SelectedItems.Clear();
        foreach (var item in targetListView.Items)
        {
            if (!selected.Contains(item))
            {
                targetListView.SelectedItems.Add(item);
            }
        }
    }

    private void FileListViewModel_InlineRenameRequested(object? sender, FileSystemItem item)
    {
        if (sender == _boundRightFileListViewModel)
        {
            BeginInlineRename(item, RightPaneListView, _boundRightFileListViewModel);
        }
        else
        {
            BeginInlineRename(item, FileListView, _boundFileListViewModel);
        }
    }

    private void FileListViewModel_ViewModeChanged(object? sender, string mode)
    {
        if (sender == _boundRightFileListViewModel)
        {
            ApplyViewMode(RightPaneListView, mode);
        }
        else
        {
            ApplyViewMode(FileListView, mode);
        }
    }

    private void FileListViewModel_PropertiesRequested(object? sender, FileSystemItem item)
    {
        if (ViewModel.CurrentSettings.UseShellContextMenu)
        {
            var selectedItems = (sender as FileListViewModel)?.SelectedItems;
            if (selectedItems != null && selectedItems.Count > 1)
            {
                ViewModel.FileSystemService.ShowNativeProperties(selectedItems.Select(static i => i.FullPath));
                return;
            }
            
            ViewModel.FileSystemService.ShowNativeProperties(item.FullPath);
            return;
        }

        var dialog = new PropertiesDialog(item) { Owner = this };
        dialog.ShowDialog();
    }

    private void FileListViewModel_SearchPanelOpened(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            SearchTextBox.Focus();
            SearchTextBox.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void FileListViewModel_ArchiveBrowseRequested(object? sender, ArchiveBrowseRequest request)
    {
        var dialog = new ArchiveBrowserDialog(request.ArchivePath, request.Entries, request.ExtractEntriesAsync) { Owner = this };
        dialog.ShowDialog();
    }

    private void ApplyViewMode(ListView listView, string mode)
    {
        switch (mode)
        {
            case "Details":
                listView.ClearValue(ItemsControl.ItemTemplateProperty);
                listView.ClearValue(ItemsControl.ItemsPanelProperty);
                if (listView.View is GridView existingGridView)
                {
                    PopulateDetailsColumns(existingGridView);
                }
                else
                {
                    listView.View = CreateDetailsGridView();
                }
                break;
            case "List":
                listView.View = null;
                listView.ItemTemplate = FindApplicationResource<DataTemplate>("ListViewItemTemplate");
                listView.ClearValue(ItemsControl.ItemsPanelProperty);
                break;
            case "Tiles":
                listView.View = null;
                listView.ItemTemplate = FindApplicationResource<DataTemplate>("TileViewItemTemplate");
                listView.ItemsPanel = FindApplicationResource<ItemsPanelTemplate>("TileItemsPanelTemplate");
                break;
        }

        var fileList = GetPaneFileListViewModel(listView);
        if (fileList != null)
        {
            ApplyGrouping(listView, fileList);
            UpdateSortIndicators(listView, fileList);
        }
    }

    private FileListViewModel? GetPaneFileListViewModel(ListView listView)
        => ReferenceEquals(listView, RightPaneListView) ? _boundRightFileListViewModel : _boundFileListViewModel;

    private void ApplyGroupingToCurrentPane()
    {
        var listView = ViewModel.IsRightPaneActive && ViewModel.IsDualPaneMode ? RightPaneListView : FileListView;
        var fileList = ViewModel.CurrentPaneFileList;
        if (fileList == null)
            return;

        ApplyGrouping(listView, fileList);
    }

    private void ApplyGrouping(ListView listView, FileListViewModel fileList)
    {
        var view = CollectionViewSource.GetDefaultView(listView.ItemsSource);
        if (view is not ListCollectionView collectionView)
            return;

        collectionView.GroupDescriptions.Clear();

        var propertyName = fileList.GroupByMode switch
        {
            FileListGroupMode.Name => nameof(FileSystemItem.GroupNameLabel),
            FileListGroupMode.Type => nameof(FileSystemItem.GroupTypeLabel),
            FileListGroupMode.Size => nameof(FileSystemItem.GroupSizeLabel),
            FileListGroupMode.DateModified => nameof(FileSystemItem.GroupDateModifiedLabel),
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(propertyName))
            collectionView.GroupDescriptions.Add(new PropertyGroupDescription(propertyName));

        // The virtualizing tile panel only works as the list's own panel, not inside groups.
        if (fileList.ViewMode == "Tiles")
        {
            var panelKey = propertyName == null ? "TileItemsPanelTemplate" : "GroupedTileItemsPanelTemplate";
            var panel = FindApplicationResource<ItemsPanelTemplate>(panelKey);
            if (!ReferenceEquals(listView.ItemsPanel, panel))
                listView.ItemsPanel = panel;
        }
    }

    private void UpdateSortIndicatorsForCurrentPane()
    {
        UpdateSortIndicators(FileListView, _boundFileListViewModel);
        UpdateSortIndicators(RightPaneListView, _boundRightFileListViewModel);
    }

    private void UpdateSortIndicators(ListView listView, FileListViewModel? fileList)
    {
        if (fileList == null || listView.View is not GridView gridView)
            return;

        foreach (var column in gridView.Columns)
        {
            if (column.Header is not string headerText)
                continue;

            var cleanHeader = headerText.TrimEnd(" \u25B2\u25BC".ToCharArray());
            if (TryGetSortModeFromHeader(cleanHeader, out var sortMode)
                && fileList.SortMode == sortMode
                && fileList.SortMode != FileListSortMode.Manual)
            {
                var arrow = fileList.IsSortDescending ? " \u25BC" : " \u25B2";
                column.Header = cleanHeader + arrow;
            }
            else
            {
                column.Header = cleanHeader;
            }
        }
    }

    private static bool TryGetSortModeFromHeader(string headerText, out FileListSortMode sortMode)
    {
        switch (headerText)
        {
            case "Name":
                sortMode = FileListSortMode.Name;
                return true;
            case "Size":
                sortMode = FileListSortMode.Size;
                return true;
            case "Item type":
                sortMode = FileListSortMode.Type;
                return true;
            case "Date modified":
                sortMode = FileListSortMode.DateModified;
                return true;
            case "Company":
                sortMode = FileListSortMode.Company;
                return true;
            case "Version":
                sortMode = FileListSortMode.Version;
                return true;
            case "Dimensions":
                sortMode = FileListSortMode.Dimensions;
                return true;
            case "Duration":
                sortMode = FileListSortMode.Duration;
                return true;
            default:
                sortMode = default;
                return false;
        }
    }

    private GridView CreateDetailsGridView()
    {
        var gridView = new GridView();
        PopulateDetailsColumns(gridView);
        return gridView;
    }

    private void PopulateDetailsColumns(GridView gridView)
    {
        gridView.Columns.Clear();
        foreach (var setting in GetDetailsColumnSettings().Where(static setting => setting.IsVisible))
            gridView.Columns.Add(CreateDetailsColumn(setting));
    }

    private GridViewColumn CreateDetailsColumn(DetailsColumnSetting setting)
    {
        return setting.ColumnId switch
        {
            DetailsColumnId.Name => new GridViewColumn
            {
                Header = "Name",
                Width = setting.Width,
                CellTemplate = FindApplicationResource<DataTemplate>("DetailsNameCellTemplate")
            },
            DetailsColumnId.Size => new GridViewColumn
            {
                Header = "Size",
                Width = setting.Width,
                HeaderContainerStyle = TryFindResource("RightAlignedColumnHeaderStyle") as Style,
                CellTemplate = FindApplicationResource<DataTemplate>("DetailsSizeCellTemplate")
            },
            DetailsColumnId.Type => new GridViewColumn
            {
                Header = "Item type",
                Width = setting.Width,
                DisplayMemberBinding = new System.Windows.Data.Binding("TypeDescription")
            },
            DetailsColumnId.DateModified => new GridViewColumn
            {
                Header = "Date modified",
                Width = setting.Width,
                DisplayMemberBinding = new System.Windows.Data.Binding("DateModified")
                {
                    // Short date + time in the user's regional format, like the shell column.
                    StringFormat = "{0:g}",
                    ConverterCulture = System.Globalization.CultureInfo.CurrentCulture
                }
            },
            DetailsColumnId.Company => new GridViewColumn
            {
                Header = "Company",
                Width = setting.Width,
                DisplayMemberBinding = new System.Windows.Data.Binding("ShellProperties.Company")
            },
            DetailsColumnId.Version => new GridViewColumn
            {
                Header = "Version",
                Width = setting.Width,
                DisplayMemberBinding = new System.Windows.Data.Binding("ShellProperties.FileVersion")
            },
            DetailsColumnId.Dimensions => new GridViewColumn
            {
                Header = "Dimensions",
                Width = setting.Width,
                DisplayMemberBinding = new System.Windows.Data.Binding("ShellProperties.Dimensions")
            },
            DetailsColumnId.Duration => new GridViewColumn
            {
                Header = "Duration",
                Width = setting.Width,
                DisplayMemberBinding = new System.Windows.Data.Binding("ShellProperties.Duration")
            },
            _ => throw new InvalidOperationException($"Unsupported details column: {setting.ColumnId}")
        };
    }

    private IReadOnlyList<DetailsColumnSetting> GetDetailsColumnSettings()
    {
        return _boundViewModel?.GetDetailsColumnSettings()
            ?? ViewModel.GetDetailsColumnSettings();
    }

    private static T FindApplicationResource<T>(object key) where T : class
    {
        var resource = Application.Current?.TryFindResource(key) as T;
        if (resource != null)
            return resource;

        throw new InvalidOperationException($"Required resource '{key}' was not found.");
    }

    private void ApplyDetailsLayoutToBothPanes()
    {
        if (_isApplyingDetailsLayout)
            return;

        try
        {
            _isApplyingDetailsLayout = true;
            if (_boundFileListViewModel?.ViewMode == "Details")
                ApplyViewMode(FileListView, "Details");
            if (_boundRightFileListViewModel?.ViewMode == "Details")
                ApplyViewMode(RightPaneListView, "Details");
        }
        finally
        {
            _isApplyingDetailsLayout = false;
        }
    }

    private void PersistDetailsColumnLayout(bool saveImmediately)
    {
        if (_isApplyingDetailsLayout || _boundViewModel == null)
            return;

        var snapshot = CaptureDetailsColumnSettings(FileListView)
            ?? CaptureDetailsColumnSettings(RightPaneListView);
        if (snapshot == null)
            return;

        if (saveImmediately)
        {
            _boundViewModel.SaveDetailsColumnSettings(snapshot);
            return;
        }

        _boundViewModel.CurrentSettings.DetailsColumns = snapshot.ToList();
    }

    private IReadOnlyList<DetailsColumnSetting>? CaptureDetailsColumnSettings(ListView listView)
    {
        if (listView.View is not GridView gridView)
            return null;
        if (!ReferenceEquals(listView.ItemTemplate, null) || listView.ItemsPanel != null)
            return null;

        var existing = GetDetailsColumnSettings()
            .ToDictionary(static setting => setting.ColumnId, static setting => new DetailsColumnSetting
            {
                ColumnId = setting.ColumnId,
                Width = setting.Width,
                IsVisible = setting.IsVisible,
                DisplayOrder = setting.DisplayOrder
            });

        var visibleOrder = 0;
        foreach (var column in gridView.Columns)
        {
            if (!TryGetColumnId(column, out var columnId))
                continue;

            existing[columnId] = new DetailsColumnSetting
            {
                ColumnId = columnId,
                Width = GetPersistedColumnWidth(column, existing[columnId].Width),
                IsVisible = true,
                DisplayOrder = visibleOrder++
            };
        }

        foreach (var columnId in DetailsColumnOrder)
        {
            if (!existing.TryGetValue(columnId, out var current))
                continue;
            if (current.IsVisible)
                continue;

            current.DisplayOrder = visibleOrder++;
        }

        return existing.Values
            .OrderBy(static setting => setting.DisplayOrder)
            .ToList();
    }

    private static double GetPersistedColumnWidth(GridViewColumn column, double fallbackWidth)
    {
        if (!double.IsNaN(column.Width) && column.Width > 24)
            return column.Width;

        return column.ActualWidth > 24 ? column.ActualWidth : fallbackWidth;
    }

    private static bool TryGetColumnId(GridViewColumn column, out DetailsColumnId columnId)
    {
        var headerText = column.Header?.ToString()?.TrimEnd(" \u25B2\u25BC".ToCharArray());
        return headerText switch
        {
            "Name" => SetColumnId(DetailsColumnId.Name, out columnId),
            "Size" => SetColumnId(DetailsColumnId.Size, out columnId),
            "Item type" => SetColumnId(DetailsColumnId.Type, out columnId),
            "Date modified" => SetColumnId(DetailsColumnId.DateModified, out columnId),
            "Company" => SetColumnId(DetailsColumnId.Company, out columnId),
            "Version" => SetColumnId(DetailsColumnId.Version, out columnId),
            "Dimensions" => SetColumnId(DetailsColumnId.Dimensions, out columnId),
            "Duration" => SetColumnId(DetailsColumnId.Duration, out columnId),
            _ => SetColumnId(default, out columnId, false)
        };
    }

    private static bool SetColumnId(DetailsColumnId id, out DetailsColumnId columnId, bool result = true)
    {
        columnId = id;
        return result;
    }

    private void AutoSizeVisibleColumns(ListView listView)
    {
        if (listView.View is not GridView gridView)
            return;

        listView.UpdateLayout();
        foreach (var column in gridView.Columns)
        {
            var currentWidth = column.Width;
            column.Width = double.NaN;
            listView.UpdateLayout();
            if (double.IsNaN(column.ActualWidth) || column.ActualWidth <= 24)
                column.Width = currentWidth;
            else
                column.Width = column.ActualWidth;
        }
    }

    private void BeginInlineRename(FileSystemItem item, ListView listView, FileListViewModel? fileListViewModel)
    {
        if (item == null || fileListViewModel == null) return;

        listView.ScrollIntoView(item);
        listView.UpdateLayout();

        var container = listView.ItemContainerGenerator.ContainerFromItem(item) as ListViewItem;
        if (container == null) return;

        var nameTextBlock = FindVisualChildren<TextBlock>(container)
            .FirstOrDefault(tb => tb.Name == "FileNameTextBlock");
        if (nameTextBlock == null) return;

        var point = nameTextBlock.TranslatePoint(new Point(0, 0), listView);
        InlineRenamePopup.PlacementTarget = listView;
        InlineRenamePopup.HorizontalOffset = Math.Max(0, point.X - 2);
        InlineRenamePopup.VerticalOffset = Math.Max(0, point.Y - 1);
        InlineRenameTextBox.Width = Math.Max(180, nameTextBlock.ActualWidth + 18);
        InlineRenameTextBox.Text = item.Name;
        InlineRenamePopup.IsOpen = true;
        _inlineRenameItem = item;
        _inlineRenameFileListViewModel = fileListViewModel;
        _inlineRenameListView = listView;

        InlineRenameTextBox.Focus();
        SelectRenameText(item.Name);
    }

    private void InlineRenameTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitInlineRename();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            CancelInlineRename();
            e.Handled = true;
        }
    }

    private void InlineRenameTextBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (InlineRenamePopup.IsOpen)
            CommitInlineRename();
    }

    private void CommitInlineRename()
    {
        var item = _inlineRenameItem;
        var fileList = _inlineRenameFileListViewModel;
        if (item != null && fileList != null)
        {
            var newName = InlineRenameTextBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(newName) && !string.Equals(newName, item.Name, StringComparison.Ordinal))
            {
                fileList.RenameItem(item, newName);
            }
        }

        CloseInlineRename();
    }

    private void CancelInlineRename()
    {
        CloseInlineRename();
    }

    private void CloseInlineRename()
    {
        InlineRenamePopup.IsOpen = false;
        _inlineRenameItem = null;
        _inlineRenameFileListViewModel = null;
        _inlineRenameListView = null;
    }

    private void SelectRenameText(string fileName)
    {
        var dotIndex = fileName.LastIndexOf('.');
        var isDotFile = dotIndex == 0;
        var hasUsableExtension = dotIndex > 0 && dotIndex < fileName.Length - 1;

        if (hasUsableExtension && !isDotFile)
        {
            InlineRenameTextBox.Select(0, dotIndex);
            return;
        }

        InlineRenameTextBox.SelectAll();
    }

    // DragEnter and DragOver of both file lists. Always handled: an unhandled DragEnter /
    // DragOver makes WPF substitute its own default (Move whenever the source allows it).
    private void UpdateDragEffects(DragEventArgs e, FileListViewModel? fileList)
    {
        e.Handled = true;

        if (e.Data.GetDataPresent(InternalManualReorderFormat))
        {
            e.Effects = DragDropEffects.Move;
            return;
        }

        var destination = fileList == null
            ? null
            : ResolveDropDestination(e.OriginalSource as DependencyObject) ?? fileList.CurrentPath;
        e.Effects = ChooseFileDropEffect(e, destination);
    }

    // What dropping the dragged files on a folder would do - the same answer for the
    // file lists, the folder tree and the tabs, and for drags from Explorer and from
    // this window alike. Real files and folders (CF_HDROP) follow Explorer's rules; a drag
    // that only carries file contents (zip folder item, Outlook attachment, browser
    // download) is copied; anything else (a web link, text) is refused.
    private DragDropEffects ChooseFileDropEffect(DragEventArgs e, string? destination, DragSessionInfo? session = null)
    {
        session ??= GetDragSession(e);
        var effect = session.HasVirtualFiles
            ? DropEffectChooser.ChooseForVirtualFiles(e.AllowedEffects, destination)
            : DropEffectChooser.Choose(e.AllowedEffects, e.KeyStates, session.FirstPath, destination);
        if (effect == DragDropEffects.None)
            LogRefusedDrag(e, destination, session);
        return effect;
    }

    // A drag from another program that this window refuses leaves one entry in
    // %LOCALAPPDATA%\CubicAIExplorer\dragdrop.log - once per drag, not per mouse move and
    // not per folder it passes over - so "I cannot drop here" can be diagnosed. No entry at
    // all means Windows never offered the drag to this window - e.g. it runs as
    // administrator and Explorer does not.
    private void LogRefusedDrag(DragEventArgs e, string? destination, DragSessionInfo session)
    {
        if (session.RefusalLogged)
            return;

        session.RefusalLogged = true;
        if (e.Data.GetDataPresent(InternalDragFormat))
            return;

        string formats;
        try { formats = string.Join(", ", e.Data.GetFormats(false)); }
        catch (COMException ex) { formats = ex.Message; }

        CrashLog.Write(
            $"Drag refused: offered {e.AllowedEffects}, keys {e.KeyStates}, first file '{session.FirstPath}', " +
            $"target '{destination}', formats {formats}",
            null,
            Path.Combine(Path.GetDirectoryName(CrashLog.DefaultPath)!, "dragdrop.log"));
    }

    // DragOver runs on every mouse move; what the drag carries is read once per drag
    // (DragSessionTracker says what "one drag" is), not each time.
    private readonly DragSessionTracker _dragSession = new();

    private DragSessionInfo GetDragSession(DragEventArgs e)
        => _dragSession.Get(e.Data, Environment.TickCount64, () => ReadDragSession(e));

    private DragSessionInfo ReadDragSession(DragEventArgs e)
    {
        var firstPath = GetDroppedPaths(e).FirstOrDefault();
        return new DragSessionInfo
        {
            FirstPath = firstPath,
            HasVirtualFiles = firstPath == null && VirtualFileDropReader.HasVirtualFiles(e.Data)
        };
    }

    // Starts the copy / move of a drop and returns at once. The drop handler has to give
    // Windows its answer before the files are copied: the program the files were dragged
    // from (Explorer) is blocked until then, and the effect has to be set by then too -
    // left alone it stays at everything the source offered, Move included.
    private void StartFileDrop(DragEventArgs e, FileListViewModel fileList, string? destination)
    {
        // The drop itself reads the drag afresh: what is copied must not come from a cache.
        var hover = GetDragSession(e);
        var droppedPaths = GetDroppedPaths(e).ToArray();
        var session = new DragSessionInfo
        {
            FirstPath = droppedPaths.FirstOrDefault(),
            HasVirtualFiles = droppedPaths.Length == 0 && VirtualFileDropReader.HasVirtualFiles(e.Data),
            RefusalLogged = hover.RefusalLogged
        };
        var effect = ChooseFileDropEffect(e, destination, session);
        e.Handled = true;
        _dropLandedInThisWindow = true;
        _dragSession.End();

        if (effect == DragDropEffects.None || destination == null || (droppedPaths.Length == 0 && !session.HasVirtualFiles))
        {
            e.Effects = DragDropEffects.None;
            return;
        }

        if (session.HasVirtualFiles)
        {
            StartVirtualFileDrop(e, fileList, destination, effect);
            return;
        }

        // A move is done here, completely, so the source is told "nothing left to do":
        // answering Move asks it to delete the originals itself.
        var moveFiles = effect == DragDropEffects.Move;
        e.Effects = moveFiles ? DragDropEffects.None : DragDropEffects.Copy;

        Dispatcher.BeginInvoke(new Action(async () =>
            await fileList.ImportDroppedFilesAsync(droppedPaths, destination, moveFiles)));
    }

    // Files that exist only inside the drag (an item of a zip folder shown in Explorer, an
    // Outlook attachment, a file from a browser). Their content can only be asked for here,
    // on this thread, while the drop is being answered - the data object belongs to the
    // other program. So it is first written to a temp folder (the window waits for that;
    // the other program is the one doing the work), and from there the files go to the
    // drop target through the operation queue like any other drop: progress, Cancel, name
    // conflicts, undo, refresh.
    private void StartVirtualFileDrop(DragEventArgs e, FileListViewModel fileList, string destination, DragDropEffects effect)
    {
        VirtualFileDropResult staged;
        var previousCursor = Mouse.OverrideCursor;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            staged = VirtualFileDropReader.Stage(e.Data);
        }
        catch (Exception ex)
        {
            CrashLog.Write("Reading dropped virtual files failed", ex);
            e.Effects = DragDropEffects.None;
            return;
        }
        finally
        {
            Mouse.OverrideCursor = previousCursor;
        }

        // Copy, or Move when that is all the source allows (it then removes its own item).
        e.Effects = staged.TopLevelPaths.Count > 0 ? effect : DragDropEffects.None;

        Dispatcher.BeginInvoke(new Action(async () =>
            await fileList.ImportStagedDropAsync(staged.TopLevelPaths, destination, staged.Errors)));
    }

    private string? ResolveDropDestination(DependencyObject? source)
    {
        var itemContainer = FindVisualParent<ListViewItem>(source);
        if (itemContainer?.DataContext is not FileSystemItem targetItem)
            return null;

        return targetItem.ItemType switch
        {
            FileSystemItemType.Directory => targetItem.FullPath,
            FileSystemItemType.Drive => targetItem.FullPath,
            _ => null
        };
    }

    // --- Dual Pane ---

    private void ViewModel_DualPaneModeChanged(object? sender, EventArgs e)
    {
        var enabled = _boundViewModel?.IsDualPaneMode == true;
        DualPaneSplitterCol.Width = enabled ? GridLength.Auto : new GridLength(0);
        DualPaneCol.Width = enabled ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        UpdatePaneHighlight();
    }

    private void ViewModel_OpenPreferencesRequested(object? sender, EventArgs e)
    {
        var dialog = new PreferencesWindow(ViewModel.CurrentSettings);
        dialog.Owner = this;
        if (dialog.ShowDialog() == true)
        {
            ViewModel.ApplyAndSaveSettings(dialog.Settings);
        }
    }

    private async void ViewModel_SplitFileRequested(object? sender, string? initialPath)
    {
        var dialog = new SplitFileDialog(initialPath) { Owner = this };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            await ViewModel.SplitFileAsync(dialog.SourcePath, dialog.ChunkSizeBytes, dialog.OutputDirectory);
        }
        catch (OperationCanceledException)
        {
            // Status text already reflects cancellation.
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Split failed: {ex.Message}", "Split File", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ViewModel_JoinFileRequested(object? sender, string? initialPath)
    {
        var dialog = new JoinFileDialog(initialPath) { Owner = this };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            await ViewModel.JoinFileAsync(dialog.FirstChunkPath, dialog.OutputPath);
        }
        catch (OperationCanceledException)
        {
            // Status text already reflects cancellation.
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Join failed: {ex.Message}", "Join File", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ViewModel_ChecksumRequested(object? sender, string? initialPath)
    {
        var dialog = new ChecksumDialog(initialPath, ViewModel.ComputeChecksumsAsync) { Owner = this };
        dialog.ShowDialog();
    }

    private void ViewModel_BookmarkPropertiesRequested(object? sender, FileSystemItem item)
    {
        if (ViewModel.CurrentSettings.UseShellContextMenu && !string.IsNullOrWhiteSpace(item.FullPath))
        {
            if (Path.IsPathRooted(item.FullPath) && (File.Exists(item.FullPath) || Directory.Exists(item.FullPath)))
            {
                ViewModel.FileSystemService.ShowNativeProperties(item.FullPath);
                return;
            }
        }

        var dialog = new Views.PropertiesDialog(item);
        dialog.Owner = this;
        dialog.Show();
    }

    private void RightPane_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        ViewModel.ActivateRightPane();
        HandleFileListDoubleClick(ViewModel.RightPaneTab?.FileList, e);
    }

    private static void OpenSelectedInPane(FileListViewModel? fileList)
    {
        if (fileList?.SelectedItem is { } item)
            fileList.OpenItemCommand.Execute(item);
    }

    private void RightPane_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel.ActivateRightPane();
        SyncSelection(RightPaneListView, ViewModel.RightPaneTab?.FileList);
    }

    private void SyncSelection(ListView listView, FileListViewModel? fileList)
    {
        if (fileList == null) return;

        fileList.SelectedItems.Clear();
        foreach (var selected in listView.SelectedItems.OfType<FileSystemItem>())
        {
            fileList.SelectedItems.Add(selected);
        }

        fileList.UpdateSelectionStatus();
    }

    private void RightPane_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        ViewModel.ActivateRightPane();
    }

    private void RightPane_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ViewModel.ActivateRightPane();
        _rightPaneDragStartPoint = e.GetPosition(RightPaneListView);
        _dragStartedOnItem = FindVisualParent<ListViewItem>(e.OriginalSource as DependencyObject) != null;
        KeepSelectionForDrag(RightPaneListView, e);
    }

    private void RightPane_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        CollapseSelectionAfterClick(RightPaneListView);
    }

    // The pressed item when its press was kept from collapsing a multi-selection.
    private ListViewItem? _pressedSelectedItem;

    // A press on one of several selected items: the list would select just that item at
    // once, and the drag that follows would carry one file instead of all of them. The
    // press is taken here (the item still gets the focus); the selection is reduced to the
    // item on mouse-up if no drag started.
    private void KeepSelectionForDrag(ListView listView, MouseButtonEventArgs e)
    {
        _pressedSelectedItem = null;
        var source = e.OriginalSource as DependencyObject;
        var item = FindVisualParent<ListViewItem>(source);
        if (item == null
            || FindVisualParent<TextBoxBase>(source) != null
            || !DragSelection.KeepsSelectionOnPress(item.IsSelected, listView.SelectedItems.Count, e.ClickCount, Keyboard.Modifiers))
        {
            return;
        }

        _pressedSelectedItem = item;
        item.Focus();
        e.Handled = true;
    }

    private void CollapseSelectionAfterClick(ListView listView)
    {
        var item = _pressedSelectedItem;
        _pressedSelectedItem = null;
        if (item == null)
            return;

        var dataItem = listView.ItemContainerGenerator.ItemFromContainer(item);
        if (dataItem != DependencyProperty.UnsetValue)
            listView.SelectedItem = dataItem;
    }

    private void RightPane_MouseMove(object sender, MouseEventArgs e)
    {
        TryInitiateDrag(e, RightPaneListView, _rightPaneDragStartPoint, ViewModel.RightPaneTab?.FileList);
    }

    private void TryInitiateDrag(MouseEventArgs e, ListView listView, Point dragStart, FileListViewModel? fileList)
    {
        // Only a press on an item starts a file drag - not the scroll bar, a column
        // header being resized, or empty space.
        if (e.LeftButton != MouseButtonState.Pressed || !_dragStartedOnItem) return;

        var delta = e.GetPosition(listView) - dragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        if (fileList == null) return;

        // A drag starts: the kept multi-selection is what is dragged, and stays selected.
        _pressedSelectedItem = null;

        var paths = fileList.GetSelectedPathsForTransfer();
        if (paths.Count == 0) return;

        if (fileList.SortMode == FileListSortMode.Manual)
        {
            var manualReorderData = new DataObject();
            manualReorderData.SetData(InternalManualReorderFormat, paths.ToArray());
            DragDrop.DoDragDrop(listView, manualReorderData, DragDropEffects.Move);
            return;
        }

        var dropList = new System.Collections.Specialized.StringCollection();
        dropList.AddRange(paths.ToArray());

        var data = new DataObject();
        data.SetFileDropList(dropList);
        data.SetData(InternalDragFormat, true);

        // Link is offered too: Explorer makes shortcuts on Alt (or Ctrl+Shift).
        _dropLandedInThisWindow = false;
        var result = DragDrop.DoDragDrop(listView, data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
        _dragSession.End();
        if (!_dropLandedInThisWindow)
            RefreshAfterDragOut(paths, result);
    }

    // Set by this window's own drop handlers: such a drop refreshes what it changes itself.
    private bool _dropLandedInThisWindow;

    // The files were dropped on another program. If it moved them (Explorer does on the same
    // drive, or with Shift) they are gone from the folder shown here, and nothing watches
    // the folder. Explorer moves in the background and reports "nothing" rather than "Move",
    // so the first dragged item is looked for a few times, off the UI thread, and the panes
    // showing its folder re-list once it is gone. Three existence checks at most, no listing
    // unless something changed.
    private async void RefreshAfterDragOut(IReadOnlyList<string> paths, DragDropEffects result)
    {
        try
        {
            var probe = paths[0];
            var folders = paths.Select(Path.GetDirectoryName).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var fileSystem = ViewModel.FileSystemService;
            var reportedMove = result.HasFlag(DragDropEffects.Move);

            foreach (var delayMs in new[] { 300, 1500, 5000 })
            {
                await Task.Delay(delayMs);
                var gone = await Task.Run(() => !fileSystem.FileExists(probe) && !fileSystem.DirectoryExists(probe));
                if (gone || reportedMove)
                {
                    reportedMove = false;
                    ViewModel.RefreshPanesShowing(folders);
                }

                if (gone)
                    return;
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write("Refresh after dragging files out failed", ex);
        }
    }

    private bool _dragStartedOnItem;

    private void RightPane_DragEnter(object sender, DragEventArgs e) => UpdateDragEffects(e, ViewModel.RightPaneTab?.FileList);

    private void RightPane_DragOver(object sender, DragEventArgs e) => UpdateDragEffects(e, ViewModel.RightPaneTab?.FileList);

    private void RightPane_Drop(object sender, DragEventArgs e)
    {
        HandleDrop(e, ViewModel.RightPaneTab?.FileList);
    }

    private void BookmarksBar_DragEnter(object sender, DragEventArgs e)
    {
        UpdateBookmarksBarDragState(e);
    }

    private void BookmarksBar_DragOver(object sender, DragEventArgs e)
    {
        UpdateBookmarksBarDragState(e);
        e.Handled = true;
    }

    private void BookmarksBar_DragLeave(object sender, DragEventArgs e)
    {
        SetBookmarksBarDropHighlight(false);
        ClearBookmarkBarDropIndicator();
    }

    private async void DropStackCopyTo_Click(object sender, RoutedEventArgs e)
    {
        await PromptAndTransferDropStackAsync(moveItems: false);
    }

    private async void DropStackMoveTo_Click(object sender, RoutedEventArgs e)
    {
        await PromptAndTransferDropStackAsync(moveItems: true);
    }

    private async Task PromptAndTransferDropStackAsync(bool moveItems)
    {
        if (!ViewModel.HasDropStackItems)
            return;

        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = moveItems ? "Move Drop Stack Items To" : "Copy Drop Stack Items To"
        };

        if (!string.IsNullOrWhiteSpace(ViewModel.CurrentPanePath)
            && Directory.Exists(ViewModel.CurrentPanePath))
        {
            dialog.InitialDirectory = ViewModel.CurrentPanePath;
        }

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            await ViewModel.TransferDropStackAsync(dialog.FolderName, moveItems);
        }
        catch (OperationCanceledException)
        {
            // Status text already reflects cancellation.
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Drop Stack {(moveItems ? "move" : "copy")} failed: {ex.Message}",
                "Drop Stack",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void DropStack_DragEnter(object sender, DragEventArgs e)
    {
        UpdateDropStackDragState(e);
    }

    private void DropStack_DragOver(object sender, DragEventArgs e)
    {
        UpdateDropStackDragState(e);
        e.Handled = true;
    }

    private void DropStack_DragLeave(object sender, DragEventArgs e)
    {
        ViewModel.IsDropStackDropTarget = false;
    }

    private void DropStack_Drop(object sender, DragEventArgs e)
    {
        var droppedPaths = GetDroppedPaths(e).ToArray();
        ViewModel.IsDropStackDropTarget = false;
        if (droppedPaths.Length == 0)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        ViewModel.AddDropStackPaths(droppedPaths);
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void DropStackList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete)
            return;

        ViewModel.DeleteSelectedDropStackItemCommand.Execute(null);
        e.Handled = true;
    }

    private void BookmarksBar_Drop(object sender, DragEventArgs e)
    {
        // Handle bookmark bar reorder
        if (e.Data.GetDataPresent("BookmarkBarItem") && e.Data.GetData("BookmarkBarItem") is BookmarkItem draggedItem)
        {
            var dropIndex = GetBookmarkBarDropIndex(e.GetPosition(BookmarksBarItemsControl));
            var currentIndex = ViewModel.Bookmarks.IndexOf(draggedItem);
            if (currentIndex >= 0 && dropIndex != currentIndex && dropIndex != currentIndex + 1)
            {
                ViewModel.Bookmarks.Remove(draggedItem);
                if (dropIndex > currentIndex) dropIndex--;
                if (dropIndex < 0 || dropIndex > ViewModel.Bookmarks.Count) dropIndex = ViewModel.Bookmarks.Count;
                ViewModel.Bookmarks.Insert(dropIndex, draggedItem);
                ViewModel.SaveBookmarksPublic();
            }
            ClearBookmarkBarDropIndicator();
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            return;
        }

        var droppedDirectories = GetDroppedDirectories(e).ToList();
        foreach (var path in droppedDirectories)
            ViewModel.AddBookmarkFromPath(path, null);

        SetBookmarksBarDropHighlight(false);
        e.Effects = droppedDirectories.Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void UpdateBookmarksBarDragState(DragEventArgs e)
    {
        if (e.Data.GetDataPresent("BookmarkBarItem"))
        {
            e.Effects = DragDropEffects.Move;
            UpdateBookmarkBarDropIndicator(e.GetPosition(BookmarksBarItemsControl));
            return;
        }

        var hasDroppedDirectories = GetDroppedDirectories(e).Any();
        e.Effects = hasDroppedDirectories ? DragDropEffects.Copy : DragDropEffects.None;
        SetBookmarksBarDropHighlight(hasDroppedDirectories);
    }

    private int GetBookmarkBarDropIndex(Point position)
    {
        var panel = FindVisualChild<StackPanel>(BookmarksBarItemsControl);
        if (panel == null) return ViewModel.Bookmarks.Count;

        double offset = 0;
        for (int i = 0; i < panel.Children.Count; i++)
        {
            if (panel.Children[i] is FrameworkElement child)
            {
                var midPoint = offset + child.ActualWidth / 2;
                if (position.X < midPoint)
                    return i;
                offset += child.ActualWidth;
            }
        }
        return ViewModel.Bookmarks.Count;
    }

    private void UpdateBookmarkBarDropIndicator(Point position)
    {
        var panel = FindVisualChild<StackPanel>(BookmarksBarItemsControl);
        if (panel == null) return;

        double offset = 0;
        int dropIndex = panel.Children.Count;
        for (int i = 0; i < panel.Children.Count; i++)
        {
            if (panel.Children[i] is FrameworkElement child)
            {
                var midPoint = offset + child.ActualWidth / 2;
                if (position.X < midPoint)
                {
                    dropIndex = i;
                    break;
                }
                offset += child.ActualWidth;
            }
        }

        // Highlight the button borders to show insertion point
        for (int i = 0; i < panel.Children.Count; i++)
        {
            if (panel.Children[i] is ContentPresenter cp)
            {
                var btn = FindVisualChild<Button>(cp);
                if (btn != null)
                    btn.BorderThickness = new Thickness(
                        i == dropIndex ? 2 : 0, 0,
                        i == dropIndex - 1 && dropIndex == panel.Children.Count ? 0 : 0, 0);
            }
        }
    }

    private void ClearBookmarkBarDropIndicator()
    {
        var panel = FindVisualChild<StackPanel>(BookmarksBarItemsControl);
        if (panel == null) return;
        for (int i = 0; i < panel.Children.Count; i++)
        {
            if (panel.Children[i] is ContentPresenter cp)
            {
                var btn = FindVisualChild<Button>(cp);
                if (btn != null)
                    btn.BorderThickness = new Thickness(0);
            }
        }
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found) return found;
            var result = FindVisualChild<T>(child);
            if (result != null) return result;
        }
        return null;
    }

    private void UpdateDropStackDragState(DragEventArgs e)
    {
        var hasDroppedPaths = GetDroppedPaths(e).Any();
        ViewModel.IsDropStackDropTarget = hasDroppedPaths;
        e.Effects = hasDroppedPaths ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private IEnumerable<string> GetDroppedPaths(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return [];

        var droppedPaths = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (droppedPaths == null || droppedPaths.Length == 0)
            return [];

        return droppedPaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private IEnumerable<string> GetDroppedDirectories(DragEventArgs e)
    {
        return GetDroppedPaths(e)
            .Where(path => ViewModel.FileSystemService.DirectoryExists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private void SetBookmarksBarDropHighlight(bool isActive)
    {
        if (BookmarksBarDropZone == null)
            return;

        BookmarksBarDropZone.BorderBrush = isActive
            ? new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD7))
            : (Brush)FindResource("ClassicPaneBorderBrush");
        BookmarksBarDropZone.Background = isActive
            ? new SolidColorBrush(Color.FromRgb(0xCC, 0xE4, 0xF7))
            : (Brush)FindResource("ClassicChromeBrush");
    }

    private void HandleDrop(DragEventArgs e, FileListViewModel? fileList)
    {
        if (fileList == null)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (e.Data.GetDataPresent(InternalManualReorderFormat))
        {
            var targetItem = (FindVisualParent<ListViewItem>(e.OriginalSource as DependencyObject)?.DataContext as FileSystemItem);
            var targetContainer = FindVisualParent<ListViewItem>(e.OriginalSource as DependencyObject);
            var insertAfterTarget = false;
            if (targetContainer != null)
            {
                var relativePosition = e.GetPosition(targetContainer);
                insertAfterTarget = relativePosition.Y >= targetContainer.ActualHeight / 2;
            }

            e.Effects = fileList.MoveSelectedItemsTo(targetItem?.FullPath, insertAfterTarget)
                ? DragDropEffects.Move
                : DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var destination = ResolveDropDestination(e.OriginalSource as DependencyObject) ?? fileList.CurrentPath;
        StartFileDrop(e, fileList, destination);
    }

    private void UpdatePaneHighlight()
    {
        var rightPaneVisible = _boundViewModel?.IsDualPaneMode == true;
        var rightActive = _boundViewModel?.IsRightPaneActive == true && rightPaneVisible;

        // The active-pane frame only means something with two panes; a single
        // pane sits borderless on the page like the original file view.
        FileListView.BorderBrush = rightActive ? InactivePaneBrush : ActivePaneBrush;
        FileListView.BorderThickness = !rightPaneVisible
            ? new Thickness(0)
            : (rightActive ? new Thickness(1) : new Thickness(2));

        RightPaneListView.BorderBrush = rightActive ? ActivePaneBrush : InactivePaneBrush;
        RightPaneListView.BorderThickness = rightPaneVisible
            ? (rightActive ? new Thickness(2) : new Thickness(1))
            : new Thickness(1);

        RightPaneHeader.BorderBrush = rightActive ? ActivePaneBrush : InactivePaneBrush;
        RightPaneHeader.Background = rightActive
            ? ActiveHeaderGradient
            : (Brush)FindResource("ClassicHeaderBrush");
    }

    // The left column mirrors the original's default dock layout: a tabbed panel
    // group (Bookmarks, Stack, ...) above the Folders panel. Each panel has a
    // visibility flag on the view model; this table is the single place that maps
    // a flag to its tab.
    private sealed record SidePanel(System.Windows.Controls.TabItem Tab, string PropertyName, Func<MainViewModel, bool> IsVisible, Action<MainViewModel, bool> SetVisible);

    private SidePanel[]? _sidePanels;

    private SidePanel[] SidePanels => _sidePanels ??=
    [
        new SidePanel(BookmarksPanelTab, nameof(MainViewModel.IsBookmarksVisible), vm => vm.IsBookmarksVisible, (vm, v) => vm.IsBookmarksVisible = v),
        new SidePanel(QuickviewPanelTab, nameof(MainViewModel.IsPreviewVisible), vm => vm.IsPreviewVisible,
            (vm, v) => { if (vm.IsPreviewVisible != v) vm.TogglePreviewCommand.Execute(null); }),
        new SidePanel(FiltersPanelTab, nameof(MainViewModel.IsFiltersVisible), vm => vm.IsFiltersVisible, (vm, v) => vm.IsFiltersVisible = v),
        new SidePanel(StackPanelTab, nameof(MainViewModel.IsDropStackVisible), vm => vm.IsDropStackVisible, (vm, v) => vm.IsDropStackVisible = v),
        new SidePanel(RecentPanelTab, nameof(MainViewModel.IsRecentFoldersVisible), vm => vm.IsRecentFoldersVisible, (vm, v) => vm.IsRecentFoldersVisible = v),
        new SidePanel(SearchesPanelTab, nameof(MainViewModel.IsSavedSearchesVisible), vm => vm.IsSavedSearchesVisible, (vm, v) => vm.IsSavedSearchesVisible = v),
    ];

    private bool IsSidebarLayoutProperty(string? propertyName)
        => propertyName == nameof(MainViewModel.IsFoldersVisible)
           || Array.Exists(SidePanels, p => p.PropertyName == propertyName);

    private void UpdateSidebarLayout(string? changedProperty = null)
    {
        var vm = _boundViewModel;
        if (vm == null) return;

        var panels = SidePanels;

        // Showing a panel brings it to the front, as in the original.
        var shown = Array.Find(panels, p => p.PropertyName == changedProperty && p.IsVisible(vm));
        if (shown != null)
            SidePanelTabs.SelectedItem = shown.Tab;

        // Never leave a hidden panel selected.
        var selected = Array.Find(panels, p => ReferenceEquals(p.Tab, SidePanelTabs.SelectedItem));
        if (selected == null || !selected.IsVisible(vm))
        {
            var firstVisible = Array.Find(panels, p => p.IsVisible(vm));
            if (firstVisible != null)
                SidePanelTabs.SelectedItem = firstVisible.Tab;
        }

        var groupVisible = Array.Exists(panels, p => p.IsVisible(vm));
        var foldersVisible = vm.IsFoldersVisible;

        PanelGroup.Visibility = groupVisible ? Visibility.Visible : Visibility.Collapsed;
        FoldersPanel.Visibility = foldersVisible ? Visibility.Visible : Visibility.Collapsed;
        SidebarSplitter.Visibility = groupVisible && foldersVisible ? Visibility.Visible : Visibility.Collapsed;

        // A row coming back from hidden restarts the split at half and half; it must
        // not come back as 1* next to a neighbour that a drag left at e.g. 300*.
        var restored = SetSidebarRow(PanelGroupRow, groupVisible) | SetSidebarRow(FoldersRow, foldersVisible);
        if (restored && groupVisible && foldersVisible)
        {
            PanelGroupRow.Height = new GridLength(1, GridUnitType.Star);
            FoldersRow.Height = new GridLength(1, GridUnitType.Star);
        }

        // With every panel closed the whole column (and its splitter) goes away.
        var anyVisible = groupVisible || foldersVisible;
        SidebarGrid.Visibility = anyVisible ? Visibility.Visible : Visibility.Collapsed;
        MainVerticalSplitter.Visibility = anyVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Returns true when the row was hidden and has just been given space again.</summary>
    private static bool SetSidebarRow(RowDefinition row, bool visible)
    {
        if (!visible)
        {
            row.Height = new GridLength(0, GridUnitType.Pixel);
            return false;
        }

        if (row.Height.Value >= 0.0001)
            return false;

        row.Height = new GridLength(1, GridUnitType.Star);
        return true;
    }

    private void SidebarSplitter_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        const double minHeight = 60d;
        var total = PanelGroupRow.ActualHeight + FoldersRow.ActualHeight;
        if (total < minHeight * 2) return;

        var newAbove = Math.Clamp(PanelGroupRow.ActualHeight + e.VerticalChange, minHeight, total - minHeight);

        // Star sizes keep the split proportional when the window is resized.
        PanelGroupRow.Height = new GridLength(newAbove, GridUnitType.Star);
        FoldersRow.Height = new GridLength(total - newAbove, GridUnitType.Star);
    }

    private void PanelGroupClose_Click(object sender, RoutedEventArgs e)
    {
        var vm = _boundViewModel;
        if (vm == null) return;

        var selected = Array.Find(SidePanels, p => ReferenceEquals(p.Tab, SidePanelTabs.SelectedItem));
        selected?.SetVisible(vm, false);
    }

    private void FoldersPanelClose_Click(object sender, RoutedEventArgs e)
    {
        if (_boundViewModel != null)
            _boundViewModel.IsFoldersVisible = false;
    }

    private void MainVerticalSplitter_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        if (_boundViewModel == null) return;
        var newWidth = Math.Max(150, _boundViewModel.SidebarWidth + e.HorizontalChange);
        _boundViewModel.SidebarWidth = newWidth;
    }

    private void DualPaneSplitter_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        if (sender is not FrameworkElement thumb) return;
        var grid = thumb.Parent as Grid;
        if (grid == null) return;

        // Column 0 = left pane, Column 1 = splitter, Column 2 = right pane
        var leftCol = grid.ColumnDefinitions[0];
        var rightCol = DualPaneCol;

        var newLeft = Math.Max(100, leftCol.ActualWidth + e.HorizontalChange);
        var newRight = Math.Max(100, rightCol.ActualWidth - e.HorizontalChange);

        if (newLeft < 100 || newRight < 100) return;

        leftCol.Width = new GridLength(newLeft, GridUnitType.Pixel);
        rightCol.Width = new GridLength(newRight, GridUnitType.Pixel);
    }

    private bool TryGetSelectedFolderTreePath(out string path)
    {
        path = string.Empty;

        if (FolderTree.SelectedItem is not FolderTreeNodeViewModel node || node.IsPlaceholder || string.IsNullOrWhiteSpace(node.FullPath))
            return false;

        path = node.FullPath;
        return true;
    }

    private static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child != null)
        {
            if (child is T match)
                return match;

            child = System.Windows.Media.VisualTreeHelper.GetParent(child);
        }

        return null;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        var childCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < childCount; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T typedChild)
                yield return typedChild;

            foreach (var descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }
}
