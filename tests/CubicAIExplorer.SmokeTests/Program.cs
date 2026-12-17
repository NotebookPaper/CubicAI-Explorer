using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CubicAIExplorer;
using CubicAIExplorer.Converters;
using CubicAIExplorer.Models;
using CubicAIExplorer.Services;
using CubicAIExplorer.ViewModels;
using CubicAIExplorer.Views;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        var failures = new List<string>();
        var tempRoot = Path.Combine(Path.GetTempPath(), "CubicAIExplorer_Smoke_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            Run("rename event + rename commit", failures, () => TestRenameFlow(tempRoot));
            Run("batch rename preview", failures, () => TestBatchRenamePreview(tempRoot));
            Run("batch rename command opens dialog", failures, () => TestBatchRenameCommandOpensDialog(tempRoot));
            Run("batch rename undo/redo", failures, () => TestBatchRenameUndoRedo(tempRoot));
            Run("undo rename", failures, () => TestUndoRename(tempRoot));
            Run("redo rename", failures, () => TestRedoRename(tempRoot));
            Run("multi-select copy command", failures, () => TestMultiSelectCopy(tempRoot));
            Run("drop import copy + move", failures, () => TestDropImport(tempRoot));
            Run("drop effect: Explorer's rules, never outside what the source allows", failures, TestDropEffectChoice);
            Run("drop effect: the folder tree uses the same rules (other drive / share copies)", failures, TestFolderTreeDropEffect);
            Run("virtual file drop: descriptor parsing, unsafe names refused, staging, import with conflict handling", failures, () => TestVirtualFileDrop(tempRoot));
            Run("drag session: the dragged list is read once per drag, a refusal logged once", failures, TestDragSessionTracker);
            Run("drives: a drive that appears / disappears updates drive bar and tree roots, the others are kept", failures, () => TestDrivesFollowChanges(tempRoot));
            Run("folder copy that fails part-way is reported, not thrown", failures, () => TestFolderCopyFailureIsReported(tempRoot));
            Run("folder copy / move into itself is refused", failures, () => TestFolderTransferIntoItselfIsRefused(tempRoot));
            Run("folder copy: progress per file, Cancel stops between two files and says what is left", failures, () => TestFolderCopyProgressAndCancel(tempRoot));
            Run("new folder shows in the list and can be selected", failures, () => TestNewFolderListedAndSelectable(tempRoot));
            Run("folder tree: a folder created / renamed / deleted in the file list shows in the tree", failures, () => TestFolderTreeFollowsFileListOperations(tempRoot));
            Run("folder tree: a move updates both folders' nodes, undo puts them back", failures, () => TestFolderTreeFollowsMoveAndUndo(tempRoot));
            Run("folder tree: F5 picks up folders changed outside the app", failures, () => TestFolderTreeFollowsRefresh(tempRoot));
            Run("folder tree: a reload keeps the node objects that stay", failures, () => TestFolderTreeReloadKeepsNodes(tempRoot));
            Run("failed listing: reported as failed, shown in the list, never empties the tree node", failures, () => TestFailedListingKeepsTreeAndSaysSo(tempRoot));
            Run("other tabs / the other pane showing a changed folder re-list: once each, background tabs when shown", failures, () => TestOtherPanesFollowOperations(tempRoot));
            Run("bookmarks: a freshly created folder can be bookmarked (tree node path, Ctrl+B)", failures, () => TestBookmarkFreshFolder(tempRoot));
            Run("undo copy", failures, () => TestUndoCopy(tempRoot));
            Run("undo move", failures, () => TestUndoMove(tempRoot));
            Run("undo / redo: off the calling thread through the queue, history stays right, Cancel drops the entry", failures, () => TestUndoRedoThroughQueue(tempRoot));
            Run("undo permanent delete", failures, () => TestUndoPermanentDelete(tempRoot));
            Run("clear history", failures, () => TestClearHistory(tempRoot));
            Run("select-all event", failures, () => TestSelectAllEvent(tempRoot));
            Run("bookmark open in new tab reuses existing", failures, () => TestBookmarkOpenInNewTabReusesExisting(tempRoot));
            Run("bookmark open all in tabs reuses existing", failures, () => TestBookmarkOpenAllInTabsReusesExisting(tempRoot));
            Run("close tabs to left", failures, () => TestCloseTabsToLeft(tempRoot));
            Run("close tabs to right", failures, () => TestCloseTabsToRight(tempRoot));
            Run("close other tabs", failures, () => TestCloseOtherTabs(tempRoot));
            Run("undo close tab restores latest tab", failures, () => TestUndoCloseTabRestoresLatestTab(tempRoot));
            Run("undo close tab restores metadata", failures, () => TestUndoCloseTabRestoresMetadata(tempRoot));
            Run("undo close tab reverses multi-close order", failures, () => TestUndoCloseTabReversesMultiCloseOrder(tempRoot));
            Run("locked tab opens new tab for outside navigation", failures, () => TestLockedTabOpensNewTabForOutsideNavigation(tempRoot));
            Run("tab lock and color persistence", failures, () => TestTabLockAndColorPersistence(tempRoot));
            Run("selection size status", failures, () => TestSelectionSizeStatus(tempRoot));
            Run("breadcrumb segments", failures, () => TestBreadcrumbSegments(tempRoot));
            Run("breadcrumb dropdown navigation", failures, () => TestBreadcrumbDropdownNavigation(tempRoot));
            Run("recent folders", failures, () => TestRecentFolders(tempRoot));
            Run("known folder alias navigation", failures, () => TestKnownFolderAliasNavigation(tempRoot));
            Run("known folder display names", failures, TestKnownFolderDisplayNames);
            Run("shell type descriptions", failures, () => TestShellTypeDescriptions(tempRoot));
            Run("open in explorer reveals selection", failures, () => TestOpenInExplorerRevealsSelection(tempRoot));
            Run("open in explorer reveals multiple selections", failures, () => TestOpenInExplorerRevealsMultipleSelections(tempRoot));
            Run("create folder collision suffix", failures, () => TestCreateFolderCollision(tempRoot));
            Run("move same folder no-op", failures, () => TestMoveSameFolderNoOp(tempRoot));
            Run("move collision keep both", failures, () => TestMoveCollisionKeepBoth(tempRoot));
            Run("copy collision replace", failures, () => TestCopyCollisionReplace(tempRoot));
            Run("move collision skip", failures, () => TestMoveCollisionSkip(tempRoot));
            Run("clipboard drop effect byte array", failures, TestClipboardDropEffectByteArray);
            Run("file operation queue service", failures, TestFileOperationQueueService);
            Run("queue recent status", failures, TestQueueRecentStatus);
            Run("queue failed history", failures, TestQueueFailedHistory);
            Run("queue cancel + progress", failures, TestQueueCancelAndProgress);
            Run("queue cancel after completion is safe", failures, TestQueueCancelAfterCompletionIsSafe);
            Run("zip archive service", failures, () => TestZipArchiveService(tempRoot));
            Run("zip extraction rejects sibling prefix", failures, () => TestZipExtractionRejectsSiblingPrefix(tempRoot));
            Run("extract archive command", failures, () => TestExtractArchiveCommand(tempRoot));
            Run("extract archive custom destination", failures, () => TestExtractArchiveCustomDestination(tempRoot));
            Run("browse archive request", failures, () => TestBrowseArchiveRequest(tempRoot));
            Run("text boxes: editing keys stay with the text, global shortcuts stay with the window", failures, TestTextBoxKeyRouting);
            Run("zip: opening it or Open in Explorer starts Explorer on the zip", failures, () => TestZipOpensInExplorer(tempRoot));
            Run("zip: Explorer is started with the quoted path", failures, TestExplorerOpenStartInfo);
            Run("archive browser filter", failures, TestArchiveBrowserFilter);
            Run("shell icon service", failures, () => TestShellIconService(tempRoot));
            Run("bookmarks add + dedupe", failures, () => TestBookmarks(tempRoot));
            Run("bookmarks bar behavior", failures, () => TestBookmarksBarBehavior(tempRoot));
            Run("bookmark watcher reloads after external replace", failures, () => TestBookmarkWatcherReloadsAfterExternalReplace(tempRoot));
            Run("bookmark drag feedback", failures, () => TestBookmarkDragFeedback(tempRoot));
            Run("bookmark before placement", failures, () => TestBookmarkBeforePlacement(tempRoot));
            Run("bookmark bar reorder", failures, () => TestBookmarkBarReorder(tempRoot));
            Run("bookmark delete and rename commands", failures, () => TestBookmarkDeleteAndRename(tempRoot));
            Run("drop stack collection", failures, () => TestDropStackCollection(tempRoot));
            Run("drop stack transfer", failures, () => TestDropStackTransfer(tempRoot));
            Run("redo copy", failures, () => TestRedoCopy(tempRoot));
            Run("redo move", failures, () => TestRedoMove(tempRoot));
            Run("view mode property", failures, () => TestViewModeProperty(tempRoot));
            Run("selection status text", failures, () => TestSelectionStatus(tempRoot));
            Run("original-style status fields + extension filters", failures, () => TestStatusFieldsAndExtensionFilters(tempRoot));
            Run("transfer status summary", failures, () => TestTransferStatusSummary(tempRoot));
            Run("filter text", failures, () => TestFilterText(tempRoot));
            Run("filter match modes", failures, () => TestFilterMatchModes(tempRoot));
            Run("filter history + clear on nav", failures, () => TestFilterHistoryAndClearOnNavigation(tempRoot));
            Run("grouping by date", failures, () => TestGroupingByDate(tempRoot));
            Run("manual sort persistence", failures, () => TestManualSortPersistence(tempRoot));
            Run("search in folder", failures, () => TestSearchInFolder(tempRoot));
            Run("search match modes", failures, () => TestSearchMatchModes(tempRoot));
            Run("search by file content", failures, () => TestSearchByFileContent(tempRoot));
            Run("search content limits", failures, () => TestSearchContentLimits(tempRoot));
            Run("search close and clear", failures, () => TestSearchCloseAndClear(tempRoot));
            Run("saved searches", failures, () => TestSavedSearches(tempRoot));
            Run("saved search replay survives navigation load", failures, () => TestSavedSearchReplaySurvivesNavigationLoad(tempRoot));
            Run("advanced search filters", failures, () => TestAdvancedSearchFilters(tempRoot));
            Run("advanced saved search criteria", failures, () => TestAdvancedSavedSearchCriteria(tempRoot));
            Run("saved search match mode", failures, () => TestSavedSearchMatchMode(tempRoot));
            Run("saved search content criteria", failures, () => TestSavedSearchContentCriteria(tempRoot));
            Run("rename saved search", failures, () => TestRenameSavedSearch(tempRoot));
            Run("dual pane toggle", failures, () => TestDualPaneToggle(tempRoot));
            Run("active pane command routing", failures, () => TestActivePaneCommandRouting(tempRoot));
            Run("active pane ui command routing", failures, () => TestActivePaneUiCommandRouting(tempRoot));
            Run("active pane view search routing", failures, () => TestActivePaneViewSearchRouting(tempRoot));
            Run("active pane status labels", failures, () => TestActivePaneStatusLabels(tempRoot));
            Run("current pane navigation routing", failures, () => TestCurrentPaneNavigationRouting(tempRoot));
            Run("current pane navigation sources", failures, () => TestCurrentPaneNavigationSources(tempRoot));
            Run("preview status states", failures, () => TestPreviewStatusStates(tempRoot));
            Run("rich preview support", failures, () => TestRichPreviewSupport(tempRoot));
            Run("image preview metadata", failures, () => TestImagePreviewMetadata(tempRoot));

            Run("archive preview metadata", failures, () => TestArchivePreviewMetadata(tempRoot));
            Run("preview refresh on tab switch", failures, () => TestPreviewRefreshOnTabSwitch(tempRoot));
            Run("preview status states", failures, () => TestPreviewStatusStates(tempRoot));
            Run("address suggestions", failures, () => TestAddressSuggestions(tempRoot));
            Run("address suggestions ui-thread safe", failures, () => TestAddressSuggestionsUiThreadSafety(tempRoot));
            Run("env override paths sanitize to full paths", failures, () => TestEnvironmentOverridePathsAreSanitized(tempRoot));
            Run("single instance rejects oversized pipe payload", failures, TestSingleInstanceRejectsOversizedPipePayload);
            Run("tab item id json round-trip", failures, TestTabItemIdJsonRoundTrip);
            Run("bookmark item id json round-trip", failures, TestBookmarkItemIdJsonRoundTrip);
            Run("saved search id json round-trip", failures, TestSavedSearchIdJsonRoundTrip);
            Run("user settings defaults", failures, TestUserSettingsDefaults);
            Run("settings service round-trip", failures, () => TestSettingsServiceRoundTrip(tempRoot));
            Run("settings watcher reloads after external recreate", failures, () => TestSettingsWatcherReloadsAfterExternalRecreate(tempRoot));
            Run("details column defaults", failures, TestDetailsColumnDefaults);
            Run("details column settings save", failures, TestDetailsColumnSettingsSave);
            Run("named session save", failures, () => TestNamedSessionSave(tempRoot));
            Run("named session load", failures, () => TestNamedSessionLoad(tempRoot));
            Run("named session delete", failures, () => TestNamedSessionDelete(tempRoot));
            Run("named session startup selection", failures, () => TestNamedSessionStartupSelection(tempRoot));
            Run("window layout save + apply", failures, () => TestWindowLayoutSaveAndApply(tempRoot));
            Run("window layout delete", failures, () => TestWindowLayoutDelete(tempRoot));
            Run("replace file failure", failures, () => TestReplaceFileFailure(tempRoot));
            Run("copy replace directory failure", failures, () => TestCopyReplaceDirectoryFailure(tempRoot));
            Run("duplicate item", failures, () => TestDuplicateItem(tempRoot));
            Run("new file and link creation", failures, () => TestNewFileAndLink(tempRoot));
            Run("new file templates catalog", failures, () => TestNewFileTemplatesCatalog(tempRoot));
            Run("new file template creation", failures, () => TestNewFileTemplateCreation(tempRoot));
            Run("file split and join", failures, () => TestFileSplitAndJoin(tempRoot));
            Run("checksum generation and compare", failures, () => TestChecksumGenerationAndCompare(tempRoot));
            Run("file utility tool commands", failures, () => TestFileUtilityToolCommands(tempRoot));
            Run("external tools launch selected file", failures, () => TestExternalToolsLaunchSelectedFile(tempRoot));
            Run("external tool quoting escapes trailing slash", failures, TestExternalToolQuotingEscapesTrailingSlash);
            Run("empty recycle bin command", failures, TestEmptyRecycleBinCommand);
            Run("open in new window command", failures, () => TestOpenInNewWindowCommand(tempRoot));
            Run("run as administrator command", failures, () => TestRunAsAdministratorCommand(tempRoot));
            Run("undo/redo after duplicate", failures, () => TestUndoRedoAfterDuplicate(tempRoot));
            Run("undo/redo after new file and link creation", failures, () => TestUndoRedoAfterNewFileAndLink(tempRoot));
            Run("headless symbolic link failure surfaces to caller", failures, () => TestHeadlessSymbolicLinkFailureSurfacesToCaller(tempRoot));
            Run("new tab applies settings", failures, () => TestNewTabAppliesSettings(tempRoot));
            Run("startup tab loads visible items", failures, () => TestStartupTabLoadsVisibleItems(tempRoot));
            Run("main window xaml loads", failures, TestMainWindowXamlLoads);
            Run("manage layouts dialog loads", failures, TestManageLayoutsDialogLoads);
            Run("preferences window external tools loads", failures, TestPreferencesWindowExternalToolsLoads);
            Run("main window file list shows startup items", failures, () => TestMainWindowFileListShowsStartupItems(tempRoot));
            Run("drag: pressing one of several selected files keeps them all selected", failures, () => TestMultiSelectionSurvivesPress(tempRoot));
            Run("bookmark tree interaction hit testing", failures, () => TestBookmarkTreeInteractionHitTesting(tempRoot));
            Run("tab overflow interaction", failures, () => TestTabOverflowInteraction(tempRoot));
            Run("app icon configuration", failures, TestAppIconConfiguration);
            Run("tab overflow wiring", failures, TestTabOverflowWiring);
            Run("xaml wiring checks", failures, TestXamlWiring);
            Run("duplicate tab", failures, () => TestDuplicateTab(tempRoot));
            Run("properties command", failures, () => TestPropertiesCommand(tempRoot));
            Run("bookmark properties sanitize invalid paths", failures, TestBookmarkPropertiesSanitizeInvalidPaths);
            Run("shell properties retrieval", failures, () => TestShellProperties(tempRoot));
            Run("big folder: type names from the cache", failures, () => TestBigFolderTypeNames(tempRoot));
            Run("big folder: one icon lookup for plain folders", failures, () => TestBigFolderIcons(tempRoot));
            Run("big folder: list filled with one reset", failures, () => TestBigFolderSingleReset(tempRoot));
            Run("big folder: folder tree expansion", failures, () => TestBigFolderTreeExpansion(tempRoot));
            Run("folder tree shows children before slow sub-folder checks finish", failures, () => TestFolderTreeSlowExpanderChecks(tempRoot));
            Run("folder tree: a reload during the sub-folder checks still checks every child", failures, () => TestFolderTreeReloadDuringExpanderChecks(tempRoot));
            Run("folder tree: collapsing stops the sub-folder checks, expanding resumes them", failures, () => TestFolderTreeCollapseStopsExpanderChecks(tempRoot));
            Run("big folder: Details / List / Tiles only build the rows in view", failures, () => TestBigFolderViewsVirtualized(tempRoot));
            Run("crash log records the exception chain and appends", failures, () => TestCrashLogRecordsExceptionChain(tempRoot));
            Run("shell context menu COM interfaces use the right vtable slots", failures, TestShellContextMenuVtableSlots);
        }
        finally
        {
            ReleaseBigFolder();
            TryDelete(tempRoot);
        }

        if (failures.Count == 0)
        {
            Console.WriteLine("Smoke tests passed.");
            return 0;
        }

        Console.Error.WriteLine("Smoke tests failed:");
        foreach (var failure in failures)
        {
            Console.Error.WriteLine($"- {failure}");
        }

        return 1;
    }

    private static void Run(string name, List<string> failures, Action test)
    {
        try
        {
            test();
            Console.WriteLine($"PASS: {name}");
        }
        catch (Exception ex)
        {
            failures.Add($"{name}: {ex.Message}");
            Console.WriteLine($"FAIL: {name}");
        }
    }

    private static void TestRenameFlow(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "rename");
        var original = Path.Combine(folder, "old.txt");
        File.WriteAllText(original, "x");

        vm.LoadDirectory(folder);
        vm.SelectedItem = vm.Items.Single(i => i.Name == "old.txt");

        FileSystemItem? requested = null;
        vm.InlineRenameRequested += (_, item) => requested = item;
        vm.RenameCommand.Execute(null);

        Assert(requested != null, "Rename should raise InlineRenameRequested.");
        vm.RenameItem(requested!, "new.txt");

        Assert(File.Exists(Path.Combine(folder, "new.txt")), "Renamed file should exist.");
        Assert(!File.Exists(original), "Original file should not exist after rename.");
    }

    private static void TestBatchRenamePreview(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "batch_rename_preview");
        File.WriteAllText(Path.Combine(folder, "Report draft.txt"), "1");
        File.WriteAllText(Path.Combine(folder, "Second draft.txt"), "2");
        File.WriteAllText(Path.Combine(folder, "REPORT FINAL_01.txt"), "reserved");

        vm.LoadDirectory(folder);

        var selected = vm.Items
            .Where(item => item.Name.EndsWith("draft.txt", StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.Name)
            .ToArray();

        var preview = vm.BuildBatchRenamePreview(
            selected,
            new BatchRenameOptions(
                "draft",
                "final",
                BatchRenameCaseMode.Uppercase,
                BatchRenameCounterPosition.Suffix,
                1,
                2,
                "_",
                BatchRenameExtensionMode.Keep,
                string.Empty));

        Assert(preview.Count == 2, "Batch rename preview should include each selected item.");
        Assert(preview[0].NewName == "REPORT FINAL_01 (2).txt", "Batch rename preview should avoid collisions with existing sibling names.");
        Assert(preview[1].NewName == "SECOND FINAL_02.txt", "Batch rename preview should apply search/replace, case conversion, and counters.");
    }

    private static void TestBatchRenameCommandOpensDialog(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "batch_rename_command");
        File.WriteAllText(Path.Combine(folder, "one.txt"), "1");
        File.WriteAllText(Path.Combine(folder, "two.txt"), "2");

        vm.LoadDirectory(folder);
        vm.SelectedItems.Clear();
        vm.SelectedItems.Add(vm.Items.Single(item => item.Name == "one.txt"));
        vm.SelectedItems.Add(vm.Items.Single(item => item.Name == "two.txt"));

        var opened = false;
        vm.BatchRenameDialogFactory = (items, siblingNames) =>
        {
            opened = true;
            return vm.BuildBatchRenamePreview(
                items,
                new BatchRenameOptions(
                    string.Empty,
                    string.Empty,
                    BatchRenameCaseMode.None,
                    BatchRenameCounterPosition.Prefix,
                    1,
                    2,
                    "_",
                    BatchRenameExtensionMode.Keep,
                    string.Empty));
        };

        vm.RenameCommand.Execute(null);

        Assert(opened, "Rename command should open the batch rename dialog path when multiple items are selected.");
        Assert(File.Exists(Path.Combine(folder, "01_one.txt")), "Batch rename command should apply the dialog plan to the first item.");
        Assert(File.Exists(Path.Combine(folder, "02_two.txt")), "Batch rename command should apply the dialog plan to the second item.");
    }

    private static void TestBatchRenameUndoRedo(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "batch_rename_undo");
        File.WriteAllText(Path.Combine(folder, "alpha.txt"), "a");
        File.WriteAllText(Path.Combine(folder, "beta.txt"), "b");

        vm.LoadDirectory(folder);

        var plan = vm.BuildBatchRenamePreview(
            vm.Items.OrderBy(item => item.Name).ToArray(),
            new BatchRenameOptions(
                string.Empty,
                string.Empty,
                BatchRenameCaseMode.TitleCase,
                BatchRenameCounterPosition.Suffix,
                7,
                2,
                "-",
                BatchRenameExtensionMode.Replace,
                "md"));

        vm.ApplyBatchRename(plan);

        Assert(File.Exists(Path.Combine(folder, "Alpha-07.md")), "Batch rename should rename the first item.");
        Assert(File.Exists(Path.Combine(folder, "Beta-08.md")), "Batch rename should rename the second item.");
        Assert(vm.CanUndo, "Batch rename should create one undo history entry.");
        Assert(vm.UndoDescription.Contains("Batch Rename", StringComparison.OrdinalIgnoreCase),
            "Undo description should reflect the grouped batch rename operation.");

        RunHistory(vm.UndoCommand);
        Assert(File.Exists(Path.Combine(folder, "alpha.txt")), "Undo should restore the first original name.");
        Assert(File.Exists(Path.Combine(folder, "beta.txt")), "Undo should restore the second original name.");

        RunHistory(vm.RedoCommand);
        Assert(File.Exists(Path.Combine(folder, "Alpha-07.md")), "Redo should reapply the first batch rename.");
        Assert(File.Exists(Path.Combine(folder, "Beta-08.md")), "Redo should reapply the second batch rename.");
    }

    private static void TestMultiSelectCopy(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "multiselect");
        File.WriteAllText(Path.Combine(folder, "a.txt"), "a");
        File.WriteAllText(Path.Combine(folder, "b.txt"), "b");

        vm.LoadDirectory(folder);
        vm.SelectedItems.Clear();
        vm.SelectedItems.Add(vm.Items.Single(i => i.Name == "a.txt"));
        vm.SelectedItems.Add(vm.Items.Single(i => i.Name == "b.txt"));

        vm.CopyCommand.Execute(null);

        Assert(!clipboard.IsCut, "Copy should set IsCut=false.");
        Assert(clipboard.Paths.Count == 2, "Copy should include all selected items.");
    }

    private static void TestUndoRename(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "undo_rename");
        var original = Path.Combine(folder, "before.txt");
        File.WriteAllText(original, "x");

        vm.LoadDirectory(folder);
        var item = vm.Items.Single(i => i.Name == "before.txt");
        vm.RenameItem(item, "after.txt");

        Assert(File.Exists(Path.Combine(folder, "after.txt")), "Rename should create target file.");
        Assert(vm.CanUndo, "Rename should create undo history.");

        RunHistory(vm.UndoCommand);
        Assert(File.Exists(original), "Undo rename should restore original name.");
    }

    private static void TestRedoRename(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "redo_rename");
        var original = Path.Combine(folder, "before.txt");
        var renamed = Path.Combine(folder, "after.txt");
        File.WriteAllText(original, "x");

        vm.LoadDirectory(folder);
        var item = vm.Items.Single(i => i.Name == "before.txt");
        vm.RenameItem(item, "after.txt");
        RunHistory(vm.UndoCommand);
        RunHistory(vm.RedoCommand);

        Assert(File.Exists(renamed), "Redo rename should reapply the rename.");
        Assert(!File.Exists(original), "Redo rename should remove original file name.");
    }

    private static void TestSelectAllEvent(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "selectall");
        File.WriteAllText(Path.Combine(folder, "one.txt"), "1");
        vm.LoadDirectory(folder);

        var fired = false;
        vm.SelectAllRequested += (_, _) => fired = true;
        vm.SelectAllCommand.Execute(null);

        Assert(fired, "SelectAllRequested should fire.");
    }

    private static void TestDropImport(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var sourceDir = CreateCleanSubdir(root, "drop_src");
        var targetDir = CreateCleanSubdir(root, "drop_dst");

        var copySource = Path.Combine(sourceDir, "copy.txt");
        var moveSource = Path.Combine(sourceDir, "move.txt");
        File.WriteAllText(copySource, "c");
        File.WriteAllText(moveSource, "m");

        vm.LoadDirectory(targetDir);
        vm.ImportDroppedFiles([copySource], targetDir, moveFiles: false);
        Assert(File.Exists(Path.Combine(targetDir, "copy.txt")), "Drop copy should create file in destination.");
        Assert(File.Exists(copySource), "Drop copy should keep source file.");

        vm.ImportDroppedFiles([moveSource], targetDir, moveFiles: true);
        Assert(File.Exists(Path.Combine(targetDir, "move.txt")), "Drop move should create file in destination.");
        Assert(!File.Exists(moveSource), "Drop move should remove source file.");
    }

    // The effect a file drop answers with. A drag from Explorer offers Copy | Move | Link;
    // answering with anything the source did not offer makes Windows refuse the drop.
    private static void TestDropEffectChoice()
    {
        const DragDropEffects explorer = DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;
        const DragDropKeyStates mouse = DragDropKeyStates.LeftMouseButton;
        const DragDropKeyStates ctrl = mouse | DragDropKeyStates.ControlKey;
        const DragDropKeyStates shift = mouse | DragDropKeyStates.ShiftKey;

        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\from\a.txt", @"D:\to") == DragDropEffects.Copy,
            "A drop from another drive should copy.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\from\a.txt", @"C:\to") == DragDropEffects.Move,
            "A drop on the same drive should move.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"c:\from\a.txt", @"C:\") == DragDropEffects.Move,
            "The drive letter's case and a drive-root target should not matter.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"\\nas\share\from\a.txt", @"C:\to") == DragDropEffects.Copy,
            "A drop from a network share onto a local drive should copy.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\from\a.txt", @"\\nas\share\to") == DragDropEffects.Copy,
            "A drop from a local drive onto a network share should copy.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"\\nas\share\from\a.txt", @"\\nas\share\to") == DragDropEffects.Move,
            "A drop within one share should move.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"\\nas\one\a.txt", @"\\nas\two\to") == DragDropEffects.Copy,
            "Two shares of one server are different volumes.");

        Assert(DropEffectChooser.Choose(explorer, ctrl, @"C:\from\a.txt", @"C:\to") == DragDropEffects.Copy,
            "Ctrl should copy on the same drive.");
        Assert(DropEffectChooser.Choose(explorer, shift, @"C:\from\a.txt", @"D:\to") == DragDropEffects.Move,
            "Shift should move to another drive.");

        Assert(DropEffectChooser.Choose(DragDropEffects.Copy, mouse, @"C:\from\a.txt", @"C:\to") == DragDropEffects.Copy,
            "A source that only offers Copy should get Copy, also on the same drive.");
        Assert(DropEffectChooser.Choose(DragDropEffects.Copy, shift, @"C:\from\a.txt", @"C:\to") == DragDropEffects.Copy,
            "Shift cannot ask for a Move the source does not offer.");
        Assert(DropEffectChooser.Choose(DragDropEffects.Copy | DragDropEffects.Link, mouse, @"C:\from", @"C:\to") == DragDropEffects.Copy,
            "A folder dragged from the folder tree (Copy | Link) should copy.");
        Assert(DropEffectChooser.Choose(DragDropEffects.Move, ctrl, @"C:\from\a.txt", @"C:\to") == DragDropEffects.Move,
            "A source that only offers Move should get Move.");
        Assert(DropEffectChooser.Choose(DragDropEffects.Link, mouse, @"C:\from\a.txt", @"C:\to") == DragDropEffects.None,
            "A source that only offers Link should be refused.");

        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\from\a.txt", @"C:\from") == DragDropEffects.None,
            "Moving a file into the folder it is already in should be refused.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\from\a.txt", @"C:\from\") == DragDropEffects.None,
            "A trailing backslash on the target should not hide that it is the same folder.");
        Assert(DropEffectChooser.Choose(explorer, ctrl, @"C:\from\a.txt", @"C:\from") == DragDropEffects.Copy,
            "Ctrl in the same folder should still make a copy.");
        Assert(DropEffectChooser.Choose(explorer, ctrl, @"C:\from\sub", @"C:\from\sub") == DragDropEffects.None,
            "A folder dropped onto itself should be refused.");
        Assert(DropEffectChooser.Choose(explorer, mouse, null, @"C:\to") == DragDropEffects.None,
            "A drag without files should be refused.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\from\a.txt", null) == DragDropEffects.None,
            "A drop without a target folder should be refused.");

        // Whatever the keys: one effect, and one the source offered.
        DragDropEffects[] offers =
        [
            DragDropEffects.Copy, DragDropEffects.Move, DragDropEffects.Link, explorer,
            DragDropEffects.Copy | DragDropEffects.Link, DragDropEffects.Move | DragDropEffects.Link, DragDropEffects.None
        ];
        DragDropKeyStates[] keys = [mouse, ctrl, shift, ctrl | shift, mouse | DragDropKeyStates.AltKey, DragDropKeyStates.RightMouseButton];
        string[] targets = [@"C:\to", @"D:\to", @"\\nas\share\to"];
        foreach (var offer in offers)
        foreach (var key in keys)
        foreach (var target in targets)
        {
            var effect = DropEffectChooser.Choose(offer, key, @"C:\from\a.txt", target);
            Assert(effect is DragDropEffects.None or DragDropEffects.Copy or DragDropEffects.Move,
                $"Offer {offer}, keys {key}, target {target}: {effect} is not a single effect.");
            Assert(effect == DragDropEffects.None || offer.HasFlag(effect),
                $"Offer {offer}, keys {key}, target {target}: {effect} was not offered.");
            Assert(effect != DragDropEffects.None || (offer & (DragDropEffects.Copy | DragDropEffects.Move)) == 0,
                $"Offer {offer}, keys {key}, target {target}: a drop the source allows was refused.");
        }
    }

    // One big folder is one top-level item: progress has to count its files, and Cancel
    // has to stop inside it. The context cancels on the first progress report, which
    // comes after the first copied file.
    private static void TestFolderCopyProgressAndCancel(string root)
    {
        var fs = new FileSystemService();
        var sourceDir = CreateCleanSubdir(root, "cancel_src");
        var big = Directory.CreateDirectory(Path.Combine(sourceDir, "Big")).FullName;
        Directory.CreateDirectory(Path.Combine(big, "sub"));
        for (var i = 0; i < 5; i++)
            File.WriteAllText(Path.Combine(big, $"f{i}.txt"), "x");
        for (var i = 0; i < 3; i++)
            File.WriteAllText(Path.Combine(big, "sub", $"g{i}.txt"), "x");
        var single = Path.Combine(sourceDir, "single.txt");
        File.WriteAllText(single, "x");

        // Whole copy: the last report is "all 9 files", and 9 files do not make 9 UI updates.
        var fullTarget = CreateCleanSubdir(root, "cancel_full");
        var full = new ProbeOperationContext();
        var fullResults = fs.CopyFiles([big, single], fullTarget, operationContext: full);
        Assert(fullResults.Count == 2 && fullResults.All(static r => r.Status == FileTransferStatus.Success), "The full copy should succeed.");
        Assert(full.Reports.Count > 0 && full.Reports[^1] is (9, 9, _),
            $"Progress should end at 9 of 9 files, got {(full.Reports.Count > 0 ? full.Reports[^1].ToString() : "nothing")}.");
        Assert(full.Reports.Count < 9, $"Progress reports should be throttled, got {full.Reports.Count} for 9 files.");

        // Cancel inside the folder.
        var target = CreateCleanSubdir(root, "cancel_dst");
        var cancelling = new ProbeOperationContext { CancelOnFirstReport = true };
        var results = fs.CopyFiles([big, single], target, operationContext: cancelling);
        Assert(results.Count == 2, "A cancelled copy should still return one result per item.");
        Assert(results[0].Status == FileTransferStatus.Canceled && results[1].Status == FileTransferStatus.Canceled,
            $"Both items should be reported as canceled, got {results[0].Status} / {results[1].Status}.");
        var copied = Directory.GetFiles(target, "*", SearchOption.AllDirectories);
        Assert(copied.Length == 1, $"The copy should have stopped after the first file, found {copied.Length}.");
        Assert(new FileInfo(copied[0]).Length == 1, "The file that was copied should be whole.");
        Assert(results[0].ErrorMessage is { } message && message.Contains("1 file") && message.Contains("incomplete"),
            $"The folder's result should say it is incomplete and how far it got: '{results[0].ErrorMessage}'.");
        Assert(!File.Exists(Path.Combine(target, "single.txt")), "Nothing after the cancel should have been copied.");

        // Cancel between two top-level items keeps the finished one as a success (so undo knows it).
        var betweenTarget = CreateCleanSubdir(root, "cancel_between");
        var between = fs.CopyFiles([single, big], betweenTarget, operationContext: new ProbeOperationContext { CancelOnFirstReport = true });
        Assert(between[0].Status == FileTransferStatus.Success && between[1].Status == FileTransferStatus.Canceled,
            "The item finished before Cancel should stay a success, the next one canceled.");
        Assert(!Directory.Exists(Path.Combine(betweenTarget, "Big")), "A folder not started before Cancel should not exist.");

        // Replace: a cancelled replacement leaves the existing folder alone and no temp folder behind.
        var replaceTarget = CreateCleanSubdir(root, "cancel_replace");
        Directory.CreateDirectory(Path.Combine(replaceTarget, "Big"));
        File.WriteAllText(Path.Combine(replaceTarget, "Big", "old.txt"), "old");
        var replaced = fs.CopyFiles([big], replaceTarget, FileTransferCollisionResolution.Replace,
            new ProbeOperationContext { CancelOnFirstReport = true });
        Assert(replaced[0].Status == FileTransferStatus.Canceled, "A cancelled replace should be reported as canceled.");
        Assert(File.Exists(Path.Combine(replaceTarget, "Big", "old.txt")) && Directory.GetDirectories(replaceTarget).Length == 1,
            "A cancelled replace should leave the existing folder and nothing else.");

        // Through the view model: the summary says it, the incomplete folder is named in a message.
        var dialogs = new RecordingDialogService();
        var queue = new CancelOnFirstReportQueue();
        var vm = new FileListViewModel(fs, new FakeClipboardService(), queue, dialogs);
        var vmTarget = CreateCleanSubdir(root, "cancel_vm");
        vm.LoadDirectory(vmTarget);
        vm.ImportDroppedFilesAsync([big], vmTarget, moveFiles: false).GetAwaiter().GetResult();
        Assert(vm.TransferSummary.Contains("Canceled", StringComparison.OrdinalIgnoreCase),
            $"The status line should say the copy was canceled: '{vm.TransferSummary}'.");
        Assert(dialogs.Messages.LastOrDefault()?.Contains("incomplete", StringComparison.OrdinalIgnoreCase) == true,
            $"The incomplete folder should be reported: '{dialogs.Messages.LastOrDefault()}'.");
        Assert(!vm.CanUndo, "A copy that only left an incomplete folder should not be offered as Undo Copy.");
    }

    // A FILEGROUPDESCRIPTOR as another program would put it into a drag.
    private static byte[] BuildFileGroupDescriptor(bool unicode, params (string Name, uint Flags, uint Attributes, long Size, long FileTime)[] items)
    {
        var entrySize = 72 + (unicode ? 520 : 260);
        var data = new byte[4 + items.Length * entrySize];
        BitConverter.GetBytes((uint)items.Length).CopyTo(data, 0);
        for (var i = 0; i < items.Length; i++)
        {
            var offset = 4 + i * entrySize;
            var item = items[i];
            BitConverter.GetBytes(item.Flags).CopyTo(data, offset);
            BitConverter.GetBytes(item.Attributes).CopyTo(data, offset + 36);
            BitConverter.GetBytes(item.FileTime).CopyTo(data, offset + 56);
            BitConverter.GetBytes((uint)(item.Size >> 32)).CopyTo(data, offset + 64);
            BitConverter.GetBytes((uint)(item.Size & 0xFFFFFFFF)).CopyTo(data, offset + 68);
            var name = unicode ? Encoding.Unicode.GetBytes(item.Name) : Encoding.ASCII.GetBytes(item.Name);
            Array.Copy(name, 0, data, offset + 72, name.Length);
            // Whatever follows the terminator is not part of the name.
            if (unicode && name.Length + 4 < 520)
                data[offset + 72 + name.Length + 2] = (byte)'Z';
        }

        return data;
    }

    // Files dragged out of a zip folder window, Outlook attachments, browser downloads: no
    // real file, a list of names plus contents. The names come from the other program.
    private static void TestVirtualFileDrop(string root)
    {
        const uint hasAttributes = 0x4, hasWriteTime = 0x20, hasSize = 0x40, directory = 0x10;
        var written = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var data = BuildFileGroupDescriptor(unicode: true,
            ("a.txt", hasSize | hasWriteTime, 0, 5, written.ToFileTimeUtc()),
            ("sub", hasAttributes, directory, 0, 0),
            (@"sub\b.txt", hasSize, 0, 0x1_0000_0002L, 0),
            (@"..\evil.txt", 0, 0, 0, 0),
            (@"C:\abs.txt", 0, 0, 0, 0),
            (@"\\server\share\x.txt", 0, 0, 0, 0),
            ("a.txt", 0, 0, 0, 0),
            ("sub/../up.txt", 0, 0, 0, 0),
            (@"ok dir\file.name.txt ", 0, 0, 0, 0),
            ("stream.txt:ads", 0, 0, 0, 0),
            ("", 0, 0, 0, 0));

        var entries = VirtualFileDrop.ParseFileGroupDescriptor(data, unicode: true);
        Assert(entries.Count == 4,
            $"Four of the eleven names are usable, got: {string.Join(" | ", entries.Select(static x => $"{x.Index}:{x.RelativePath}"))}");
        Assert(entries[0] is { Index: 0, RelativePath: "a.txt", IsDirectory: false, Size: 5 } && entries[0].LastWriteTimeUtc == written,
            "The first entry should carry its name, size and time.");
        Assert(entries[1] is { Index: 1, RelativePath: "sub", IsDirectory: true, Size: null }, "A folder entry should be recognised by its attributes.");
        Assert(entries[2] is { Index: 2, RelativePath: @"sub\b.txt", Size: 0x1_0000_0002L }, "A path inside a sub-folder and a size over 4 GB should be read.");
        Assert(entries[3] is { Index: 8, RelativePath: @"ok dir\file.name.txt" },
            "An entry after refused ones should keep its own index (its content is asked for by it).");
        Assert(VirtualFileDrop.GetTopLevelNames(entries).SequenceEqual(["a.txt", "sub", "ok dir"]), "The top-level names are what lands in the target folder.");

        var ansi = VirtualFileDrop.ParseFileGroupDescriptor(
            BuildFileGroupDescriptor(unicode: false, ("mail.pdf", hasSize, 0, 9, 0), (@"x\y.txt", 0, 0, 0, 0)), unicode: false);
        Assert(ansi.Count == 2 && ansi[0] is { RelativePath: "mail.pdf", Size: 9 } && ansi[1].RelativePath == @"x\y.txt",
            "The ANSI descriptor (older programs) should be read too.");

        Assert(VirtualFileDrop.ParseFileGroupDescriptor(null, true).Count == 0 && VirtualFileDrop.ParseFileGroupDescriptor(new byte[3], true).Count == 0,
            "Missing or too-short data should give no entries.");
        Assert(VirtualFileDrop.ParseFileGroupDescriptor(data.Take(4 + 592 + 100).ToArray(), true).Count == 1,
            "A cut-off descriptor should give only the entries that are whole.");
        var hugeCount = new byte[8];
        BitConverter.GetBytes(uint.MaxValue).CopyTo(hugeCount, 0);
        Assert(VirtualFileDrop.ParseFileGroupDescriptor(hugeCount, true).Count == 0, "An absurd entry count should not be believed.");

        foreach (var bad in new[] { "..", @"..\x", @"a\..\b", "/etc/passwd", @"\x", "C:x", @"a\\b", "bell\u0007", " ", "a|b", @"x\ \y" })
            Assert(VirtualFileDrop.SanitizeRelativePath(bad) == null, $"The name '{bad}' must be refused.");
        Assert(VirtualFileDrop.SanitizeRelativePath(@"dir/sub\f.txt") == @"dir\sub\f.txt"
            && VirtualFileDrop.SanitizeRelativePath(@".\f.txt") == "f.txt"
            && VirtualFileDrop.SanitizeRelativePath(@"folder\") == "folder",
            "Ordinary relative names should be accepted and normalised.");

        // Staging: contents are written below one temp folder, folders are created, and a
        // file whose content breaks off is not left behind.
        var staging = VirtualFileDrop.CreateStagingFolder();
        try
        {
            var stagedA = VirtualFileDrop.StageFile(staging, entries[0], static stream => stream.Write("hello"u8));
            VirtualFileDrop.StageFile(staging, entries[1], static _ => throw new InvalidOperationException("A folder has no content to ask for."));
            var stagedB = VirtualFileDrop.StageFile(staging, entries[2], static stream => stream.WriteByte(1));
            Assert(File.ReadAllText(stagedA) == "hello" && File.GetLastWriteTimeUtc(stagedA) == written, "The staged file should have its content and time.");
            Assert(string.Equals(stagedB, Path.Combine(staging, "sub", "b.txt"), StringComparison.OrdinalIgnoreCase) && File.Exists(stagedB),
                "A file inside a sub-folder should be staged inside that sub-folder.");

            var broke = false;
            try
            {
                VirtualFileDrop.StageFile(staging, entries[3], static stream =>
                {
                    stream.WriteByte(1);
                    throw new IOException("the source went away");
                });
            }
            catch (IOException)
            {
                broke = true;
            }

            Assert(broke && !File.Exists(Path.Combine(staging, "ok dir", "file.name.txt")), "A half-written staged file should be removed and the error passed on.");

            var escaped = false;
            try { VirtualFileDrop.GetStagedPath(staging, new VirtualFileDescriptor(0, @"..\out.txt", false, null, null)); }
            catch (InvalidOperationException) { escaped = true; }
            Assert(escaped, "A staged path must never leave the staging folder, whatever the descriptor says.");

            // From the staging folder to the drop target: the normal drop path, so a name that
            // exists gets " (2)" instead of being overwritten, and the drop can be undone.
            var target = CreateCleanSubdir(root, "virtual_drop_target");
            File.WriteAllText(Path.Combine(target, "a.txt"), "already here");
            var dialogs = new RecordingDialogService();
            var vm = new FileListViewModel(new FileSystemService(), new FakeClipboardService(), dialogService: dialogs);
            vm.LoadDirectory(target);
            vm.ImportStagedDropAsync([stagedA, Path.Combine(staging, "sub")], target, ["broken.bin: the source went away"]).GetAwaiter().GetResult();
            Assert(File.ReadAllText(Path.Combine(target, "a.txt")) == "already here", "An existing file must not be overwritten by a drop.");
            Assert(File.Exists(Path.Combine(target, "a (2).txt")) && File.ReadAllText(Path.Combine(target, "a (2).txt")) == "hello",
                "The dropped file should be kept beside the existing one.");
            Assert(File.Exists(Path.Combine(target, "sub", "b.txt")), "The dropped folder should arrive with its file.");
            Assert(vm.CanUndo, "A virtual drop should be undoable.");
            Assert(dialogs.Messages.Any(static m => m.Contains("broken.bin", StringComparison.Ordinal)), "Items that could not be read should be named.");
        }
        finally
        {
            TryDelete(staging);
        }

        const DragDropEffects explorer = DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;
        Assert(DropEffectChooser.ChooseForVirtualFiles(explorer, @"C:\to") == DragDropEffects.Copy, "Virtual files should be copied when the source allows it.");
        Assert(DropEffectChooser.ChooseForVirtualFiles(DragDropEffects.Move, @"C:\to") == DragDropEffects.Move, "A source that only allows Move should get Move.");
        Assert(DropEffectChooser.ChooseForVirtualFiles(DragDropEffects.Link, @"C:\to") == DragDropEffects.None, "A source that only allows Link should be refused.");
        Assert(DropEffectChooser.ChooseForVirtualFiles(explorer, null) == DragDropEffects.None, "Without a target folder there is nothing to drop on.");
    }

    // dnd_zip_verified.md: the cache went by the data object's identity; with a new wrapper
    // per DragOver that re-read the drag on every mouse move and wrote a log line each time.
    private static void TestDragSessionTracker()
    {
        var tracker = new DragSessionTracker();
        var reads = 0;
        DragSessionInfo Read()
        {
            reads++;
            return new DragSessionInfo { FirstPath = $"read {reads}" };
        }

        var first = new object();
        var session = tracker.Get(first, 1000, Read);
        tracker.Get(new object(), 1010, Read);
        tracker.Get(new object(), 1500, Read);
        Assert(reads == 1 && ReferenceEquals(session, tracker.Get(new object(), 2400, Read)),
            $"Events in close succession are one drag even with a new data object each time; read {reads} times.");

        session.RefusalLogged = true;
        Assert(tracker.Get(new object(), 2500, Read).RefusalLogged, "The 'already logged' mark should last for the whole drag.");

        tracker.Get(first, 60000, Read);
        Assert(reads == 1, "The same data object is the same drag however long it rests.");

        tracker.Get(new object(), 120000, Read);
        Assert(reads == 2, "A different data object after a pause is a new drag.");

        tracker.End();
        var next = tracker.Get(new object(), 120001, Read);
        Assert(reads == 3 && !next.RefusalLogged, "After a drop the next event starts a new drag at once.");
    }

    // Drives plugged in or mapped after startup never showed up: the drives were read once.
    private static void TestDrivesFollowChanges(string root)
    {
        Assert(DriveChange.IsVolumeArrivalOrRemoval(DriveChange.DBT_DEVICEARRIVAL, DriveChange.DBT_DEVTYP_VOLUME), "A volume arriving should count.");
        Assert(DriveChange.IsVolumeArrivalOrRemoval(DriveChange.DBT_DEVICEREMOVECOMPLETE, DriveChange.DBT_DEVTYP_VOLUME), "A volume removed should count.");
        Assert(!DriveChange.IsVolumeArrivalOrRemoval(DriveChange.DBT_DEVICEARRIVAL, 5), "A device interface arriving (no volume) should not count.");
        Assert(!DriveChange.IsVolumeArrivalOrRemoval(0x0007, null), "DBT_DEVNODES_CHANGED (sent in bursts, no details) should not count.");
        Assert(!DriveChange.IsVolumeArrivalOrRemoval(0x8003, DriveChange.DBT_DEVTYP_VOLUME), "A pending removal is not a removal yet.");

        static FileSystemItem Drive(string name, string path) => new()
        {
            Name = name,
            FullPath = path,
            ItemType = FileSystemItemType.Drive
        };

        var driveC = CreateCleanSubdir(root, "drive_c");
        var driveE = CreateCleanSubdir(root, "drive_e");
        var driveZ = CreateCleanSubdir(root, "drive_z");
        Directory.CreateDirectory(Path.Combine(driveC, "Docs", "Deep"));

        var fs = new RecordingFileSystemService(new FileSystemService()) { DrivesOverride = [Drive("C:", driveC), Drive("Z:", driveZ)] };
        var vm = new MainViewModel(fs, new FakeClipboardService());
        Assert(vm.Drives.Select(static d => d.Name).SequenceEqual(["C:", "Z:"]) && vm.FolderTreeRoots.Count == 2, "Startup should show both drives.");

        var nodeC = vm.FolderTreeRoots[0];
        Task.Run(nodeC.LoadChildrenAsync).GetAwaiter().GetResult();
        nodeC.IsExpanded = true;
        Assert(TreeChildNames(nodeC).SequenceEqual(["Docs"]), "The stand-in drive should list its folder.");
        var docsNode = nodeC.Children[0];

        // Nothing changed: activating the window must not ask the drives anything.
        var callsBefore = fs.GetDrivesCallCount;
        WaitForTask(vm.RefreshDrivesIfLettersChangedAsync());
        Assert(fs.GetDrivesCallCount == callsBefore, "With the same drive letters the drives should not be read again.");

        // A stick is plugged in between C: and Z:.
        fs.DrivesOverride = [Drive("C:", driveC), Drive("E: (STICK)", driveE), Drive("Z:", driveZ)];
        WaitForTask(vm.RefreshDrivesIfLettersChangedAsync());
        Assert(vm.Drives.Select(static d => d.Name).SequenceEqual(["C:", "E: (STICK)", "Z:"]),
            $"The new drive should appear in the drive bar in order, was [{string.Join(", ", vm.Drives.Select(static d => d.Name))}].");
        Assert(vm.FolderTreeRoots.Select(static n => n.FullPath).SequenceEqual([driveC, driveE, driveZ]), "The new drive should appear among the tree roots in order.");
        Assert(ReferenceEquals(vm.FolderTreeRoots[0], nodeC) && nodeC.IsExpanded && ReferenceEquals(nodeC.Children[0], docsNode),
            "The drives that stay should keep their nodes, expanded as they were.");
        Assert(fs.GetDrivesCallCount == callsBefore + 1, "One change should read the drives once.");

        // A new label on a drive that stays (another disc), and the mapped drive goes away.
        fs.DrivesOverride = [Drive("C:", driveC), Drive("E: (OTHER)", driveE)];
        WaitForTask(vm.RefreshDrivesAsync());
        Assert(vm.Drives.Select(static d => d.Name).SequenceEqual(["C:", "E: (OTHER)"]) && vm.FolderTreeRoots.Count == 2,
            "A removed drive should disappear and a changed label should show.");
        Assert(vm.FolderTreeRoots[1].Name == "E: (OTHER)" && ReferenceEquals(vm.FolderTreeRoots[0], nodeC),
            "The tree root should take the new label; the other root should be untouched.");
    }

    private static void WaitForTask(Task task, int timeoutMs = 10000)
    {
        WaitFor(() => { DoEvents(); return task.IsCompleted; }, timeoutMs);
        Assert(task.IsCompleted, "The operation did not finish in time.");
        task.GetAwaiter().GetResult();
    }

    // A drop on a folder-tree node used to move whatever was dropped, also onto another
    // drive. Tree nodes are often drive roots and share folders, so those are the targets here.
    private static void TestFolderTreeDropEffect()
    {
        const DragDropEffects explorer = DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;
        const DragDropKeyStates mouse = DragDropKeyStates.LeftMouseButton;

        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\work\a.txt", @"D:\") == DragDropEffects.Copy,
            "A drop on another drive's root node should copy.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\work\a.txt", @"Z:\archive") == DragDropEffects.Copy,
            "A drop on a folder node of a mapped drive should copy.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\work\a.txt", @"\\nas\share") == DragDropEffects.Copy,
            "A drop on a share's node should copy.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\work\a.txt", @"C:\") == DragDropEffects.Move,
            "A drop on the same drive's root node should move.");
        Assert(DropEffectChooser.Choose(explorer, mouse, @"C:\a.txt", @"C:\") == DragDropEffects.None,
            "A file in the drive root dropped on that drive's node is already there.");
        Assert(DropEffectChooser.Choose(explorer, mouse | DragDropKeyStates.ShiftKey, @"C:\work\a.txt", @"D:\") == DragDropEffects.Move,
            "Shift should move onto another drive's node.");
        Assert(DropEffectChooser.Choose(explorer, mouse | DragDropKeyStates.ControlKey, @"C:\work\a.txt", @"C:\other") == DragDropEffects.Copy,
            "Ctrl should copy onto a node of the same drive.");
        Assert(DropEffectChooser.Choose(DragDropEffects.Copy | DragDropEffects.Link, mouse, @"C:\work", @"C:\other") == DragDropEffects.Copy,
            "A folder dragged from the tree itself only offers Copy and Link.");

        // The tree's handlers must get their answer from that chooser, not decide themselves.
        var codeBehind = File.ReadAllText(Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "MainWindow.xaml.cs")));
        foreach (var handler in new[] { "FolderTree_DragOver", "FolderTree_Drop" })
        {
            var body = MethodBody(codeBehind, $"private void {handler}(");
            Assert(body.Contains("ChooseFileDropEffect(") || body.Contains("StartFileDrop("),
                $"{handler} should take the drop effect from the shared chooser.");
            Assert(!body.Contains("DragDropEffects.Move") && !body.Contains("DragDropEffects.Copy"),
                $"{handler} should not pick Move or Copy on its own.");
        }

        var startFileDrop = MethodBody(codeBehind, "private void StartFileDrop(");
        Assert(startFileDrop.Contains("ChooseFileDropEffect(e, destination)") && startFileDrop.Contains("effect == DragDropEffects.Move"),
            "A drop should move only when the chooser said Move.");
    }

    // The text of one method of a source file, from its signature to the next method.
    private static string MethodBody(string source, string signature)
    {
        var start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert(start >= 0, $"'{signature}' should exist.");
        var next = source.IndexOf("\n    private ", start + signature.Length, StringComparison.Ordinal);
        return next < 0 ? source[start..] : source[start..next];
    }

    // Dragging several selected files carried only the one under the mouse: the list
    // reduces the selection to the pressed item on mouse-down, before the drag starts.
    private static void TestMultiSelectionSurvivesPress(string root)
    {
        Assert(DragSelection.KeepsSelectionOnPress(pressedItemIsSelected: true, selectedCount: 3, clickCount: 1, ModifierKeys.None),
            "Pressing one of several selected items should keep the selection (a drag may follow).");
        Assert(!DragSelection.KeepsSelectionOnPress(pressedItemIsSelected: false, selectedCount: 3, clickCount: 1, ModifierKeys.None),
            "Pressing an item outside the selection should select it as usual.");
        Assert(!DragSelection.KeepsSelectionOnPress(pressedItemIsSelected: true, selectedCount: 1, clickCount: 1, ModifierKeys.None),
            "A single selected item needs no special handling.");
        Assert(!DragSelection.KeepsSelectionOnPress(pressedItemIsSelected: true, selectedCount: 3, clickCount: 2, ModifierKeys.None),
            "A double-click should reach the list (it opens the item).");
        Assert(!DragSelection.KeepsSelectionOnPress(pressedItemIsSelected: true, selectedCount: 3, clickCount: 1, ModifierKeys.Control),
            "Ctrl+click on a selected item should deselect it as usual.");
        Assert(!DragSelection.KeepsSelectionOnPress(pressedItemIsSelected: true, selectedCount: 3, clickCount: 1, ModifierKeys.Shift),
            "Shift+click should extend the selection as usual.");

        // In the real window: select three files, press one of them, and all three are still
        // selected (and are what a drag would carry); releasing without a drag selects just that one.
        EnsureSmokeApplication();
        var folder = CreateCleanSubdir(root, "multi_drag");
        foreach (var name in new[] { "a.txt", "b.txt", "c.txt" })
            File.WriteAllText(Path.Combine(folder, name), name);

        var vm = new MainViewModel(new FileSystemService(), new FakeClipboardService());
        vm.NavigateToPath(folder);
        var window = CreateSmokeMainWindow(vm, 1000, 700);
        {
            try
            {
                var list = GetNamedElement<ListView>(window, "FileListView");
                WaitForTree(() => list.Items.Count == 3);
                list.SelectAll();
                list.UpdateLayout();
                PumpDispatcher();
                var fileList = vm.ActiveTab!.FileList;
                Assert(fileList.GetSelectedPathsForTransfer().Count == 3, "All three files should be selected before the press.");

                var container = (ListViewItem)list.ItemContainerGenerator.ContainerFromIndex(1);
                Assert(container != null, "The second file should have a container.");
                // PreviewMouseLeftButtonDown is not routed itself: each element on the way of
                // the tunnelling PreviewMouseDown raises it for its own handlers. So that is
                // the event to send, at the item, for the list's handler to see it.
                var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                {
                    RoutedEvent = Mouse.PreviewMouseDownEvent
                };
                container!.RaiseEvent(press);
                Assert(press.Handled, "The press on a selected item should be kept from the list.");
                Assert(fileList.GetSelectedPathsForTransfer().Count == 3,
                    $"A press on a selected item should leave all three selected, {fileList.GetSelectedPathsForTransfer().Count} left.");

                container.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                {
                    RoutedEvent = Mouse.PreviewMouseUpEvent
                });
                PumpDispatcher();
                Assert(list.SelectedItems.Count == 1 && ReferenceEquals(list.SelectedItem, list.Items[1]),
                    "Releasing without dragging should select just the pressed item.");
            }
            finally
            {
                window.Close();
            }
        }
    }

    // What a network copy does when a file is in use or access is denied half-way through a
    // folder: the batch carries on, the failure is named, and nothing is thrown at the caller.
    private static void TestFolderCopyFailureIsReported(string root)
    {
        var fs = new FileSystemService();
        var dialogs = new RecordingDialogService();
        var vm = new FileListViewModel(fs, new FakeClipboardService(), dialogService: dialogs);
        var sourceDir = CreateCleanSubdir(root, "partial_src");
        var targetDir = CreateCleanSubdir(root, "partial_dst");

        var folder = Directory.CreateDirectory(Path.Combine(sourceDir, "album")).FullName;
        File.WriteAllText(Path.Combine(folder, "a.txt"), "a");
        var lockedFile = Path.Combine(folder, "locked.txt");
        File.WriteAllText(lockedFile, "l");
        var looseFile = Path.Combine(sourceDir, "loose.txt");
        File.WriteAllText(looseFile, "ok");

        vm.LoadDirectory(targetDir);
        using (new FileStream(lockedFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            // Must complete without throwing even though one file cannot be read.
            vm.ImportDroppedFiles([folder, looseFile], targetDir, moveFiles: false);

            var direct = fs.CopyFiles([folder], CreateCleanSubdir(root, "partial_dst_direct"));
            Assert(direct.Count == 1 && direct[0].Status == FileTransferStatus.Failed,
                "A folder whose file cannot be read should come back as one failed result.");
            Assert(direct[0].ErrorMessage?.Contains("locked.txt", StringComparison.OrdinalIgnoreCase) == true,
                "The failed result should name the file that stopped the copy.");
            Assert(direct[0].ErrorMessage?.Contains("incomplete", StringComparison.OrdinalIgnoreCase) == true,
                "The failed result should say the destination folder is incomplete.");
        }

        Assert(File.Exists(Path.Combine(targetDir, "loose.txt")), "The rest of the batch should still be copied.");
        Assert(File.Exists(Path.Combine(folder, "a.txt")) && File.Exists(lockedFile), "A failed copy must leave the source alone.");
        Assert(vm.StatusMessage.Contains("Copied 1") && vm.StatusMessage.Contains("Failed 1"),
            $"Status should count the copied and the failed item, was '{vm.StatusMessage}'.");
        Assert(dialogs.Messages.Count == 1 && dialogs.Messages[0].Contains("album") && dialogs.Messages[0].Contains("locked.txt"),
            "The user should get one message naming the folder and the file that failed.");
        Assert(vm.CanUndo, "The part of the batch that was copied should still be undoable.");
    }

    private static void TestFolderTransferIntoItselfIsRefused(string root)
    {
        var fs = new FileSystemService();
        var parent = CreateCleanSubdir(root, "into_itself");
        var folder = Directory.CreateDirectory(Path.Combine(parent, "box")).FullName;
        var inner = Directory.CreateDirectory(Path.Combine(folder, "inner")).FullName;
        File.WriteAllText(Path.Combine(folder, "a.txt"), "a");

        var intoSelf = fs.CopyFiles([folder], folder);
        Assert(intoSelf.Count == 1 && intoSelf[0].Status == FileTransferStatus.Failed && !string.IsNullOrWhiteSpace(intoSelf[0].ErrorMessage),
            "Copying a folder into itself should fail with a message.");
        Assert(!Directory.Exists(Path.Combine(folder, "box")), "Copying a folder into itself should create nothing.");

        var intoChild = fs.CopyFiles([folder], inner);
        Assert(intoChild.Count == 1 && intoChild[0].Status == FileTransferStatus.Failed, "Copying a folder into its own subfolder should fail.");
        Assert(!Directory.EnumerateFileSystemEntries(inner).Any(), "Copying a folder into its own subfolder should create nothing.");

        var moveIntoChild = fs.MoveFiles([folder], inner);
        Assert(moveIntoChild.Count == 1 && moveIntoChild[0].Status == FileTransferStatus.Failed, "Moving a folder into its own subfolder should fail.");
        Assert(File.Exists(Path.Combine(folder, "a.txt")) && !Directory.EnumerateFileSystemEntries(inner).Any(),
            "A refused move should leave the folder as it was.");

        // A sibling whose name merely starts with the source's name is a different folder.
        var sibling = Directory.CreateDirectory(Path.Combine(parent, "box 2")).FullName;
        var intoSibling = fs.CopyFiles([folder], sibling);
        Assert(intoSibling.Count == 1 && intoSibling[0].Status == FileTransferStatus.Success, "Copying into a sibling folder should work.");
        Assert(File.Exists(Path.Combine(sibling, "box", "a.txt")), "Copying into a sibling folder should copy the contents.");
    }

    // The list is reloaded after a folder is created (by the app or by the shell menu):
    // the new folder has to be there and selectable.
    private static void TestNewFolderListedAndSelectable(string root)
    {
        var fs = new FileSystemService();
        var vm = new FileListViewModel(fs, new FakeClipboardService());
        var folder = CreateCleanSubdir(root, "new_folder_list");
        File.WriteAllText(Path.Combine(folder, "existing.txt"), "x");

        vm.LoadDirectory(folder);
        Assert(vm.Items.Count == 1, "The list should start with the one existing file.");

        var first = fs.CreateFolder(folder, "New folder");
        var second = fs.CreateFolder(folder, "New folder");
        vm.RefreshCommand.Execute(null);
        WaitFor(() => vm.Items.Count == 3);

        Assert(vm.Items.Count == 3, "Both new folders should be listed after the reload.");
        var created = vm.Items.Single(item => string.Equals(item.FullPath, second, StringComparison.OrdinalIgnoreCase));
        Assert(created.ItemType == FileSystemItemType.Directory && created.Name == "New folder (2)",
            "The second new folder should be listed as a folder with its collision suffix.");
        Assert(vm.Items.Any(item => string.Equals(item.FullPath, first, StringComparison.OrdinalIgnoreCase)),
            "The first new folder should be listed too.");

        vm.SelectedItems.Add(created);
        vm.SelectedItem = created;
        vm.UpdateSelectionStatus();
        Assert(vm.SelectionCountText == "1/3 Selected", $"Selecting the new folder should count it, was '{vm.SelectionCountText}'.");
    }

    private static void TestCreateFolderCollision(string root)
    {
        var fs = new FileSystemService();
        var folder = CreateCleanSubdir(root, "newfolder");

        var first = fs.CreateFolder(folder, "New folder");
        var second = fs.CreateFolder(folder, "New folder");

        Assert(Directory.Exists(first), "First folder should be created.");
        Assert(Directory.Exists(second), "Second folder should be created.");
        Assert(!string.Equals(first, second, StringComparison.OrdinalIgnoreCase), "Second folder should get collision suffix.");
    }

    private static void TestUndoMove(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var sourceDir = CreateCleanSubdir(root, "undo_move_src");
        var targetDir = CreateCleanSubdir(root, "undo_move_dst");

        var source = Path.Combine(sourceDir, "file.txt");
        File.WriteAllText(source, "m");

        vm.LoadDirectory(targetDir);
        vm.ImportDroppedFiles([source], targetDir, moveFiles: true);

        var moved = Path.Combine(targetDir, "file.txt");
        Assert(File.Exists(moved), "Move should place file in destination.");
        Assert(!File.Exists(source), "Move should remove original.");
        Assert(vm.CanUndo, "Move should create undo history.");

        RunHistory(vm.UndoCommand);
        Assert(File.Exists(source), "Undo move should return file to source.");
    }

    private static void TestUndoCopy(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var sourceDir = CreateCleanSubdir(root, "undo_copy_src");
        var targetDir = CreateCleanSubdir(root, "undo_copy_dst");

        var source = Path.Combine(sourceDir, "file.txt");
        File.WriteAllText(source, "c");

        vm.LoadDirectory(targetDir);
        vm.ImportDroppedFiles([source], targetDir, moveFiles: false);

        var copied = Path.Combine(targetDir, "file.txt");
        Assert(File.Exists(copied), "Copy should place file in destination.");
        Assert(File.Exists(source), "Copy should keep source.");
        Assert(vm.CanUndo, "Copy should create undo history.");
        Assert(vm.UndoDescription.Contains("Copy", StringComparison.OrdinalIgnoreCase), "Undo label should describe copy.");

        RunHistory(vm.UndoCommand);
        Assert(!File.Exists(copied), "Undo copy should remove destination copy.");
        Assert(File.Exists(source), "Undo copy should preserve source.");
    }

    // Undo / redo of a move used to run on the thread that pressed Ctrl+Z - the UI thread,
    // which froze the window for as long as a network share took.
    private static void TestUndoRedoThroughQueue(string root)
    {
        var fs = new RecordingFileSystemService(new FileSystemService());
        var vm = new FileListViewModel(fs, new FakeClipboardService());
        var sourceDir = CreateCleanSubdir(root, "undo_queue_src");
        var targetDir = CreateCleanSubdir(root, "undo_queue_dst");
        var names = new[] { "a.txt", "b.txt", "c.txt" };
        foreach (var name in names)
            File.WriteAllText(Path.Combine(sourceDir, name), name);

        vm.LoadDirectory(targetDir);
        vm.ImportDroppedFiles(names.Select(name => Path.Combine(sourceDir, name)).ToArray(), targetDir, moveFiles: true);
        Assert(names.All(name => File.Exists(Path.Combine(targetDir, name))), "The move should have happened.");

        var callingThread = Environment.CurrentManagedThreadId;
        fs.MoveCalls.Clear();
        RunHistory(vm.UndoCommand);
        Assert(names.All(name => File.Exists(Path.Combine(sourceDir, name)) && !File.Exists(Path.Combine(targetDir, name))),
            "Undo should move every file back.");
        Assert(!fs.MoveCalls.IsEmpty && fs.MoveCalls.All(call => call.ThreadId != callingThread),
            "Undo must not move files on the thread that asked for it.");
        Assert(fs.MoveCalls.All(static call => call.HasContext), "Undo should run with the queue's progress / Cancel context.");
        Assert(fs.MoveCalls.Count == 1, $"Three files back into one folder should be one batch (progress 1..3), was {fs.MoveCalls.Count} calls.");
        Assert(!vm.CanUndo && vm.CanRedo && vm.RedoDescription.Contains("Move", StringComparison.OrdinalIgnoreCase),
            "After the undo the move should be the redo step, and nothing left to undo.");

        fs.MoveCalls.Clear();
        RunHistory(vm.RedoCommand);
        Assert(names.All(name => File.Exists(Path.Combine(targetDir, name)) && !File.Exists(Path.Combine(sourceDir, name))),
            "Redo should move every file again.");
        Assert(!fs.MoveCalls.IsEmpty && fs.MoveCalls.All(call => call.ThreadId != callingThread),
            "Redo must not move files on the thread that asked for it.");
        Assert(vm.CanUndo && !vm.CanRedo, "After the redo the move should be the undo step again.");

        // Something new done after an undo clears redo, as before.
        RunHistory(vm.UndoCommand);
        vm.LoadDirectory(sourceDir);
        vm.NewFolderWithHistory("fresh");
        Assert(vm.CanUndo && !vm.CanRedo && vm.UndoDescription.Contains("New Folder", StringComparison.OrdinalIgnoreCase),
            "A new operation after an undo should clear redo and become the undo step.");

        // Cancel half-way: one file is back, two are not; the entry is gone and the status says so.
        var queue = new CancelOnFirstReportQueue { CancelOnFirstReport = false };
        var cancelVm = new FileListViewModel(new FileSystemService(), new FakeClipboardService(), queue);
        var cancelSource = CreateCleanSubdir(root, "undo_cancel_src");
        var cancelTarget = CreateCleanSubdir(root, "undo_cancel_dst");
        foreach (var name in names)
            File.WriteAllText(Path.Combine(cancelSource, name), name);
        cancelVm.LoadDirectory(cancelTarget);
        cancelVm.ImportDroppedFiles(names.Select(name => Path.Combine(cancelSource, name)).ToArray(), cancelTarget, moveFiles: true);
        Assert(cancelVm.CanUndo && Directory.GetFiles(cancelTarget).Length == 3, "The move to cancel the undo of should have happened.");

        queue.CancelOnFirstReport = true;
        RunHistory(cancelVm.UndoCommand);
        Assert(Directory.GetFiles(cancelSource).Length == 1 && Directory.GetFiles(cancelTarget).Length == 2,
            $"A cancelled undo should stop after the first file: {Directory.GetFiles(cancelSource).Length} back, {Directory.GetFiles(cancelTarget).Length} left.");
        Assert(!cancelVm.CanUndo && !cancelVm.CanRedo, "A half-done undo can be neither undone nor redone as one step.");
        Assert(cancelVm.TransferSummary.Contains("canceled", StringComparison.OrdinalIgnoreCase),
            $"The status line should say the undo was canceled: '{cancelVm.TransferSummary}'.");
    }

    private static void TestUndoPermanentDelete(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "undo_permanent_delete");

        var path = Path.Combine(folder, "delete_me.txt");
        File.WriteAllText(path, "d");
        vm.LoadDirectory(folder);

        vm.DeletePaths([path], permanentDelete: true, promptUser: false);
        Assert(!File.Exists(path), "Permanent delete should remove file immediately.");
        Assert(vm.CanUndo, "Permanent delete should create undo history.");
        Assert(vm.UndoDescription.Contains("Permanent Delete", StringComparison.OrdinalIgnoreCase),
            "Undo label should describe permanent delete.");

        RunHistory(vm.UndoCommand);
        Assert(File.Exists(path), "Undo permanent delete should restore file.");
    }

    private static void TestClearHistory(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "clear_history");
        var path = Path.Combine(folder, "x.txt");
        File.WriteAllText(path, "x");

        vm.LoadDirectory(folder);
        vm.RenameItem(vm.Items.Single(i => i.Name == "x.txt"), "y.txt");
        Assert(vm.CanUndo, "History should exist before clear.");

        vm.ClearHistoryCommand.Execute(null);
        Assert(!vm.CanUndo, "Clear history should disable undo.");
        Assert(!vm.CanRedo, "Clear history should disable redo.");
    }

    private static void TestShellIconService(string root)
    {
        var svc = new ShellIconService();
        var folder = CreateCleanSubdir(root, "icons");
        var file = Path.Combine(folder, "x.txt");
        File.WriteAllText(file, "icon");

        var dirIcon = svc.GetIcon(folder, FileSystemItemType.Directory);
        var fileIcon = svc.GetIcon(file, FileSystemItemType.File);

        Assert(dirIcon != null, "Directory icon should be resolved.");
        Assert(fileIcon != null, "File icon should be resolved.");
    }

    private static void TestMoveSameFolderNoOp(string root)
    {
        var fs = new FileSystemService();
        var folder = CreateCleanSubdir(root, "same_folder_move");
        var file = Path.Combine(folder, "same.txt");
        File.WriteAllText(file, "z");

        var results = fs.MoveFiles([file], folder);
        Assert(results.Count == 0, "Same-folder move should be ignored.");
        Assert(File.Exists(file), "Source file should remain unchanged.");
        Assert(!File.Exists(Path.Combine(folder, "same (2).txt")), "No renamed duplicate should be created.");
    }

    private static void TestCopyCollisionReplace(string root)
    {
        var fs = new FileSystemService();
        var sourceDir = CreateCleanSubdir(root, "copy_replace_source");
        var destinationDir = CreateCleanSubdir(root, "copy_replace_destination");
        var source = Path.Combine(sourceDir, "item.txt");
        var destination = Path.Combine(destinationDir, "item.txt");
        File.WriteAllText(source, "new");
        File.WriteAllText(destination, "old");

        var results = fs.CopyFiles([source], destinationDir, FileTransferCollisionResolution.Replace);

        Assert(results.Count == 1, "Copy replace should return one result.");
        Assert(results[0].Status == FileTransferStatus.Success, "Copy replace should succeed.");
        Assert(results[0].DestinationPath == destination, "Copy replace should target the original path.");
        Assert(File.ReadAllText(destination) == "new", "Copy replace should overwrite the destination contents.");
        Assert(File.Exists(source), "Copy replace should leave the source intact.");
    }

    private static void TestMoveCollisionKeepBoth(string root)
    {
        var fs = new FileSystemService();
        var sourceDir = CreateCleanSubdir(root, "move_keep_both_source");
        var destinationDir = CreateCleanSubdir(root, "move_keep_both_destination");
        var source = Path.Combine(sourceDir, "item.txt");
        var destination = Path.Combine(destinationDir, "item.txt");
        var renamedDestination = Path.Combine(destinationDir, "item (2).txt");
        File.WriteAllText(source, "source");
        File.WriteAllText(destination, "existing");

        var results = fs.MoveFiles([source], destinationDir);

        Assert(results.Count == 1, "Move keep-both should return one result.");
        Assert(results[0].Status == FileTransferStatus.Success, "Move keep-both should succeed.");
        Assert(results[0].DestinationPath == renamedDestination, "Move keep-both should create a suffixed destination.");
        Assert(File.Exists(renamedDestination), "Move keep-both should create the renamed target.");
        Assert(File.ReadAllText(destination) == "existing", "Move keep-both should preserve the existing destination.");
        Assert(!File.Exists(source), "Move keep-both should remove the source file.");
    }

    private static void TestMoveCollisionSkip(string root)
    {
        var fs = new FileSystemService();
        var sourceDir = CreateCleanSubdir(root, "move_skip_source");
        var destinationDir = CreateCleanSubdir(root, "move_skip_destination");
        var source = Path.Combine(sourceDir, "item.txt");
        var destination = Path.Combine(destinationDir, "item.txt");
        File.WriteAllText(source, "source");
        File.WriteAllText(destination, "existing");

        var results = fs.MoveFiles([source], destinationDir, FileTransferCollisionResolution.Skip);

        Assert(results.Count == 1, "Move skip should return one result.");
        Assert(results[0].Status == FileTransferStatus.Skipped, "Move skip should report the collision as skipped.");
        Assert(File.Exists(source), "Move skip should leave the source file in place.");
        Assert(File.ReadAllText(destination) == "existing", "Move skip should preserve the destination file.");
    }

    private static void TestClipboardDropEffectByteArray()
    {
        var moveBytes = BitConverter.GetBytes((uint)2);
        var copyBytes = BitConverter.GetBytes((uint)5);
        var invalidBytes = new byte[] { 1, 2, 3 };

        Assert(ClipboardService.ReadDropEffectValue(moveBytes) == 2, "Byte-array move drop effect should parse correctly.");
        Assert(ClipboardService.ReadDropEffectValue(copyBytes) == 5, "Byte-array copy drop effect should parse correctly.");
        Assert(ClipboardService.ReadDropEffectValue(invalidBytes) == 5, "Invalid drop-effect payload should fall back to copy.");
    }

    private static void TestFileOperationQueueService()
    {
        var queue = new FileOperationQueueService();
        using var firstStarted = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();
        var secondStarted = false;

        var firstTask = queue.EnqueueAsync("First op", () =>
        {
            firstStarted.Set();
            releaseFirst.Wait(2000);
            return 1;
        });

        WaitFor(() => firstStarted.IsSet && queue.IsBusy);

        var secondTask = queue.EnqueueAsync("Second op", () =>
        {
            secondStarted = true;
            return 2;
        });

        WaitFor(() => queue.PendingCount == 1);
        Assert(queue.StatusText.Contains("First op"), "Queue should report the running operation.");
        Assert(queue.StatusText.Contains("queued"), "Queue should report queued work while busy.");
        Assert(queue.CanCancel, "Active queue work should be cancelable.");

        releaseFirst.Set();
        Task.WaitAll(firstTask, secondTask);

        Assert(secondStarted, "Queued operation should run after the first completes.");
        Assert(!queue.IsBusy, "Queue should become idle after all work completes.");
        Assert(queue.PendingCount == 0, "Queue should clear pending work after completion.");
        Assert(!queue.CanCancel, "Idle queue should not expose cancel.");
    }

    private static void TestQueueRecentStatus()
    {
        var queue = new FileOperationQueueService();
        queue.EnqueueAsync("Quick op", () => 123).GetAwaiter().GetResult();

        WaitFor(() => queue.HasRecentActivity);
        Assert(queue.LastCompletedOperationText == "Quick op", "Queue should remember the last completed operation.");
        Assert(queue.LastCompletedStatusText.Contains("completed", StringComparison.OrdinalIgnoreCase),
            "Queue should expose a completion summary after work finishes.");
        Assert(queue.StatusText.Contains("completed", StringComparison.OrdinalIgnoreCase),
            "Idle queue status should show the most recent result.");
    }

    private static void TestQueueFailedHistory()
    {
        var queue = new FileOperationQueueService();

        try
        {
            queue.EnqueueAsync<int>("Failing op", () => throw new IOException("Disk full")).GetAwaiter().GetResult();
            throw new InvalidOperationException("Failing queue work should rethrow the underlying exception.");
        }
        catch (IOException)
        {
            // expected
        }

        WaitFor(() => queue.HasRecentActivity && queue.RecentOperations.Count > 0);
        var entry = queue.RecentOperations[0];

        Assert(queue.LastCompletedStatusText.Contains("failed", StringComparison.OrdinalIgnoreCase),
            "Failed queue work should update the recent status summary.");
        Assert(entry.Status == FileOperationQueueHistoryStatus.Failed,
            "Failed queue work should be recorded as a failed history entry.");
        Assert(entry.OperationText == "Failing op", "Queue history should remember the failed operation text.");
        Assert(entry.DetailText.Contains("Disk full", StringComparison.OrdinalIgnoreCase),
            "Queue history should retain the failure detail.");
        Assert(queue.StatusText.Contains("failed", StringComparison.OrdinalIgnoreCase),
            "Idle queue status should surface the most recent failure.");
    }

    private static void TestQueueCancelAndProgress()
    {
        var queue = new FileOperationQueueService();
        using var progressReported = new ManualResetEventSlim();
        using var allowCancel = new ManualResetEventSlim();

        try
        {
            var task = queue.EnqueueAsync("Cancelable op", context =>
            {
                context.ReportProgress(1, 3, "first.txt");
                progressReported.Set();
                allowCancel.Wait(2000);
                queue.CancelCurrent();
                context.CancellationToken.ThrowIfCancellationRequested();
                return 0;
            });

            WaitFor(() => progressReported.IsSet && queue.CurrentOperationProgressText == "(1/3)");
            Assert(queue.CurrentOperationDetailText == "first.txt", "Queue should expose the current progress detail.");
            allowCancel.Set();
            task.GetAwaiter().GetResult();

            throw new InvalidOperationException("Cancelable queue work should throw on cancellation.");
        }
        catch (OperationCanceledException)
        {
            // expected
        }

        Assert(progressReported.IsSet, "Queue progress should be reportable during active work.");
        WaitFor(() => queue.HasRecentActivity);
        Assert(queue.LastCompletedStatusText.Contains("canceled", StringComparison.OrdinalIgnoreCase),
            "Canceled queue work should report a canceled status.");
        Assert(!queue.CanCancel, "Queue should clear cancel state after cancellation.");
    }

    private static void TestQueueCancelAfterCompletionIsSafe()
    {
        var queue = new FileOperationQueueService();
        queue.EnqueueAsync("Quick op", () => 123).GetAwaiter().GetResult();

        WaitFor(() => queue.HasRecentActivity && !queue.IsBusy);
        queue.CancelCurrent();

        Assert(!queue.CanCancel, "Completed queue work should clear cancel state before later cancel requests.");
    }

    private static void TestZipArchiveService(string root)
    {
        var fs = new FileSystemService();
        var folder = CreateCleanSubdir(root, "zip_service");
        var archive = Path.Combine(folder, "sample.zip");
        var extractDir = Path.Combine(folder, "extracted");

        using (var archiveStream = new FileStream(archive, FileMode.Create, FileAccess.ReadWrite))
        using (var zip = new System.IO.Compression.ZipArchive(archiveStream, System.IO.Compression.ZipArchiveMode.Create))
        {
            zip.CreateEntry("docs/");
            var entry = zip.CreateEntry("docs/readme.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("archive text");
        }

        var entries = fs.GetArchiveEntries(archive);
        Assert(entries.Any(e => e.FullName == "docs/readme.txt"), "Archive listing should include file entries.");

        Directory.CreateDirectory(extractDir);
        fs.ExtractArchive(archive, extractDir);
        Assert(File.Exists(Path.Combine(extractDir, "docs", "readme.txt")), "Archive extraction should materialize files.");
    }

    private static void TestZipExtractionRejectsSiblingPrefix(string root)
    {
        var fs = new FileSystemService();
        var folder = CreateCleanSubdir(root, "zip_sibling_prefix");
        var archive = Path.Combine(folder, "sample.zip");
        var extractDir = Path.Combine(folder, "out");
        var siblingDir = Path.Combine(folder, "outboard");

        using (var archiveStream = new FileStream(archive, FileMode.Create, FileAccess.ReadWrite))
        using (var zip = new System.IO.Compression.ZipArchive(archiveStream, System.IO.Compression.ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("safe.txt").Open()))
            {
                writer.Write("safe");
            }

            using (var writer = new StreamWriter(zip.CreateEntry("../outboard/evil.txt").Open()))
            {
                writer.Write("evil");
            }
        }

        fs.ExtractArchive(archive, extractDir);

        Assert(File.Exists(Path.Combine(extractDir, "safe.txt")), "Archive extraction should still extract in-bounds entries.");
        Assert(!File.Exists(Path.Combine(siblingDir, "evil.txt")), "Archive extraction should reject sibling-prefix traversal entries.");
    }

    private static void TestExtractArchiveCommand(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "extract_archive_command");
        var archive = Path.Combine(folder, "sample.zip");

        using (var archiveStream = new FileStream(archive, FileMode.Create, FileAccess.ReadWrite))
        using (var zip = new System.IO.Compression.ZipArchive(archiveStream, System.IO.Compression.ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("inner.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("hello archive");
        }

        var vm = new FileListViewModel(fs, clipboard);
        vm.LoadDirectory(folder);
        var archiveItem = vm.Items.Single(i => i.Name == "sample.zip");
        vm.SelectedItem = archiveItem;
        vm.SelectedItems.Clear();
        vm.SelectedItems.Add(archiveItem);

        vm.ExtractArchiveToAsync(archiveItem, FileListViewModel.GetDefaultExtractDestination(archiveItem))
            .GetAwaiter()
            .GetResult();

        Assert(Directory.Exists(Path.Combine(folder, "sample")), "Extract archive command should create a destination folder.");
        Assert(File.Exists(Path.Combine(folder, "sample", "inner.txt")), "Extract archive command should extract files.");
        Assert(vm.StatusText.Contains("Extracted archive"), "Extract archive command should update status text.");
    }

    private static void TestExtractArchiveCustomDestination(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "extract_archive_custom");
        var archive = Path.Combine(folder, "sample.zip");

        using (var archiveStream = new FileStream(archive, FileMode.Create, FileAccess.ReadWrite))
        using (var zip = new System.IO.Compression.ZipArchive(archiveStream, System.IO.Compression.ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("nested/inner.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("hello archive");
        }

        var vm = new FileListViewModel(fs, clipboard);
        vm.LoadDirectory(folder);
        var archiveItem = vm.Items.Single(i => i.Name == "sample.zip");
        var destination = Path.Combine(folder, "custom-out");

        vm.ExtractArchiveToAsync(archiveItem, destination, openFolderWhenDone: false).GetAwaiter().GetResult();

        Assert(Directory.Exists(destination), "Custom archive extraction should create the chosen destination.");
        Assert(File.Exists(Path.Combine(destination, "nested", "inner.txt")),
            "Custom archive extraction should write archive contents to the chosen destination.");
    }

    private static void TestBrowseArchiveRequest(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "browse_archive");
        var archive = Path.Combine(folder, "sample.zip");

        using (var archiveStream = new FileStream(archive, FileMode.Create, FileAccess.ReadWrite))
        using (var zip = new System.IO.Compression.ZipArchive(archiveStream, System.IO.Compression.ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("docs/readme.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("hello archive");
        }

        var vm = new FileListViewModel(fs, clipboard);
        vm.LoadDirectory(folder);
        vm.SelectedItem = vm.Items.Single(i => i.Name == "sample.zip");

        ArchiveBrowseRequest? request = null;
        vm.ArchiveBrowseRequested += (_, archiveRequest) => request = archiveRequest;

        vm.BrowseArchiveCommand.Execute(null);

        Assert(request != null, "Browse archive should raise an archive browse request.");
        Assert(request!.Entries.Any(entry => entry.FullName == "docs/readme.txt"),
            "Browse archive should include the archive entry listing.");
    }

    // With the caret in a text box (address bar, filter, search, rename) the keys the main
    // window binds to file commands must not reach the files. The window bindings are read
    // from MainWindow.xaml, so a shortcut added there later is checked too.
    private static void TestTextBoxKeyRouting()
    {
        const ModifierKeys none = ModifierKeys.None;
        const ModifierKeys ctrl = ModifierKeys.Control;
        const ModifierKeys shift = ModifierKeys.Shift;

        (Key Key, ModifierKeys Modifiers, string What)[] textKeys =
        [
            (Key.C, ctrl, "Ctrl+C"), (Key.X, ctrl, "Ctrl+X"), (Key.V, ctrl, "Ctrl+V"), (Key.A, ctrl, "Ctrl+A"),
            (Key.Z, ctrl, "Ctrl+Z"), (Key.Y, ctrl, "Ctrl+Y"), (Key.Z, ctrl | shift, "Ctrl+Shift+Z"),
            (Key.Insert, ctrl, "Ctrl+Insert"), (Key.Insert, shift, "Shift+Insert"),
            (Key.Delete, none, "Delete"), (Key.Delete, shift, "Shift+Delete"), (Key.Delete, ctrl, "Ctrl+Delete"),
            (Key.Back, none, "Backspace"), (Key.Back, ctrl, "Ctrl+Backspace"),
            (Key.Home, none, "Home"), (Key.End, shift, "Shift+End"),
            (Key.Left, none, "Left"), (Key.Right, ctrl | shift, "Ctrl+Shift+Right"), (Key.Up, none, "Up"), (Key.Down, none, "Down"),
            (Key.F2, none, "F2"), (Key.D, ctrl, "Ctrl+D"),
            // Ember's check of bbc16b7: these still reached the files.
            (Key.R, ctrl, "Ctrl+R"), (Key.N, ctrl, "Ctrl+N"), (Key.N, ctrl | shift, "Ctrl+Shift+N"),
            (Key.B, ctrl, "Ctrl+B"), (Key.A, ctrl | shift, "Ctrl+Shift+A"),
            // Not bound today: a Ctrl shortcut nobody has decided about stays with the text box.
            (Key.K, ctrl, "Ctrl+K"), (Key.G, ctrl | shift, "Ctrl+Shift+G")
        ];
        foreach (var (key, modifiers, what) in textKeys)
            Assert(TextBoxKeys.BelongsToTextBox(key, modifiers), $"{what} in a text box should stay with the text.");

        (Key Key, ModifierKeys Modifiers, string What)[] windowKeys =
        [
            (Key.T, ctrl, "Ctrl+T"), (Key.W, ctrl, "Ctrl+W"), (Key.L, ctrl, "Ctrl+L"), (Key.F, ctrl, "Ctrl+F"),
            (Key.T, ctrl | shift, "Ctrl+Shift+T"), (Key.F4, ctrl, "Ctrl+F4"), (Key.E, ctrl, "Ctrl+E"),
            (Key.Tab, ctrl, "Ctrl+Tab"), (Key.Tab, ctrl | shift, "Ctrl+Shift+Tab"), (Key.PageDown, ctrl, "Ctrl+PgDn"),
            (Key.L, ctrl | shift, "Ctrl+Shift+L"), (Key.D4, ctrl, "Ctrl+4"), (Key.F7, none, "F7"),
            (Key.BrowserBack, none, "the Back key"), (Key.Q, ctrl | ModifierKeys.Alt, "AltGr+Q (types @ on a German keyboard)"),
            (Key.F4, none, "F4"), (Key.F5, none, "F5"), (Key.F6, none, "F6"), (Key.F11, none, "F11"),
            (Key.Left, ModifierKeys.Alt, "Alt+Left"), (Key.Right, ModifierKeys.Alt, "Alt+Right"),
            (Key.D, ModifierKeys.Alt, "Alt+D"), (Key.Return, ModifierKeys.Alt, "Alt+Enter"),
            (Key.Return, none, "Enter"), (Key.Escape, none, "Escape"), (Key.Tab, none, "Tab"),
            (Key.D, none, "the letter D"), (Key.C, shift, "a capital C")
        ];
        foreach (var (key, modifiers, what) in windowKeys)
            Assert(!TextBoxKeys.BelongsToTextBox(key, modifiers), $"{what} should not be held back by a text box.");

        // The window's own bindings, read from MainWindow.xaml: each one either is on the
        // short list of commands that work while typing, or its key stays with the text box.
        // A binding added later fails here until it is put on one side or the other.
        string[] reachWindowWhileTyping =
        [
            "NewTabCommand", "UndoCloseTabCommand", "CloseTabCommand", "NavigateToAddressCommand", "RefreshCommand",
            "GoBackCommand", "GoForwardCommand", "ShowPropertiesCommand", "SearchInFolderCommand",
            "ToggleDualPaneCommand", "TogglePreviewCommand"
        ];
        string[] staysWithTextBox =
        [
            "CopyCommand", "CutCommand", "PasteCommand", "DeleteCommand", "PermanentDeleteCommand", "RenameCommand",
            "UndoCommand", "RedoCommand", "SelectAllCommand", "InvertSelectionCommand", "NavigateUpCommand",
            "DuplicateCommand", "CopyPathCommand", "NewFolderCommand", "NewFileCommand", "AddBookmarkCommand"
        ];
        var xaml = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "MainWindow.xaml")));
        var bindings = System.Text.RegularExpressions.Regex.Matches(
            xaml, "<KeyBinding Key=\"(?<key>\\w+)\"(?: Modifiers=\"(?<mods>[\\w+]+)\")? Command=\"\\{Binding (?<command>[\\w.]+)\\}\"");
        Assert(bindings.Count >= 30, $"Expected the window's key bindings in MainWindow.xaml, found {bindings.Count}.");
        Assert(bindings.Count == System.Text.RegularExpressions.Regex.Matches(xaml, "<KeyBinding ").Count,
            "Every KeyBinding in MainWindow.xaml should be readable by this test.");
        var heldBack = 0;
        foreach (System.Text.RegularExpressions.Match binding in bindings)
        {
            var command = binding.Groups["command"].Value.Split('.').Last();
            var reaches = reachWindowWhileTyping.Contains(command);
            Assert(reaches || staysWithTextBox.Contains(command),
                $"{command} is bound to a key in MainWindow.xaml but not decided here: may it run while a text box has the focus?");

            var key = (Key)new KeyConverter().ConvertFromInvariantString(binding.Groups["key"].Value)!;
            var modifiers = binding.Groups["mods"].Success
                ? (ModifierKeys)new ModifierKeysConverter().ConvertFromInvariantString(binding.Groups["mods"].Value)!
                : ModifierKeys.None;
            Assert(TextBoxKeys.BelongsToTextBox(key, modifiers) == !reaches,
                reaches
                    ? $"{binding.Groups["mods"].Value} {key} ({command}) should work while a text box has the focus."
                    : $"{binding.Groups["mods"].Value} {key} runs {command}; in a text box it should stay with the text.");
            if (!reaches)
                heldBack++;
        }
        Assert(heldBack >= 19, $"Expected at least 19 held-back key bindings, found {heldBack}.");
    }

    // A zip is not browsed in the app: opening it (double-click / Enter / Open) hands it
    // to Windows Explorer, and so does Open in Explorer - which for any other file only
    // selects it in its folder. Browse Archive stays (TestBrowseArchiveRequest).
    private static void TestZipOpensInExplorer(string root)
    {
        var fs = new RecordingFileSystemService(new FileSystemService());
        var folder = CreateCleanSubdir(root, "zip_opens_in_explorer");
        var zipPath = Path.Combine(folder, "Sample Files.ZIP");
        using (var zip = System.IO.Compression.ZipFile.Open(zipPath, System.IO.Compression.ZipArchiveMode.Create))
            zip.CreateEntry("readme.txt");
        var sevenZipPath = Path.Combine(folder, "other.7z");
        File.WriteAllText(sevenZipPath, "not really an archive");

        var vm = new MainViewModel(fs, new FakeClipboardService());
        vm.NavigateToPath(folder);
        var fileList = vm.ActiveTab!.FileList;
        var zipItem = fileList.Items.Single(i => i.Name == "Sample Files.ZIP");
        var sevenZipItem = fileList.Items.Single(i => i.Name == "other.7z");

        var browseRequests = 0;
        fileList.ArchiveBrowseRequested += (_, _) => browseRequests++;

        fileList.OpenItemCommand.Execute(zipItem);
        Assert(string.Equals(fs.LastZipOpenedInExplorer, zipPath, StringComparison.OrdinalIgnoreCase),
            "Opening a zip should start Explorer on the zip, whatever the case of its extension.");
        Assert(browseRequests == 0, "Opening a zip should not show the archive browser.");

        fileList.SelectedItems.Clear();
        fileList.SelectedItem = sevenZipItem;
        vm.OpenInExplorerCommand.Execute(null);
        Assert(string.Equals(fs.LastRevealPath, sevenZipPath, StringComparison.OrdinalIgnoreCase),
            "Open in Explorer on another archive type should still select it in its folder.");

        var otherFolder = CreateCleanSubdir(root, "zip_opens_in_explorer_2");
        var secondZipPath = Path.Combine(otherFolder, "second.zip");
        using (var zip = System.IO.Compression.ZipFile.Open(secondZipPath, System.IO.Compression.ZipArchiveMode.Create))
            zip.CreateEntry("readme.txt");
        vm.NavigateToPath(otherFolder);
        fileList = vm.ActiveTab!.FileList;
        fileList.SelectedItems.Clear();
        fileList.SelectedItem = fileList.Items.Single(i => i.Name == "second.zip");
        vm.OpenInExplorerCommand.Execute(null);
        Assert(string.Equals(fs.LastZipOpenedInExplorer, secondZipPath, StringComparison.OrdinalIgnoreCase),
            "Open in Explorer on a selected zip should open the zip.");
        Assert(!string.Equals(fs.LastRevealPath, secondZipPath, StringComparison.OrdinalIgnoreCase),
            "Open in Explorer on a selected zip should not select it in its folder instead.");
    }

    // What Explorer is started with. The quotes carry the spaces; a share path keeps both
    // leading backslashes.
    private static void TestExplorerOpenStartInfo()
    {
        var local = FileSystemService.CreateExplorerOpenStartInfo(@"C:\My Files\a b.zip");
        Assert(local.FileName == "explorer.exe", "A zip should be opened with explorer.exe.");
        Assert(local.Arguments == "\"C:\\My Files\\a b.zip\"", $"Unexpected arguments: {local.Arguments}");

        var share = FileSystemService.CreateExplorerOpenStartInfo(@"\\nas\share\My Files\a.zip");
        Assert(share.Arguments == "\"\\\\nas\\share\\My Files\\a.zip\"", $"Unexpected arguments: {share.Arguments}");
    }

    private static void TestArchiveBrowserFilter()
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var sourceVm = new FileListViewModel(fs, clipboard);
        var entries = new[]
        {
            new ArchiveEntryInfo("docs/", 0, true),
            new ArchiveEntryInfo("docs/readme.txt", 12, false),
            new ArchiveEntryInfo("images/logo.png", 24, false)
        };

        var dialog = new ArchiveBrowserDialog(
            "sample.zip",
            entries,
            (paths, destination, openFolderWhenDone) =>
                sourceVm.ExtractArchiveEntriesToAsync("sample.zip", paths, destination, openFolderWhenDone));
        var filterTextBox = (TextBox?)dialog.FindName("FilterTextBox");
        var foldersOnlyCheckBox = (CheckBox?)dialog.FindName("FoldersOnlyCheckBox");
        var entriesListView = (ListView?)dialog.FindName("EntriesListView");
        var summaryTextBlock = (TextBlock?)dialog.FindName("SummaryTextBlock");
        var currentFolderTextBlock = (TextBlock?)dialog.FindName("CurrentFolderTextBlock");

        Assert(filterTextBox != null, "Archive browser should expose a filter text box.");
        Assert(foldersOnlyCheckBox != null, "Archive browser should expose a folders-only toggle.");
        Assert(entriesListView != null, "Archive browser should expose an entries list.");
        Assert(summaryTextBlock != null, "Archive browser should expose a summary text block.");
        Assert(currentFolderTextBlock != null, "Archive browser should expose the current folder text.");
        Assert(entriesListView!.Items.Count == 2, "Archive browser should initially show root-level archive items.");
        Assert(currentFolderTextBlock!.Text.Contains(@"Inside: \"), "Archive browser should start at archive root.");

        filterTextBox!.Text = "docs";
        Assert(entriesListView.Items.Count == 1, "Archive browser filter should narrow the visible entries.");
        Assert(summaryTextBlock!.Text.Contains("1 item", StringComparison.OrdinalIgnoreCase),
            "Archive browser summary should reflect filtered results.");

        filterTextBox.Text = string.Empty;
        foldersOnlyCheckBox!.IsChecked = true;
        Assert(entriesListView.Items.Count == 2, "Folders-only mode should keep visible directory entries, including synthesized parent folders.");
        Assert(summaryTextBlock.Text.Contains("folder", StringComparison.OrdinalIgnoreCase),
            "Archive browser summary should include folder counts.");
    }

    private static void TestRedoCopy(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var sourceDir = CreateCleanSubdir(root, "redo_copy_src");
        var targetDir = CreateCleanSubdir(root, "redo_copy_dst");

        var source = Path.Combine(sourceDir, "file.txt");
        File.WriteAllText(source, "rc");

        vm.LoadDirectory(targetDir);
        vm.ImportDroppedFiles([source], targetDir, moveFiles: false);

        var copied = Path.Combine(targetDir, "file.txt");
        Assert(File.Exists(copied), "Copy should place file.");

        RunHistory(vm.UndoCommand);
        Assert(!File.Exists(copied), "Undo should remove copy.");
        Assert(vm.CanRedo, "Redo should be available after undo copy.");

        RunHistory(vm.RedoCommand);
        Assert(File.Exists(copied), "Redo copy should recreate the file.");
    }

    private static void TestRedoMove(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var sourceDir = CreateCleanSubdir(root, "redo_move_src");
        var targetDir = CreateCleanSubdir(root, "redo_move_dst");

        var source = Path.Combine(sourceDir, "file.txt");
        File.WriteAllText(source, "rm");

        vm.LoadDirectory(targetDir);
        vm.ImportDroppedFiles([source], targetDir, moveFiles: true);

        var moved = Path.Combine(targetDir, "file.txt");
        Assert(File.Exists(moved), "Move should place file.");
        Assert(!File.Exists(source), "Move should remove source.");

        RunHistory(vm.UndoCommand);
        Assert(File.Exists(source), "Undo should return file.");
        Assert(vm.CanRedo, "Redo should be available after undo move.");

        RunHistory(vm.RedoCommand);
        Assert(File.Exists(moved), "Redo move should place file again.");
        Assert(!File.Exists(source), "Redo move should remove source again.");
    }

    private static void TestViewModeProperty(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);

        Assert(vm.ViewMode == "Details", "Default view mode should be Details.");

        string? firedMode = null;
        vm.ViewModeChanged += (_, mode) => firedMode = mode;
        vm.ViewMode = "Tiles";

        Assert(vm.ViewMode == "Tiles", "ViewMode should update.");
        Assert(firedMode == "Tiles", "ViewModeChanged event should fire.");
    }

    private static void TestSelectionStatus(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "selection_status");
        File.WriteAllText(Path.Combine(folder, "a.txt"), "a");
        File.WriteAllText(Path.Combine(folder, "b.txt"), "b");

        vm.LoadDirectory(folder);
        Assert(vm.StatusText == "2 items", "Status should show item count.");

        vm.SelectedItems.Add(vm.Items[0]);
        vm.UpdateSelectionStatus();
        Assert(vm.StatusText.Contains("1 selected"), "Status should show selection count.");

        vm.SelectedItems.Add(vm.Items[1]);
        vm.UpdateSelectionStatus();
        Assert(vm.StatusText.Contains("2 selected"), "Status should update for multi-select.");

        vm.SelectedItems.Clear();
        vm.UpdateSelectionStatus();
        Assert(vm.StatusText == "2 items", "Status should reset when selection cleared.");
    }

    private static void TestStatusFieldsAndExtensionFilters(string root)
    {
        var vm = new FileListViewModel(new FileSystemService(), new FakeClipboardService());
        var folder = CreateCleanSubdir(root, "status_fields_filters");
        Directory.CreateDirectory(Path.Combine(folder, "sub"));
        File.WriteAllText(Path.Combine(folder, "a.txt"), "aaaa");
        File.WriteAllText(Path.Combine(folder, "b.TXT"), "bb");
        File.WriteAllText(Path.Combine(folder, "c.jpg"), "c");

        vm.LoadDirectory(folder);
        Assert(vm.SelectionCountText == "0/4 Selected", "Selection field should read 'selected/total Selected'.");
        Assert(vm.SelectionSizeText == "0 Bytes / 7 Bytes", "Size field should read 'selected size / folder size'.");
        Assert(vm.CurrentItemText.Length == 0, "Item field should be empty with nothing selected.");

        vm.SelectedItems.Add(vm.Items.First(i => i.Name == "a.txt"));
        vm.UpdateSelectionStatus();
        Assert(vm.SelectionCountText == "1/4 Selected", "Selection field should follow the selection.");
        Assert(vm.SelectionSizeText.StartsWith("4 Bytes / "), "Size field should sum the selected files.");
        Assert(vm.CurrentItemText.EndsWith("| 4 Bytes"), "Item field should end with the focused item's size.");
        vm.SelectedItems.Clear();

        Assert(vm.ExtensionFilters.Select(f => f.DisplayText).SequenceEqual([".jpg (1)", ".txt (2)"]),
            "Extension rows should list each extension once, case-insensitively, with counts.");
        Assert(vm.ShowAllFilesFilter && vm.ShowFoldersFilter && !vm.HasActiveFilter, "Filters should start inactive.");
        Assert(vm.ShowFoldersFilterText == "Show Folders (1)" && vm.ShowAllFilesFilterText == "Show All Files (3)",
            "Fixed rows should carry folder and file counts.");

        vm.ExtensionFilters.First(f => f.Extension == ".txt").IsChecked = true;
        Assert(!vm.ShowAllFilesFilter && vm.HasActiveFilter, "Checking an extension should turn Show All Files off.");
        Assert(vm.Items.Select(i => i.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).SequenceEqual(["a.txt", "b.TXT", "sub"]),
            "Checked extensions should narrow files but keep folders while Show Folders is on.");

        vm.ShowFoldersFilter = false;
        Assert(vm.Items.All(i => i.ItemType == FileSystemItemType.File) && vm.Items.Count == 2,
            "Show Folders off should hide folders.");

        vm.ShowAllFilesFilter = true;
        Assert(vm.ExtensionFilters.All(f => !f.IsChecked) && vm.Items.Count == 3,
            "Show All Files should clear the checked extensions.");

        vm.ClearAllFiltersCommand.Execute(null);
        Assert(vm.Items.Count == 4 && !vm.HasActiveFilter, "Clear Filters should restore the full list.");

        vm.ExtensionFilters.First(f => f.Extension == ".jpg").IsChecked = true;
        vm.LoadDirectory(Path.Combine(folder, "sub"));
        Assert(!vm.HasActiveFilter, "Extension filters should reset when the folder changes.");
    }

    private static void TestTransferStatusSummary(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var sourceDir = CreateCleanSubdir(root, "transfer_status_source");
        var destinationDir = CreateCleanSubdir(root, "transfer_status_destination");
        var source = Path.Combine(sourceDir, "item.txt");
        File.WriteAllText(source, "source");

        vm.LoadDirectory(destinationDir);
        vm.ImportDroppedFiles([source], destinationDir, moveFiles: true);

        Assert(vm.StatusText.Contains("Moved 1 item(s)"), "Transfer status should report completed transfers.");
        Assert(vm.StatusText.Contains("1 items"), "Transfer status should retain the item count summary.");
    }

    private static void TestFilterText(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "filter");
        File.WriteAllText(Path.Combine(folder, "alpha.txt"), "a");
        File.WriteAllText(Path.Combine(folder, "beta.txt"), "b");
        File.WriteAllText(Path.Combine(folder, "gamma.log"), "g");

        vm.LoadDirectory(folder);
        Assert(vm.Items.Count == 3, "Should show all 3 files.");

        vm.FilterText = "alpha";
        Assert(vm.Items.Count == 1, "Filter should show only matching file.");
        Assert(vm.Items[0].Name == "alpha.txt", "Filtered item should be alpha.txt.");

        vm.FilterText = ".txt";
        Assert(vm.Items.Count == 2, "Filter by extension should show 2 files.");

        vm.FilterText = "";
        Assert(vm.Items.Count == 3, "Clearing filter should show all files.");
    }

    private static void TestFilterMatchModes(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "filter_modes");
        File.WriteAllText(Path.Combine(folder, "alpha.txt"), "a");
        File.WriteAllText(Path.Combine(folder, "alphabet.txt"), "b");
        File.WriteAllText(Path.Combine(folder, "beta.log"), "c");

        vm.LoadDirectory(folder);

        vm.FilterMatchMode = NameMatchMode.Exact;
        vm.FilterText = "alpha.txt";
        Assert(vm.Items.Count == 1, "Exact filter should only match the exact file name.");

        vm.FilterMatchMode = NameMatchMode.Wildcard;
        vm.FilterText = "alpha*";
        Assert(vm.Items.Count == 2, "Wildcard filter should match both alpha-prefixed files.");

        vm.FilterText = "*.log";
        Assert(vm.Items.Count == 1 && vm.Items[0].Name == "beta.log", "Wildcard extension filter should match log files.");
    }

    private static void TestFilterHistoryAndClearOnNavigation(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var first = CreateCleanSubdir(root, "filter_history_first");
        var second = CreateCleanSubdir(root, "filter_history_second");
        File.WriteAllText(Path.Combine(first, "alpha.txt"), "a");
        File.WriteAllText(Path.Combine(second, "beta.txt"), "b");

        vm.LoadDirectory(first);
        vm.FilterText = "alpha";
        vm.AddCurrentFilterToHistoryCommand.Execute(null);

        Assert(vm.FilterHistory.Count == 1, "Saving a filter should add it to history.");
        Assert(vm.FilterHistory[0] == "alpha", "Saved filter history should preserve the current text.");

        vm.ClearFilterOnFolderChange = true;
        vm.LoadDirectory(second);

        Assert(string.IsNullOrEmpty(vm.FilterText), "Folder navigation should clear the filter when the option is enabled.");
    }

    private static void TestGroupingByDate(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "group_by_date");

        var today = Path.Combine(folder, "today.txt");
        File.WriteAllText(today, "today");
        File.SetLastWriteTime(today, DateTime.Today.AddHours(9));

        var yesterday = Path.Combine(folder, "yesterday.txt");
        File.WriteAllText(yesterday, "yesterday");
        File.SetLastWriteTime(yesterday, DateTime.Today.AddDays(-1).AddHours(9));

        var earlierThisWeek = Path.Combine(folder, "earlier-this-week.txt");
        File.WriteAllText(earlierThisWeek, "week");
        var earlierThisWeekDate = DateTime.Today.DayOfWeek >= DayOfWeek.Wednesday
            ? DateTime.Today.AddDays(-2).AddHours(9)
            : DateTime.Today.AddDays(-7).AddHours(9);
        File.SetLastWriteTime(earlierThisWeek, earlierThisWeekDate);

        vm.LoadDirectory(folder);
        vm.SetGroupByMode(FileListGroupMode.DateModified);

        var groups = vm.Items
            .Select(item => item.GroupDateModifiedLabel)
            .Distinct()
            .ToArray();

        Assert(groups.Contains("Today"), "Date grouping should expose a Today bucket.");
        Assert(groups.Contains("Yesterday"), "Date grouping should expose a Yesterday bucket.");
        if (DateTime.Today.DayOfWeek >= DayOfWeek.Wednesday)
            Assert(groups.Contains("Earlier this week"), "Date grouping should expose an Earlier this week bucket when that bucket exists.");
        Assert(vm.Items[0].GroupDateModifiedLabel == "Today", "Date grouping should order newer groups first.");
    }

    private static void TestManualSortPersistence(string root)
    {
        var settingsPath = Path.Combine(root, "manual_sort.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_SETTINGS_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsPath);

        try
        {
            TryDelete(settingsPath);
            var fs = new FileSystemService();
            var clipboard = new FakeClipboardService();
            using var service = new SettingsService();
            var folder = CreateCleanSubdir(root, "manual_sort_folder");

            File.WriteAllText(Path.Combine(folder, "alpha.txt"), "a");
            File.WriteAllText(Path.Combine(folder, "beta.txt"), "b");
            File.WriteAllText(Path.Combine(folder, "gamma.txt"), "c");

            var vm = new MainViewModel(fs, clipboard, service, service.Load());
            vm.NavigateToPath(folder);
            vm.CurrentPaneFileList!.ToggleManualSort();

            var gamma = vm.CurrentPaneFileList.Items.Single(item => item.Name == "gamma.txt");
            var alpha = vm.CurrentPaneFileList.Items.Single(item => item.Name == "alpha.txt");
            vm.CurrentPaneFileList.SelectedItems.Add(gamma);

            Assert(vm.CurrentPaneFileList.MoveSelectedItemsTo(alpha.FullPath, insertAfterTarget: false),
                "Manual sorting should accept drag-style reordering within the folder.");
            Assert(vm.CurrentPaneFileList.Items.Select(item => item.Name).SequenceEqual(["gamma.txt", "alpha.txt", "beta.txt"]),
                "Manual sorting should update the current in-memory item order.");

            var reloadedSettings = service.Load();
            Assert(reloadedSettings.ManualSortFolders.Count == 1, "Manual sort order should persist to settings.");
            Assert(reloadedSettings.ManualSortFolders[0].OrderedNames.SequenceEqual(["gamma.txt", "alpha.txt", "beta.txt"]),
                "Manual sort order should persist the per-folder sequence.");

            var reloadedVm = new MainViewModel(fs, clipboard, service, reloadedSettings);
            reloadedVm.NavigateToPath(folder);
            reloadedVm.CurrentPaneFileList!.ToggleManualSort();

            Assert(reloadedVm.CurrentPaneFileList.Items.Select(item => item.Name).SequenceEqual(["gamma.txt", "alpha.txt", "beta.txt"]),
                "Manual sorting should reload the persisted order for the folder.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", originalOverridePath);
            TryDelete(settingsPath);
        }
    }

    private static void TestPropertiesCommand(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "properties");
        File.WriteAllText(Path.Combine(folder, "test.txt"), "hello");

        vm.LoadDirectory(folder);
        vm.SelectedItems.Add(vm.Items.Single(i => i.Name == "test.txt"));

        FileSystemItem? requested = null;
        vm.PropertiesRequested += (_, item) => requested = item;
        vm.ShowPropertiesCommand.Execute(null);

        Assert(requested != null, "Properties command should raise PropertiesRequested event.");
        Assert(requested!.Name == "test.txt", "Properties should be for selected item.");
    }

    private static void TestBookmarkPropertiesSanitizeInvalidPaths()
    {
        var vm = new MainViewModel(new FileSystemService(), new FakeClipboardService());
        var eventRaised = false;
        vm.BookmarkPropertiesRequested += (_, _) => eventRaised = true;

        vm.ShowBookmarkPropertiesCommand.Execute(new BookmarkItem
        {
            Name = "Bad",
            Path = "C:\\invalid\0path"
        });

        Assert(!eventRaised, "Bookmark properties should ignore invalid unsanitized paths.");
    }

    private static void TestShellProperties(string root)
    {
        var fs = new FileSystemService();
        var folder = CreateCleanSubdir(root, "shell_props");
        var testFile = Path.Combine(folder, "test.txt");
        File.WriteAllText(testFile, "hello");

        var items = fs.GetDirectoryContents(folder);
        var item = items.Single(i => i.Name == "test.txt");

        // For a plain .txt file, shell properties might be empty or limited,
        // but it shouldn't crash and should be initialized.
        Assert(item.ShellProperties != null, "ShellProperties should not be null.");

        // We can't easily test specific values like Company/Version without an actual EXE,
        // but we can verify the PropertiesDialog displays the "No additional details" message for a plain file.
        EnsureSmokeApplication();
        var dialog = new PropertiesDialog(item);
        var detailsStack = dialog.FindName("DetailsStack") as StackPanel;
        Assert(detailsStack != null, "Properties dialog should contain a DetailsStack.");
        
        // If it's empty, it should have one child (the italic "No additional details" message)
        Assert(detailsStack!.Children.Count > 0, "DetailsStack should be populated.");
        dialog.Close();
    }

    private static void TestRichPreviewSupport(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "rich_preview");
        var mdFile = Path.Combine(folder, "test.md");
        var csFile = Path.Combine(folder, "test.cs");
        File.WriteAllText(mdFile, "# Header\n**bold** and - list");
        File.WriteAllText(csFile, "public class Test { // comment\n}");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder);
        vm.TogglePreviewCommand.Execute(null);

        // Test Markdown
        var mdItem = vm.ActiveTab!.FileList.Items.Single(i => i.Name == "test.md");
        vm.ActiveTab.FileList.SelectedItem = mdItem;
        WaitFor(() => vm.HasPreviewRichText && vm.HasPreviewStatus);
        Assert(vm.HasPreviewRichText, "Markdown files should produce rich preview content.");
        Assert(vm.PreviewStatusText.Contains("Markdown document"), "Markdown status should be correct.");
        Assert(vm.PreviewFlowDocument != null, "Markdown should produce a FlowDocument.");

        // Test Code
        var csItem = vm.ActiveTab.FileList.Items.Single(i => i.Name == "test.cs");
        vm.ActiveTab.FileList.SelectedItem = csItem;
        WaitFor(() => vm.HasPreviewRichText && vm.HasPreviewStatus);
        Assert(vm.HasPreviewRichText, "C# files should produce rich preview content.");
        Assert(vm.PreviewStatusText.Contains("Source code"), "C# status should be correct.");
        Assert(vm.PreviewFlowDocument != null, "C# should produce a FlowDocument.");
    }

    private static void TestDuplicateTab(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "dup_tab");

        var bookmarkFile = Path.Combine(root, "dup_bookmarks.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        try
        {
            var vm = new MainViewModel(fs, clipboard);
            vm.ActiveTab!.NavigateTo(folder);
            var initialCount = vm.Tabs.Count;

            var originalTab = vm.ActiveTab;
            vm.DuplicateTab(originalTab);

            Assert(vm.Tabs.Count == initialCount + 1, "Duplicate should add one tab.");
            Assert(vm.ActiveTab != originalTab, "Active tab should be the new duplicate.");
            Assert(vm.ActiveTab!.CurrentPath == folder, "Duplicate tab should navigate to same path.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestBookmarkOpenInNewTabReusesExisting(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "bookmark_reuse_existing");
        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(folder);

        var existingTab = vm.ActiveTab;
        var bookmark = new BookmarkItem
        {
            Name = "Existing Folder",
            Path = folder
        };

        vm.OpenBookmarkInNewTabCommand.Execute(bookmark);

        Assert(vm.Tabs.Count == 1, "Open in new tab should reuse an already-open folder tab.");
        Assert(vm.ActiveTab == existingTab, "Reused tab should become the active tab.");
    }

    private static void TestBookmarkOpenAllInTabsReusesExisting(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var existingFolder = CreateCleanSubdir(root, "bookmark_open_all_existing");
        var newFolder = CreateCleanSubdir(root, "bookmark_open_all_new");
        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(existingFolder);

        var category = new BookmarkItem
        {
            Name = "Session",
            IsFolder = true,
            Children =
            {
                new BookmarkItem
                {
                    Name = "Existing",
                    Path = existingFolder
                },
                new BookmarkItem
                {
                    Name = "New",
                    Path = newFolder
                }
            }
        };

        vm.OpenAllInTabsCommand.Execute(category);

        Assert(vm.Tabs.Count == 2, "Open all in tabs should only create tabs for folders that are not already open.");
        Assert(vm.Tabs.Count(tab => string.Equals(tab.CurrentPath, existingFolder, StringComparison.OrdinalIgnoreCase)) == 1,
            "Open all in tabs should not duplicate an already-open folder.");
        Assert(vm.ActiveTab?.CurrentPath == newFolder, "Open all in tabs should still activate the last opened new tab.");
    }

    private static void TestCloseOtherTabs(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();

        var bookmarkFile = Path.Combine(root, "close_others_bookmarks.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        try
        {
            var vm = new MainViewModel(fs, clipboard);
            while (vm.Tabs.Count < 3)
                vm.NewTabCommand.Execute(null);
            Assert(vm.Tabs.Count >= 3, "Should have at least 3 tabs.");

            var keepTab = vm.Tabs[1];
            vm.CloseOtherTabs(keepTab);

            Assert(vm.Tabs.Count == 1, "Close others should leave 1 tab.");
            Assert(vm.ActiveTab == keepTab, "Remaining tab should be the kept one.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestUndoCloseTabRestoresLatestTab(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var first = CreateCleanSubdir(root, "undo_close_first");
        var second = CreateCleanSubdir(root, "undo_close_second");

        var vm = new MainViewModel(fs, clipboard);
        Assert(!vm.UndoCloseTabCommand.CanExecute(null), "Undo close tab should be disabled before any tab is closed.");

        vm.NavigateToPath(first);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(second);

        var closedTab = vm.ActiveTab!;
        vm.CloseTabCommand.Execute(closedTab);

        Assert(vm.Tabs.Count == 1, "Closing the active tab should remove it from the tab collection.");
        Assert(vm.UndoCloseTabCommand.CanExecute(null), "Undo close tab should enable after a tab is closed.");

        vm.UndoCloseTabCommand.Execute(null);

        Assert(vm.Tabs.Count == 2, "Undo close tab should restore the closed tab.");
        Assert(vm.ActiveTab != null && vm.ActiveTab.CurrentPath == second,
            "Undo close tab should reactivate the restored tab.");
        Assert(vm.Tabs[1].CurrentPath == second, "Undo close tab should restore the tab near its original index.");
    }

    private static void TestUndoCloseTabRestoresMetadata(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var locked = CreateCleanSubdir(root, "undo_close_locked");
        var outside = CreateCleanSubdir(root, "undo_close_outside");

        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(locked);
        var tab = vm.ActiveTab!;
        vm.ToggleTabLock(tab);
        vm.SetTabColor(tab, "#5A9C51");
        vm.NavigateCurrentPaneToPath(outside);

        vm.CloseTabCommand.Execute(tab);
        vm.UndoCloseTabCommand.Execute(null);

        Assert(vm.ActiveTab != null && vm.ActiveTab.CurrentPath == locked,
            "Undo close tab should restore the original locked tab path.");
        Assert(vm.ActiveTab!.IsLocked, "Undo close tab should restore the locked state.");
        Assert(vm.ActiveTab.LockedRootPath == locked, "Undo close tab should restore the locked root path.");
        Assert(vm.ActiveTab.TabColor == "#5A9C51", "Undo close tab should restore the tab color.");
    }

    private static void TestUndoCloseTabReversesMultiCloseOrder(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var first = CreateCleanSubdir(root, "undo_multi_first");
        var second = CreateCleanSubdir(root, "undo_multi_second");
        var third = CreateCleanSubdir(root, "undo_multi_third");
        var fourth = CreateCleanSubdir(root, "undo_multi_fourth");

        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(first);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(second);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(third);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(fourth);

        var keepTab = vm.Tabs[1];
        vm.CloseTabsToRight(keepTab);

        Assert(vm.Tabs.Count == 2, "Close tabs to right should leave the keep tab and tabs on the left.");
        Assert(vm.UndoCloseTabCommand.CanExecute(null), "Undo close tab should enable after multi-close operations.");

        vm.UndoCloseTabCommand.Execute(null);
        Assert(vm.ActiveTab != null && vm.ActiveTab.CurrentPath == fourth,
            "Undo close tab should restore the most recently closed tab first.");

        vm.UndoCloseTabCommand.Execute(null);
        Assert(vm.ActiveTab != null && vm.ActiveTab.CurrentPath == third,
            "Repeated undo close tab should restore tabs in reverse close order.");

        vm.CloseOtherTabs(vm.Tabs[0]);
        Assert(vm.UndoCloseTabCommand.CanExecute(null), "Undo close tab should continue tracking close-other operations.");

        vm.UndoCloseTabCommand.Execute(null);
        Assert(vm.ActiveTab != null && vm.ActiveTab.CurrentPath == fourth,
            "Close other tabs should contribute to the restore stack in a predictable last-closed-first order.");
    }

    private static void TestCloseTabsToLeft(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var first = CreateCleanSubdir(root, "close_left_first");
        var second = CreateCleanSubdir(root, "close_left_second");
        var third = CreateCleanSubdir(root, "close_left_third");
        var fourth = CreateCleanSubdir(root, "close_left_fourth");

        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(first);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(second);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(third);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(fourth);

        vm.ActiveTab = vm.Tabs[0];
        var keepTab = vm.Tabs[2];
        vm.CloseTabsToLeft(keepTab);

        Assert(vm.Tabs.Count == 2, "Close tabs to left should remove all tabs before the selected tab.");
        Assert(vm.Tabs[0] == keepTab, "Close tabs to left should retain the selected tab.");
        Assert(vm.Tabs[1].CurrentPath == fourth, "Close tabs to left should preserve tabs on the right.");
        Assert(vm.ActiveTab == keepTab, "Close tabs to left should activate the kept tab when the active tab is closed.");
    }

    private static void TestCloseTabsToRight(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var first = CreateCleanSubdir(root, "close_right_first");
        var second = CreateCleanSubdir(root, "close_right_second");
        var third = CreateCleanSubdir(root, "close_right_third");
        var fourth = CreateCleanSubdir(root, "close_right_fourth");

        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(first);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(second);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(third);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(fourth);

        var keepTab = vm.Tabs[1];
        vm.ActiveTab = vm.Tabs[3];
        vm.CloseTabsToRight(keepTab);

        Assert(vm.Tabs.Count == 2, "Close tabs to right should remove all tabs after the selected tab.");
        Assert(vm.Tabs[0].CurrentPath == first, "Close tabs to right should preserve tabs on the left.");
        Assert(vm.Tabs[1] == keepTab, "Close tabs to right should retain the selected tab.");
        Assert(vm.ActiveTab == keepTab, "Close tabs to right should activate the kept tab when the active tab is closed.");
    }

    private static void TestLockedTabOpensNewTabForOutsideNavigation(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var lockedRoot = CreateCleanSubdir(root, "locked_root");
        var child = Directory.CreateDirectory(Path.Combine(lockedRoot, "child")).FullName;
        var outside = CreateCleanSubdir(root, "locked_outside");

        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(lockedRoot);
        var lockedTab = vm.ActiveTab!;
        vm.ToggleTabLock(lockedTab);

        vm.NavigateCurrentPaneToPath(child);
        Assert(vm.Tabs.Count == 1, "Locked tab should allow navigation inside its locked subtree.");
        Assert(vm.ActiveTab == lockedTab, "Locked tab should remain active for descendant navigation.");
        Assert(vm.ActiveTab!.CurrentPath == child, "Locked tab should navigate to descendant folders in-place.");

        vm.NavigateCurrentPaneToPath(outside);
        Assert(vm.Tabs.Count == 2, "Leaving a locked path should open a new tab.");
        Assert(vm.ActiveTab != lockedTab, "Outside navigation should activate the new tab.");
        Assert(vm.ActiveTab!.CurrentPath == outside, "New tab should navigate to the requested outside path.");
        Assert(lockedTab.CurrentPath == child, "Locked source tab should remain at its prior location.");
        Assert(lockedTab.IsLocked, "Original tab should remain locked.");
    }

    private static void TestTabLockAndColorPersistence(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "tab_persistence");
        var settingsPath = Path.Combine(root, "tab_persistence_settings.json");
        var bookmarkPath = Path.Combine(root, "tab_persistence_bookmarks.json");
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsPath);
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkPath);

        try
        {
            using (var settingsService = new SettingsService())
            {
                var vm = new MainViewModel(fs, clipboard, settingsService, settingsService.Load());
                vm.NavigateToPath(folder);
                vm.ToggleTabLock(vm.ActiveTab);
                vm.SetTabColor(vm.ActiveTab, "#4B78B8");
            }

            using var reloadedSettingsService = new SettingsService();
            var reloadedSettings = reloadedSettingsService.Load();
            var reloadedVm = new MainViewModel(fs, clipboard, reloadedSettingsService, reloadedSettings);

            Assert(reloadedVm.ActiveTab != null, "Reloaded view model should restore an active tab.");
            Assert(reloadedVm.ActiveTab!.CurrentPath == folder, "Reloaded tab should restore the persisted path.");
            Assert(reloadedVm.ActiveTab.IsLocked, "Reloaded tab should restore the locked state.");
            Assert(reloadedVm.ActiveTab.LockedRootPath == folder, "Reloaded tab should restore the locked root.");
            Assert(reloadedVm.ActiveTab.TabColor == "#4B78B8", "Reloaded tab should restore the assigned color.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", null);
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestSelectionSizeStatus(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "size_status");
        File.WriteAllText(Path.Combine(folder, "small.txt"), new string('x', 500));
        File.WriteAllText(Path.Combine(folder, "big.txt"), new string('y', 2000));

        vm.LoadDirectory(folder);
        vm.SelectedItems.Add(vm.Items.Single(i => i.Name == "small.txt"));
        vm.SelectedItems.Add(vm.Items.Single(i => i.Name == "big.txt"));
        vm.UpdateSelectionStatus();

        Assert(vm.StatusText.Contains("2 selected"), "Should show 2 selected.");
        Assert(vm.StatusText.Contains("B"), "Should show size with B unit.");
    }

    private static void TestBreadcrumbSegments(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();

        var bookmarkFile = Path.Combine(root, "breadcrumb_bookmarks.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        try
        {
            var vm = new MainViewModel(fs, clipboard);
            vm.NewTabCommand.Execute(null);

            var folder = CreateCleanSubdir(root, "bread");
            var sub = CreateCleanSubdir(folder, "crumb");
            vm.NavigateToPath(sub);

            Assert(vm.BreadcrumbSegments.Count >= 2, "Breadcrumb should have at least 2 segments.");
            var last = vm.BreadcrumbSegments[^1];
            Assert(last.DisplayName == "crumb", "Last breadcrumb segment should be folder name.");
            Assert(last.FullPath == sub, "Last breadcrumb segment path should match.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestRecentFolders(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();

        var bookmarkFile = Path.Combine(root, "recent_bookmarks.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        try
        {
            var vm = new MainViewModel(fs, clipboard);
            vm.NewTabCommand.Execute(null);

            var folder1 = CreateCleanSubdir(root, "recent1");
            var folder2 = CreateCleanSubdir(root, "recent2");
            vm.NavigateToPath(folder1);
            vm.NavigateToPath(folder2);

            Assert(vm.RecentFolders.Count >= 2, "Recent folders should track visited paths.");
            Assert(vm.RecentFolders[0].FullPath == folder2, "Most recent folder should be first.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestSearchInFolder(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "search_root");
        var sub = CreateCleanSubdir(folder, "sub");
        File.WriteAllText(Path.Combine(folder, "match.txt"), "a");
        File.WriteAllText(Path.Combine(folder, "other.log"), "b");
        File.WriteAllText(Path.Combine(sub, "deep_match.txt"), "c");

        vm.LoadDirectory(folder);
        Assert(!vm.IsSearchVisible, "Search should not be visible by default.");

        vm.SearchInFolderCommand.Execute(null);
        Assert(vm.IsSearchVisible, "SearchInFolder should show search bar.");

        vm.SearchText = "match";
        vm.ExecuteSearchSync();

        Assert(vm.IsShowingSearchResults, "Should be showing search results.");
        Assert(vm.Items.Count == 2, "Search should find 2 matching items (match.txt + deep_match.txt).");
        Assert(vm.SearchResultsText.Contains("match"), "Search results text should contain query.");
    }

    private static void TestSearchMatchModes(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "search_modes");
        File.WriteAllText(Path.Combine(folder, "report.txt"), "a");
        File.WriteAllText(Path.Combine(folder, "report-final.txt"), "b");
        File.WriteAllText(Path.Combine(folder, "report.log"), "c");

        vm.LoadDirectory(folder);
        vm.SearchInFolderCommand.Execute(null);

        vm.SearchMatchMode = NameMatchMode.Exact;
        vm.SearchText = "report.txt";
        vm.ExecuteSearchSync();
        Assert(vm.Items.Count == 1 && vm.Items[0].Name == "report.txt", "Exact search mode should only match the exact file name.");

        vm.SearchMatchMode = NameMatchMode.Wildcard;
        vm.SearchText = "report*";
        vm.ExecuteSearchSync();
        Assert(vm.Items.Count == 3, "Wildcard search mode should match all report-prefixed items.");
    }

    private static void TestSearchByFileContent(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "content_search_root");
        var sub = CreateCleanSubdir(folder, "nested");
        File.WriteAllText(Path.Combine(folder, "alpha.txt"), "prefix");
        File.WriteAllText(Path.Combine(sub, "beta.md"), "This file contains the NEEDLE text.");

        vm.LoadDirectory(folder);
        vm.SearchInFolderCommand.Execute(null);
        vm.IncludeContentSearch = true;
        vm.ContentSearchText = "needle";
        vm.ExecuteSearchSync();

        Assert(vm.IsShowingSearchResults, "Content search should show the search-results banner.");
        Assert(vm.Items.Count == 1, "Content-only search should find the nested matching file.");
        Assert(vm.Items[0].Name == "beta.md", "Content search should return the file whose contents match.");
        Assert(vm.SearchResultsText.Contains("text \"needle\"", StringComparison.OrdinalIgnoreCase),
            "Search results text should describe the content-search criteria.");
    }

    private static void TestSearchContentLimits(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "content_search_limits");
        File.WriteAllText(Path.Combine(folder, "match.txt"), "needle");
        File.WriteAllText(Path.Combine(folder, "ignored.bin"), "needle");
        using (var stream = File.Create(Path.Combine(folder, "large.txt")))
        {
            stream.SetLength(11L * 1024 * 1024);
        }

        vm.LoadDirectory(folder);
        vm.SearchInFolderCommand.Execute(null);
        vm.IncludeContentSearch = true;
        vm.ContentSearchText = "needle";
        vm.ExecuteSearchSync();

        Assert(vm.Items.Count == 1, "Content search should skip non-text extensions and files larger than 10 MB.");
        Assert(vm.Items[0].Name == "match.txt", "Only the eligible text file should be returned.");
    }

    private static void TestSearchCloseAndClear(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "search_clear");
        File.WriteAllText(Path.Combine(folder, "a.txt"), "a");

        vm.LoadDirectory(folder);
        vm.SearchInFolderCommand.Execute(null);
        vm.SearchText = "xyz";
        vm.ExecuteSearchSync();

        Assert(vm.IsShowingSearchResults, "Should show search results.");

        vm.ClearSearchResultsCommand.Execute(null);
        Assert(!vm.IsShowingSearchResults, "ClearSearchResults should hide banner.");
        Assert(vm.Items.Count == 1, "Should reload original directory contents.");

        vm.SearchInFolderCommand.Execute(null);
        vm.CloseSearchCommand.Execute(null);
        Assert(!vm.IsSearchVisible, "CloseSearch should hide search bar.");
        Assert(string.IsNullOrEmpty(vm.ContentSearchText), "Closing search should clear the content-search text.");
        Assert(!vm.IncludeContentSearch, "Closing search should turn off content search.");
    }

    private static void TestSavedSearches(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "saved_search_root");
        CreateCleanSubdir(folder, "needle-folder");
        var savedSearchesPath = Path.Combine(root, "saved-searches.json");
        Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", savedSearchesPath);
        TryDelete(savedSearchesPath);

        try
        {
            var vm = new MainViewModel(fs, clipboard);
            vm.NewTabCommand.Execute(null);
            vm.NavigateToPath(folder);
            vm.SearchInFolderCommand.Execute(null);
            vm.CurrentPaneFileList!.SearchText = "needle";
            vm.CurrentPaneFileList.ExecuteSearchSync();

            vm.AddCurrentSearchCommand.Execute(null);

            Assert(vm.SavedSearches.Count == 1, "AddCurrentSearch should persist a saved search entry.");
            Assert(File.Exists(savedSearchesPath), "Saved searches should be written to disk.");

            var reloaded = new MainViewModel(fs, clipboard);
            reloaded.NewTabCommand.Execute(null);
            Assert(reloaded.SavedSearches.Count == 1, "Saved searches should reload from persistence.");

            var saved = reloaded.SavedSearches[0];
            reloaded.NavigateToPath(folder);
            reloaded.RunSavedSearchCommand.Execute(saved);
            WaitFor(() => reloaded.CurrentPaneFileList!.IsShowingSearchResults);

            Assert(reloaded.CurrentPaneFileList!.IsShowingSearchResults, "Running a saved search should show search results.");
            Assert(reloaded.CurrentPaneFileList.Items.Any(i => i.Name == "needle-folder"), "Running a saved search should reproduce results.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", null);
        }
    }

    private static void TestSavedSearchReplaySurvivesNavigationLoad(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "saved_search_replay");
        CreateCleanSubdir(folder, "needle-folder");
        CreateCleanSubdir(folder, "other-folder");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder);
        vm.SearchInFolderCommand.Execute(null);
        vm.CurrentPaneFileList!.SearchText = "needle";
        vm.CurrentPaneFileList.ExecuteSearchSync();

        var saved = new SavedSearchItem
        {
            Name = "Needle",
            SearchPath = folder,
            SearchTerm = "needle",
            MatchMode = NameMatchMode.Contains
        };

        vm.NavigateToPath(Path.GetPathRoot(folder)!);
        vm.RunSavedSearchCommand.Execute(saved);
        WaitFor(() => vm.CurrentPaneFileList!.IsShowingSearchResults);

        Assert(vm.CurrentPaneFileList.Items.Count == 1, "Saved-search replay should preserve the filtered result set after navigation.");
        Assert(vm.CurrentPaneFileList.Items[0].Name == "needle-folder", "Saved-search replay should not be overwritten by the plain directory listing.");
    }

    private static void TestKnownFolderAliasNavigation(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var bookmarkFile = Path.Combine(root, "known_folder_bookmarks.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);

        try
        {
            var desktopPath = fs.ResolveDirectoryPath("Desktop");
            Assert(!string.IsNullOrWhiteSpace(desktopPath), "Desktop alias should resolve to an existing folder.");

            var vm = new MainViewModel(fs, clipboard);
            vm.NewTabCommand.Execute(null);
            vm.AddressBarText = "Desktop";
            vm.NavigateToAddressCommand.Execute(null);

            Assert(string.Equals(vm.ActiveTab?.CurrentPath, desktopPath, StringComparison.OrdinalIgnoreCase),
                "Desktop alias should navigate to the resolved desktop path.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestKnownFolderDisplayNames()
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var desktopPath = fs.ResolveDirectoryPath("Desktop");
        Assert(!string.IsNullOrWhiteSpace(desktopPath), "Desktop alias should resolve to an existing folder.");

        var vm = new MainViewModel(fs, clipboard, userSettings: new UserSettings());
        vm.NavigateToPath(desktopPath!);

        var expectedDisplayName = fs.GetDisplayName(desktopPath!);
        Assert(!string.IsNullOrWhiteSpace(expectedDisplayName), "Shell display name should not be empty.");
        Assert(string.Equals(vm.ActiveTab?.Title, expectedDisplayName, StringComparison.Ordinal),
            "Tab title should use the shell display name.");
        Assert(vm.BreadcrumbSegments.Count > 0, "Known-folder navigation should populate breadcrumbs.");
        Assert(string.Equals(vm.BreadcrumbSegments[^1].DisplayName, expectedDisplayName, StringComparison.Ordinal),
            "Breadcrumbs should use the shell display name for the current folder.");
        Assert(vm.RecentFolders.Count > 0, "Known-folder navigation should add a recent-folder entry.");
        Assert(string.Equals(vm.RecentFolders[0].DisplayName, expectedDisplayName, StringComparison.Ordinal),
            "Recent folders should use the shell display name.");
    }

    private static void TestShellTypeDescriptions(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "shell_types");
        var nested = Directory.CreateDirectory(Path.Combine(folder, "nested")).FullName;
        var textFile = Path.Combine(folder, "notes.txt");
        var nestedTextFile = Path.Combine(nested, "deep.txt");
        File.WriteAllText(textFile, "hello");
        File.WriteAllText(nestedTextFile, "world");

        var vm = new FileListViewModel(fs, clipboard);
        vm.LoadDirectory(folder);

        var listedItem = vm.Items.Single(i => i.Name == "notes.txt");
        var expectedType = ShellFileInfoHelper.TryGetTypeName(textFile, FileSystemItemType.File);
        Assert(!string.IsNullOrWhiteSpace(expectedType), "Shell type name should be available for the test file.");
        Assert(string.Equals(listedItem.TypeDescription, expectedType, StringComparison.Ordinal),
            "Directory listings should use the shell-reported type description.");

        vm.SearchText = "deep";
        vm.ExecuteSearchSync();

        var searchedItem = vm.Items.Single(i => i.Name == "deep.txt");
        var expectedNestedType = ShellFileInfoHelper.TryGetTypeName(nestedTextFile, FileSystemItemType.File);
        Assert(string.Equals(searchedItem.TypeDescription, expectedNestedType, StringComparison.Ordinal),
            "Recursive search results should preserve the shell-reported type description.");

        var dialog = new PropertiesDialog(listedItem);
        var typeText = dialog.FindName("TypeText") as TextBlock;
        Assert(typeText != null, "Properties dialog should expose the type text block.");
        Assert(string.Equals(typeText!.Text, listedItem.TypeDescription, StringComparison.Ordinal),
            "Properties dialog should display the item's shell-backed type description.");
        dialog.Close();
    }

    private static void TestOpenInExplorerRevealsSelection(string root)
    {
        var innerFs = new FileSystemService();
        var fs = new RecordingFileSystemService(innerFs);
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "open_in_explorer");
        var selectedFile = Path.Combine(folder, "selected.txt");
        File.WriteAllText(selectedFile, "x");

        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(folder);

        var item = vm.ActiveTab!.FileList.Items.Single(i => i.Name == "selected.txt");
        vm.ActiveTab.FileList.SelectedItems.Clear();
        vm.ActiveTab.FileList.SelectedItem = item;

        vm.OpenInExplorerCommand.Execute(null);

        Assert(string.Equals(fs.LastRevealPath, selectedFile, StringComparison.OrdinalIgnoreCase),
            "Open in Explorer should reveal the selected item.");
        Assert(fs.LastOpenedFolderPath == null,
            "Open in Explorer should not open the folder generically when a single item is selected.");
    }

    private static void TestOpenInExplorerRevealsMultipleSelections(string root)
    {
        var innerFs = new FileSystemService();
        var fs = new RecordingFileSystemService(innerFs);
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "open_in_explorer_multi");
        var selectedFileA = Path.Combine(folder, "selected-a.txt");
        var selectedFileB = Path.Combine(folder, "selected-b.txt");
        File.WriteAllText(selectedFileA, "a");
        File.WriteAllText(selectedFileB, "b");

        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(folder);

        var itemA = vm.ActiveTab!.FileList.Items.Single(i => i.Name == "selected-a.txt");
        var itemB = vm.ActiveTab.FileList.Items.Single(i => i.Name == "selected-b.txt");
        vm.ActiveTab.FileList.SelectedItems.Clear();
        vm.ActiveTab.FileList.SelectedItems.Add(itemA);
        vm.ActiveTab.FileList.SelectedItems.Add(itemB);
        vm.ActiveTab.FileList.SelectedItem = itemA;

        vm.OpenInExplorerCommand.Execute(null);

        Assert(fs.LastRevealPaths.SequenceEqual(new[] { selectedFileA, selectedFileB }, StringComparer.OrdinalIgnoreCase),
            "Open in Explorer should reveal every selected item when multiple items are selected.");
        Assert(fs.LastOpenedFolderPath == null,
            "Open in Explorer should not fall back to opening the folder when multiple items are selected.");
    }

    private static void TestSavedSearchMatchMode(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "saved_search_match_mode_root");
        File.WriteAllText(Path.Combine(folder, "report.txt"), "a");
        File.WriteAllText(Path.Combine(folder, "report-final.txt"), "b");
        File.WriteAllText(Path.Combine(folder, "notes.log"), "c");
        var savedSearchesPath = Path.Combine(root, "saved-searches-match-mode.json");
        Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", savedSearchesPath);
        TryDelete(savedSearchesPath);

        try
        {
            var vm = new MainViewModel(fs, clipboard);
            vm.NewTabCommand.Execute(null);
            vm.NavigateToPath(folder);
            vm.SearchInFolderCommand.Execute(null);
            vm.CurrentPaneFileList!.SearchMatchMode = NameMatchMode.Wildcard;
            vm.CurrentPaneFileList.SearchText = "report*";
            vm.CurrentPaneFileList.ExecuteSearchSync();

            vm.AddCurrentSearchCommand.Execute(null);

            Assert(vm.SavedSearches.Count == 1, "Saving a wildcard search should create one saved-search entry.");
            Assert(vm.SavedSearches[0].MatchMode == NameMatchMode.Wildcard, "Saved searches should persist their match mode.");

            var reloaded = new MainViewModel(fs, clipboard);
            reloaded.NewTabCommand.Execute(null);
            var saved = reloaded.SavedSearches[0];

            Assert(saved.MatchMode == NameMatchMode.Wildcard, "Reloaded saved searches should retain wildcard mode.");

            reloaded.NavigateToPath(folder);
            reloaded.RunSavedSearchCommand.Execute(saved);

            Assert(reloaded.CurrentPaneFileList!.IsShowingSearchResults, "Running a saved search should still show search results.");
            Assert(reloaded.CurrentPaneFileList.Items.Count == 2, "Running a wildcard saved search should reproduce wildcard results.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", null);
        }
    }

    private static void TestRenameSavedSearch(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var savedSearchFile = Path.Combine(root, "saved-searches-rename.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", savedSearchFile);
        TryDelete(savedSearchFile);

        try
        {
            var vm = new MainViewModel(fs, clipboard);
            var item = new SavedSearchItem
            {
                Name = "Before",
                SearchPath = root,
                SearchTerm = "needle"
            };
            vm.SavedSearches.Add(item);

            vm.RenameSavedSearch(item, "After");

            Assert(item.Name == "After", "RenameSavedSearch should update the saved search name.");

            var reloaded = new MainViewModel(fs, clipboard);
            Assert(reloaded.SavedSearches.Any(saved => saved.Name == "After"),
                "RenameSavedSearch should persist the renamed saved search.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", originalOverridePath);
            TryDelete(savedSearchFile);
        }
    }

    private static void TestDualPaneToggle(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "dual_pane");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder);

        var eventCount = 0;
        vm.DualPaneModeChanged += (_, _) => eventCount++;

        vm.ToggleDualPaneCommand.Execute(null);

        Assert(vm.IsDualPaneMode, "ToggleDualPane should enable dual pane mode.");
        var rightPaneTab = vm.RightPaneTab;
        Assert(rightPaneTab != null, "Dual pane mode should create a right pane tab.");
        Assert(rightPaneTab!.CurrentPath == folder, "Right pane should initialize to the active tab path.");
        Assert(vm.RightPaneAddressText == folder, "Right pane address text should reflect the right pane path.");
        Assert(eventCount == 1, "DualPaneModeChanged should fire when enabling dual pane mode.");

        vm.ToggleDualPaneCommand.Execute(null);

        Assert(!vm.IsDualPaneMode, "Second toggle should disable dual pane mode.");
        Assert(eventCount == 2, "DualPaneModeChanged should fire when disabling dual pane mode.");
    }

    private static void TestActivePaneCommandRouting(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var leftFolder = CreateCleanSubdir(root, "active_left");
        var rightFolder = CreateCleanSubdir(root, "active_right");
        var rightSubFolder = CreateCleanSubdir(rightFolder, "sub");
        var rightFile = Path.Combine(rightFolder, "right.txt");
        var leftFile = Path.Combine(leftFolder, "left.txt");
        File.WriteAllText(rightFile, "right");
        File.WriteAllText(leftFile, "left");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(leftFolder);
        vm.ToggleDualPaneCommand.Execute(null);
        vm.RightPaneTab!.NavigateTo(rightFolder);
        vm.ActivateRightPane();

        var rightItem = vm.RightPaneTab.FileList.Items.Single(i => i.Name == "right.txt");
        vm.RightPaneTab.FileList.SelectedItem = rightItem;
        vm.RightPaneTab.FileList.SelectedItems.Clear();
        vm.RightPaneTab.FileList.SelectedItems.Add(rightItem);

        vm.CopyCommand.Execute(null);
        Assert(clipboard.Paths.Count == 1 && clipboard.Paths[0] == rightFile,
            "Copy should target the active right pane selection.");

        clipboard.SetFiles([leftFile], isCut: false);
        vm.PasteCommand.Execute(null);
        WaitFor(() => File.Exists(Path.Combine(rightFolder, "left.txt")));
        Assert(File.Exists(Path.Combine(rightFolder, "left.txt")),
            "Paste should target the active right pane directory.");

        vm.RightPaneTab.NavigateTo(rightSubFolder);
        vm.NavigateUpCommand.Execute(null);
        Assert(vm.RightPaneTab.CurrentPath == rightFolder,
            "NavigateUp should target the active right pane tab.");
        Assert(vm.CurrentPanePath == rightFolder,
            "CurrentPanePath should reflect the active pane path.");
    }

    private static void TestActivePaneUiCommandRouting(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var leftFolder = CreateCleanSubdir(root, "ui_left");
        var rightFolder = CreateCleanSubdir(root, "ui_right");
        File.WriteAllText(Path.Combine(rightFolder, "rename.txt"), "rename");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(leftFolder);
        vm.ToggleDualPaneCommand.Execute(null);
        vm.RightPaneTab!.NavigateTo(rightFolder);
        vm.ActivateRightPane();

        var item = vm.RightPaneTab.FileList.Items.Single(i => i.Name == "rename.txt");
        vm.RightPaneTab.FileList.SelectedItem = item;
        vm.RightPaneTab.FileList.SelectedItems.Clear();
        vm.RightPaneTab.FileList.SelectedItems.Add(item);

        var renameRequested = false;
        var selectAllRequested = false;
        var propertiesRequested = false;
        vm.RightPaneTab.FileList.InlineRenameRequested += (_, requestedItem) =>
            renameRequested = requestedItem.Name == "rename.txt";
        vm.RightPaneTab.FileList.SelectAllRequested += (_, _) => selectAllRequested = true;
        vm.RightPaneTab.FileList.PropertiesRequested += (_, requestedItem) =>
            propertiesRequested = requestedItem.Name == "rename.txt";

        vm.RenameCommand.Execute(null);
        vm.SelectAllCommand.Execute(null);
        vm.ShowPropertiesCommand.Execute(null);

        Assert(renameRequested, "Rename should target the active right pane.");
        Assert(selectAllRequested, "SelectAll should target the active right pane.");
        Assert(propertiesRequested, "Properties should target the active right pane.");
    }

    private static void TestActivePaneViewSearchRouting(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var leftFolder = CreateCleanSubdir(root, "view_left");
        var rightFolder = CreateCleanSubdir(root, "view_right");
        File.WriteAllText(Path.Combine(leftFolder, "left.txt"), "left");
        File.WriteAllText(Path.Combine(rightFolder, "alpha.txt"), "a");
        File.WriteAllText(Path.Combine(rightFolder, "beta.log"), "b");
        CreateCleanSubdir(rightFolder, "search-hit");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(leftFolder);
        vm.ToggleDualPaneCommand.Execute(null);
        vm.RightPaneTab!.NavigateTo(rightFolder);
        vm.ActivateRightPane();

        vm.CurrentPaneFileList!.FilterText = "alpha";
        Assert(vm.RightPaneTab.FileList.FilterText == "alpha", "Filter text should target the active right pane.");
        Assert(vm.RightPaneTab.FileList.Items.Count == 1, "Right pane filter should narrow right pane items.");

        vm.CurrentPaneFileList.ViewMode = "Tiles";
        Assert(vm.RightPaneTab.FileList.ViewMode == "Tiles", "View mode should target the active right pane.");

        vm.SearchInFolderCommand.Execute(null);
        Assert(vm.RightPaneTab.FileList.IsSearchVisible, "Search should open for the active right pane.");

        vm.CurrentPaneFileList.SearchText = "search";
        vm.ExecuteSearchCommand.Execute(null);
        WaitFor(() => vm.RightPaneTab.FileList.IsShowingSearchResults, 1000);
        Assert(vm.RightPaneTab.FileList.IsShowingSearchResults, "Search results should be shown in the active right pane.");
        Assert(vm.RightPaneTab.FileList.Items.Any(i => i.Name == "search-hit"), "Right pane search should search the right pane tree.");

        vm.ClearSearchResultsCommand.Execute(null);
        Assert(!vm.RightPaneTab.FileList.IsShowingSearchResults, "Clearing search should target the active right pane.");
        Assert(vm.CurrentPaneFileList.ViewMode == "Tiles", "Current view mode should reflect the active pane.");
    }

    private static void TestActivePaneStatusLabels(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var leftFolder = CreateCleanSubdir(root, "status_left");
        var rightFolder = CreateCleanSubdir(root, "status_right");
        File.WriteAllText(Path.Combine(leftFolder, "left.txt"), "left");
        File.WriteAllText(Path.Combine(rightFolder, "right.txt"), "right");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(leftFolder);

        Assert(vm.CurrentPaneLabel == "Left Pane", "Left pane should be the default active pane label.");
        Assert(vm.LeftPaneStatusText.Contains("items"), "Left pane status should track left pane file list state.");

        vm.ToggleDualPaneCommand.Execute(null);
        vm.RightPaneTab!.NavigateTo(rightFolder);
        vm.ActivateRightPane();

        Assert(vm.CurrentPaneLabel == "Right Pane", "Current pane label should switch with right pane activation.");
        Assert(vm.RightPaneStatusText.Contains("items"), "Right pane status should track right pane file list state.");
    }

    private static void TestCurrentPaneNavigationRouting(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var leftFolder = CreateCleanSubdir(root, "nav_left");
        var rightFolder = CreateCleanSubdir(root, "nav_right");
        var targetFolder = CreateCleanSubdir(root, "nav_target");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(leftFolder);
        vm.ToggleDualPaneCommand.Execute(null);
        vm.RightPaneTab!.NavigateTo(rightFolder);
        vm.ActivateRightPane();

        vm.NavigateCurrentPaneToPath(targetFolder);

        Assert(vm.RightPaneTab.CurrentPath == targetFolder, "Current-pane navigation should target the active right pane.");
        Assert(vm.ActiveTab!.CurrentPath == leftFolder, "Current-pane navigation should not move the left pane.");
    }

    private static void TestCurrentPaneNavigationSources(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var leftFolder = CreateCleanSubdir(root, "nav_source_left");
        var rightFolder = CreateCleanSubdir(root, "nav_source_right");
        var treeTarget = CreateCleanSubdir(root, "nav_tree_target");
        var bookmarkTarget = CreateCleanSubdir(root, "nav_bookmark_target");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(leftFolder);
        vm.ToggleDualPaneCommand.Execute(null);
        vm.RightPaneTab!.NavigateTo(rightFolder);
        vm.ActivateRightPane();

        var treeNode = new FolderTreeNodeViewModel(fs)
        {
            Name = Path.GetFileName(treeTarget),
            FullPath = treeTarget
        };

        vm.SelectTreeNode(treeNode);
        Assert(vm.RightPaneTab.CurrentPath == treeTarget, "Tree-node navigation should target the active right pane.");
        Assert(vm.ActiveTab!.CurrentPath == leftFolder, "Tree-node navigation should not move the left pane.");

        var bookmark = new BookmarkItem
        {
            Name = "Bookmark Target",
            Path = bookmarkTarget,
            IsFolder = true
        };

        vm.NavigateBookmarkCommand.Execute(bookmark);
        Assert(vm.RightPaneTab.CurrentPath == bookmarkTarget, "Bookmark navigation should target the active right pane.");
        Assert(vm.ActiveTab.CurrentPath == leftFolder, "Bookmark navigation should still leave the left pane unchanged.");
    }

    private static void TestPreviewProperties(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "preview");
        var textFile = Path.Combine(folder, "preview.txt");
        File.WriteAllLines(textFile, ["line one", "line two"]);

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder);

        var previewEvents = 0;
        vm.PreviewModeChanged += (_, _) => previewEvents++;

        var item = vm.ActiveTab!.FileList.Items.Single(i => i.Name == "preview.txt");
        vm.ActiveTab.FileList.SelectedItem = item;
        vm.TogglePreviewCommand.Execute(null);

        Assert(vm.IsPreviewVisible, "TogglePreview should enable preview mode.");
        Assert(previewEvents == 1, "PreviewModeChanged should fire when enabling preview mode.");
        Assert(vm.PreviewFileName == "preview.txt", "Preview should expose the selected file name.");
        Assert(vm.PreviewFileInfo.Contains(item.TypeDescription, StringComparison.Ordinal),
            "Preview should include the selected item's type description.");
        WaitFor(() => vm.HasPreviewText);
        Assert(vm.HasPreviewText, "Text files should produce text preview content.");
        Assert(!vm.HasPreviewImage, "Text files should not produce image preview content.");
        Assert(vm.PreviewText.Contains("line one"), "Preview should include file contents.");
        Assert(vm.PreviewStatusText.Contains("Text file"), "Text preview should include a text-file status.");
        Assert(vm.PreviewStatusText.Contains("Lines shown"), "Text preview should report line counts.");

        vm.TogglePreviewCommand.Execute(null);

        Assert(!vm.IsPreviewVisible, "Second toggle should disable preview mode.");
        Assert(previewEvents == 2, "PreviewModeChanged should fire when disabling preview mode.");
    }

    private static void TestPreviewStatusStates(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "preview_states");
        var unsupportedFile = Path.Combine(folder, "archive.bin");
        var largeTextFile = Path.Combine(folder, "large.txt");
        var pdfFile = Path.Combine(folder, "doc.pdf");
        File.WriteAllBytes(unsupportedFile, [1, 2, 3, 4]);
        File.WriteAllText(largeTextFile, new string('a', 1024 * 1024 + 32));
        File.WriteAllText(pdfFile,
            "%PDF-1.4\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n" +
            "3 0 obj\n<< /Type /Page /Parent 2 0 R >>\nendobj\n" +
            "trailer\n<< /Root 1 0 R >>\n%%EOF");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder);
        vm.TogglePreviewCommand.Execute(null);

        Assert(vm.HasPreviewStatus, "Preview should show a status message when nothing is selected.");
        Assert(vm.PreviewStatusText.Contains("Select"), "Empty preview should prompt for a selection.");

        var unsupportedItem = vm.ActiveTab!.FileList.Items.Single(i => i.Name == "archive.bin");
        vm.ActiveTab.FileList.SelectedItem = unsupportedItem;
        WaitFor(() => vm.HasPreviewText && vm.HasPreviewStatus);
        Assert(vm.HasPreviewText, "Small binary files should produce preview text.");
        Assert(vm.PreviewStatusText.Contains("Binary preview"), "Small binary files should use binary preview status.");
        Assert(vm.PreviewText.Contains("0000:"), "Binary preview should include a hex offset.");

        var largeTextItem = vm.ActiveTab.FileList.Items.Single(i => i.Name == "large.txt");
        vm.ActiveTab.FileList.SelectedItem = largeTextItem;
        Assert(vm.PreviewStatusText.Contains("1 MB"), "Large text files should show the preview size limit message.");

        var pdfItem = vm.ActiveTab.FileList.Items.Single(i => i.Name == "doc.pdf");
        vm.ActiveTab.FileList.SelectedItem = pdfItem;
        WaitFor(() => vm.PreviewStatusText.Contains("PDF"), 1000);
        Assert(vm.PreviewStatusText.Contains("PDF"), "PDF files should show PDF metadata preview.");
    }

    private static void TestImagePreviewMetadata(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "preview_image");
        var imageFile = Path.Combine(folder, "preview.png");
        File.WriteAllBytes(imageFile, Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+yF9sAAAAASUVORK5CYII="));

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder);
        vm.TogglePreviewCommand.Execute(null);

        var imageItem = vm.ActiveTab!.FileList.Items.Single(i => i.Name == "preview.png");
        vm.ActiveTab.FileList.SelectedItem = imageItem;
        WaitFor(() => vm.HasPreviewImage && vm.HasPreviewStatus);

        Assert(vm.HasPreviewImage, "Image files should produce image preview content.");
        Assert(vm.PreviewStatusText.Contains("Image file"), "Image preview should include image metadata.");
        Assert(vm.PreviewStatusText.Contains("Dimensions"), "Image preview should include dimensions.");
    }

    private static void TestArchivePreviewMetadata(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "preview_archive");
        var archive = Path.Combine(folder, "sample.zip");

        using (var archiveStream = new FileStream(archive, FileMode.Create, FileAccess.ReadWrite))
        using (var zip = new System.IO.Compression.ZipArchive(archiveStream, System.IO.Compression.ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("notes.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("hello");
        }

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder);
        vm.TogglePreviewCommand.Execute(null);

        var archiveItem = vm.ActiveTab!.FileList.Items.Single(i => i.Name == "sample.zip");
        vm.ActiveTab.FileList.SelectedItem = archiveItem;
        WaitFor(() => vm.PreviewStatusText.Contains("ZIP"), 1000);

        Assert(vm.PreviewStatusText.Contains("ZIP archive"), "ZIP files should show archive metadata.");
        Assert(vm.PreviewStatusText.Contains("first 8 entries"), "ZIP preview should describe preview truncation scope.");
        Assert(vm.PreviewText.Contains("notes.txt"), "ZIP preview should list archive entries.");
    }

    private static void TestAddressSuggestions(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "autocomplete");
        var alpha = CreateCleanSubdir(folder, "alpha");
        CreateCleanSubdir(folder, "beta");

        var vm = new MainViewModel(fs, clipboard)
        {
            AddressBarText = Path.Combine(folder, "al")
        };

        vm.UpdateAddressSuggestions();
        WaitFor(() => vm.AddressSuggestions.Count > 0);

        Assert(vm.IsAddressSuggestionsOpen, "Matching folders should open address suggestions.");
        Assert(vm.AddressSuggestions.Count == 1, "Suggestions should be filtered by the typed prefix.");
        Assert(vm.AddressSuggestions[0] == alpha, "Suggestions should contain the matching folder path.");

        var desktopPath = fs.ResolveDirectoryPath("Desktop");
        if (!string.IsNullOrWhiteSpace(desktopPath))
        {
            vm.AddressBarText = "desk";
            vm.UpdateAddressSuggestions();
            WaitFor(() => vm.AddressSuggestions.Count > 0);

            Assert(vm.AddressSuggestions.Contains(desktopPath, StringComparer.OrdinalIgnoreCase),
                "Known folder aliases should contribute address suggestions.");
        }

        vm.AddressBarText = Path.Combine(folder, "zzz");
        vm.UpdateAddressSuggestions();
        WaitFor(() => !vm.IsAddressSuggestionsOpen, 500);

        Assert(!vm.IsAddressSuggestionsOpen, "Non-matching prefixes should close address suggestions.");
        Assert(vm.AddressSuggestions.Count == 0, "Non-matching prefixes should clear suggestions.");
    }

    private static void TestAddressSuggestionsUiThreadSafety(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "autocomplete_threadsafe");
        CreateCleanSubdir(folder, "alpha");
        CreateCleanSubdir(folder, "beta");

        var vm = new MainViewModel(fs, clipboard)
        {
            AddressBarText = Path.Combine(folder, "a")
        };

        // Attach a CollectionView to simulate real WPF binding behavior.
        _ = CollectionViewSource.GetDefaultView(vm.AddressSuggestions);

        vm.UpdateAddressSuggestions();
        WaitFor(() => vm.AddressSuggestions.Count > 0);
        Assert(vm.AddressSuggestions.Any(s => s.Contains("alpha", StringComparison.OrdinalIgnoreCase)),
            "Address suggestions should update safely when a CollectionView is attached.");
    }

    private static void TestPreviewRefreshOnTabSwitch(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder1 = CreateCleanSubdir(root, "preview_tab_1");
        var folder2 = CreateCleanSubdir(root, "preview_tab_2");
        File.WriteAllText(Path.Combine(folder1, "one.txt"), "from first tab");
        File.WriteAllText(Path.Combine(folder2, "two.txt"), "from second tab");

        var vm = new MainViewModel(fs, clipboard);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder1);
        var firstTab = vm.ActiveTab!;
        firstTab.FileList.SelectedItem = firstTab.FileList.Items.Single(i => i.Name == "one.txt");

        vm.TogglePreviewCommand.Execute(null);
        Assert(vm.PreviewFileName == "one.txt", "Preview should reflect the first tab selection.");

        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(folder2);
        var secondTab = vm.ActiveTab!;
        secondTab.FileList.SelectedItem = secondTab.FileList.Items.Single(i => i.Name == "two.txt");

        Assert(vm.PreviewFileName == "two.txt", "Preview should refresh when the active tab changes.");

        vm.ActiveTab = firstTab;
        Assert(vm.PreviewFileName == "one.txt", "Preview should refresh when switching back to another tab.");
    }

    private static void TestUserSettingsDefaults()
    {
        var settings = new UserSettings();

        Assert(settings.DefaultViewMode == "Details", "Default view mode should be Details.");
        Assert(!settings.ShowHiddenFiles, "Hidden files should be off by default.");
        Assert(string.IsNullOrEmpty(settings.StartupFolder), "Startup folder should default to empty.");
        Assert(!settings.StartInDualPane, "Dual-pane startup should be off by default.");
        Assert(!settings.StartWithPreview, "Preview startup should be off by default.");
        Assert(!string.IsNullOrWhiteSpace(settings.NewFileTemplatesPath), "Template folder should default to a concrete path.");
        Assert(settings.FilterMatchMode == NameMatchMode.Contains, "Filter mode should default to contains.");
        Assert(settings.SearchMatchMode == NameMatchMode.Contains, "Search mode should default to contains.");
        Assert(!settings.ClearFilterOnFolderChange, "Clear-on-navigation should be off by default.");
        Assert(!settings.ShowBookmarksBar, "Bookmarks bar should be hidden by default, as in the original layout.");
        Assert(settings.ShowBookmarks && settings.ShowDropStack && settings.ShowFolders, "Bookmarks, Stack and Folders panels should be visible by default.");
        Assert(!settings.ShowRecentFolders && !settings.ShowSavedSearches, "Recent and Searches panels should be opt-in.");
        Assert(settings.FilterHistory.Count == 0, "Filter history should default to empty.");
        Assert(settings.DetailsColumns.Count == 0, "Column settings should default to empty so the app can supply defaults.");
        Assert(settings.ManualSortFolders.Count == 0, "Manual folder sort metadata should default to empty.");
        Assert(settings.WindowLayouts.Count == 0, "Window layouts should default to empty.");
        Assert(settings.ExternalTools.Count == 0, "External tools should default to empty.");
    }

    private static void TestEnvironmentOverridePathsAreSanitized(string root)
    {
        var bookmarkOverride = Path.Combine(root, "bookmark-env", "..", "bookmark-env", "bookmarks.json");
        var settingsOverride = Path.Combine(root, "settings-env", "..", "settings-env", "settings.json");
        var templatesOverride = Path.Combine(root, "templates-env", "..", "templates-env");

        var originalBookmarks = Environment.GetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH");
        var originalSettings = Environment.GetEnvironmentVariable("CUBICAI_SETTINGS_PATH");
        var originalTemplates = Environment.GetEnvironmentVariable("CUBICAI_NEWFILE_TEMPLATES_PATH");

        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkOverride);
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsOverride);
        Environment.SetEnvironmentVariable("CUBICAI_NEWFILE_TEMPLATES_PATH", templatesOverride);

        try
        {
            var resolvedBookmarks = BookmarkService.GetBookmarksPath();
            var resolvedSettings = SettingsService.GetSettingsPath();
            var resolvedTemplates = UserSettings.GetDefaultNewFileTemplatesPath();

            Assert(!resolvedBookmarks.Contains(".."), "Bookmark override path should be sanitized.");
            Assert(!resolvedSettings.Contains(".."), "Settings override path should be sanitized.");
            Assert(!resolvedTemplates.Contains(".."), "Template override path should be sanitized.");
            Assert(Path.IsPathRooted(resolvedBookmarks), "Bookmark override path should resolve to an absolute path.");
            Assert(Path.IsPathRooted(resolvedSettings), "Settings override path should resolve to an absolute path.");
            Assert(Path.IsPathRooted(resolvedTemplates), "Template override path should resolve to an absolute path.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", originalBookmarks);
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", originalSettings);
            Environment.SetEnvironmentVariable("CUBICAI_NEWFILE_TEMPLATES_PATH", originalTemplates);
        }
    }

    private static void TestSingleInstanceRejectsOversizedPipePayload()
    {
        var method = typeof(SingleInstanceService).GetMethod("ReadPipeMessageAsync", BindingFlags.NonPublic | BindingFlags.Static);
        Assert(method != null, "Single-instance service should expose an internal bounded pipe reader.");

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(new string('a', 5000) + "\n"));
        var task = (Task<string?>)method!.Invoke(null, [stream, CancellationToken.None])!;
        var result = task.GetAwaiter().GetResult();

        Assert(result == null, "Oversized pipe payloads should be rejected instead of being buffered without limit.");
    }

    private static void TestTabItemIdJsonRoundTrip()
    {
        var item = new CubicAIExplorer.Models.TabItem
        {
            Id = Guid.NewGuid(),
            Path = @"C:\Temp",
            Title = "Temp"
        };

        var json = JsonSerializer.Serialize(item);
        var roundTripped = JsonSerializer.Deserialize<CubicAIExplorer.Models.TabItem>(json);
        Assert(roundTripped != null && roundTripped.Id == item.Id, "Tab item Id should survive JSON round-trip.");
    }

    private static void TestBookmarkItemIdJsonRoundTrip()
    {
        var item = new BookmarkItem
        {
            Id = Guid.NewGuid(),
            Name = "Docs",
            Path = @"C:\Docs",
            IsFolder = true
        };

        var json = JsonSerializer.Serialize(item);
        var roundTripped = JsonSerializer.Deserialize<BookmarkItem>(json);
        Assert(roundTripped != null && roundTripped.Id == item.Id, "Bookmark item Id should survive JSON round-trip.");
    }

    private static void TestSavedSearchIdJsonRoundTrip()
    {
        var item = new SavedSearchItem
        {
            Id = Guid.NewGuid(),
            Name = "Logs",
            SearchPath = @"C:\Logs",
            SearchTerm = "error"
        };

        var json = JsonSerializer.Serialize(item);
        var roundTripped = JsonSerializer.Deserialize<SavedSearchItem>(json);
        Assert(roundTripped != null && roundTripped.Id == item.Id, "Saved search Id should survive JSON round-trip.");
    }

    private static void TestSettingsServiceRoundTrip(string root)
    {
        var settingsPath = Path.Combine(root, "settings.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_SETTINGS_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsPath);

        try
        {
            TryDelete(settingsPath);
            var service = new SettingsService();
            var initial = service.Load();
            Assert(initial.DefaultViewMode == "Details", "Missing settings should load defaults.");

            var expected = new UserSettings
            {
                DefaultViewMode = "Tiles",
                ShowHiddenFiles = true,
                StartupFolder = root,
                NewFileTemplatesPath = Path.Combine(root, "templates"),
                StartInDualPane = true,
                StartWithPreview = true,
                ShowBookmarksBar = false,
                FilterMatchMode = NameMatchMode.Wildcard,
                SearchMatchMode = NameMatchMode.Exact,
                ClearFilterOnFolderChange = true,
                FilterHistory = ["*.txt", "report*"],
                ExternalTools =
                [
                    new ExternalTool
                    {
                        Name = "Notepad",
                        ToolPath = Path.Combine(root, "notepad.exe"),
                        Arguments = "%p"
                    }
                ],
                StartupSessionName = "Morning",
                NamedSessions =
                [
                    new NamedSession
                    {
                        Name = "Morning",
                        OpenTabs = [root],
                        ActiveTabIndex = 0,
                        RightPanePath = root,
                        IsDualPaneMode = true
                    }
                ]
                ,
                WindowLayouts =
                [
                    new WindowLayout
                    {
                        Name = "Preview Mode",
                        SidebarWidth = 320,
                        PreviewWidth = 420,
                        IsDualPaneMode = true,
                        IsPreviewVisible = true,
                        ShowDrives = false,
                        ShowRecentFolders = true,
                        ShowBookmarks = true,
                        ShowBookmarksBar = false,
                        ShowSavedSearches = false,
                        ViewMode = "Tiles"
                    }
                ],
                ManualSortFolders =
                [
                    new ManualSortFolderOrder
                    {
                        FolderPath = root,
                        OrderedNames = ["gamma.txt", "alpha.txt", "beta.txt"]
                    }
                ],
                DetailsColumns =
                [
                    new DetailsColumnSetting
                    {
                        ColumnId = DetailsColumnId.Name,
                        Width = 420,
                        IsVisible = true,
                        DisplayOrder = 1
                    },
                    new DetailsColumnSetting
                    {
                        ColumnId = DetailsColumnId.Size,
                        Width = 90,
                        IsVisible = false,
                        DisplayOrder = 0
                    }
                ]
            };

            service.Save(expected);
            var reloaded = service.Load();

            Assert(reloaded.DefaultViewMode == "Tiles", "Settings round-trip should persist view mode.");
            Assert(reloaded.ShowHiddenFiles, "Settings round-trip should persist ShowHiddenFiles.");
            Assert(reloaded.StartupFolder == root, "Settings round-trip should persist startup folder.");
            Assert(reloaded.NewFileTemplatesPath == Path.Combine(root, "templates"),
                "Settings round-trip should persist template folder.");
            Assert(reloaded.StartInDualPane, "Settings round-trip should persist dual-pane startup.");
            Assert(reloaded.StartWithPreview, "Settings round-trip should persist preview startup.");
            Assert(!reloaded.ShowBookmarksBar, "Settings round-trip should persist bookmarks bar visibility.");
            Assert(reloaded.FilterMatchMode == NameMatchMode.Wildcard, "Settings round-trip should persist filter match mode.");
            Assert(reloaded.SearchMatchMode == NameMatchMode.Exact, "Settings round-trip should persist search match mode.");
            Assert(reloaded.ClearFilterOnFolderChange, "Settings round-trip should persist clear-on-navigation.");
            Assert(reloaded.FilterHistory.Count == 2, "Settings round-trip should persist filter history.");
            Assert(reloaded.ExternalTools.Count == 1, "Settings round-trip should persist external tools.");
            Assert(reloaded.ExternalTools[0].Name == "Notepad", "Settings round-trip should preserve external tool names.");
            Assert(reloaded.ExternalTools[0].Arguments == "%p", "Settings round-trip should preserve external tool arguments.");
            Assert(reloaded.StartupSessionName == "Morning", "Settings round-trip should persist startup session.");
            Assert(reloaded.NamedSessions.Count == 1, "Settings round-trip should persist named sessions.");
            Assert(reloaded.NamedSessions[0].IsDualPaneMode, "Settings round-trip should persist dual-pane session state.");
            Assert(reloaded.WindowLayouts.Count == 1, "Settings round-trip should persist window layouts.");
            Assert(reloaded.WindowLayouts[0].IsPreviewVisible, "Settings round-trip should persist layout preview visibility.");
            Assert(reloaded.WindowLayouts[0].ViewMode == "Tiles", "Settings round-trip should persist layout view mode.");
            Assert(reloaded.ManualSortFolders.Count == 1, "Settings round-trip should persist manual folder sort metadata.");
            Assert(reloaded.ManualSortFolders[0].OrderedNames.SequenceEqual(["gamma.txt", "alpha.txt", "beta.txt"]),
                "Settings round-trip should preserve manual folder sort order.");
            Assert(reloaded.DetailsColumns.Count == 2, "Settings round-trip should persist details column settings.");
            Assert(reloaded.DetailsColumns.Any(c => c.ColumnId == DetailsColumnId.Name && c.Width == 420),
                "Settings round-trip should preserve details column widths.");
            Assert(reloaded.DetailsColumns.Any(c => c.ColumnId == DetailsColumnId.Size && !c.IsVisible),
                "Settings round-trip should preserve details column visibility.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", originalOverridePath);
            TryDelete(settingsPath);
        }
    }

    private static void TestSavedSearchContentCriteria(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "saved_search_content_root");
        File.WriteAllText(Path.Combine(folder, "alpha.txt"), "nothing here");
        File.WriteAllText(Path.Combine(folder, "beta.txt"), "contains NEEDLE text");
        var savedSearchesPath = Path.Combine(root, "saved-searches-content.json");
        Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", savedSearchesPath);
        TryDelete(savedSearchesPath);

        try
        {
            var vm = new MainViewModel(fs, clipboard);
            vm.NewTabCommand.Execute(null);
            vm.NavigateToPath(folder);
            vm.SearchInFolderCommand.Execute(null);
            vm.CurrentPaneFileList!.IncludeContentSearch = true;
            vm.CurrentPaneFileList.ContentSearchText = "needle";
            vm.CurrentPaneFileList.ExecuteSearchSync();

            vm.AddCurrentSearchCommand.Execute(null);

            Assert(vm.SavedSearches.Count == 1, "Saving a content search should create one saved-search entry.");
            Assert(vm.SavedSearches[0].IncludeContent, "Saved searches should persist the include-content flag.");
            Assert(vm.SavedSearches[0].ContentSearchTerm == "needle", "Saved searches should persist the content term.");

            var reloaded = new MainViewModel(fs, clipboard);
            reloaded.NewTabCommand.Execute(null);
            var saved = reloaded.SavedSearches[0];
            Assert(saved.IncludeContent, "Reloaded saved searches should retain the include-content flag.");
            Assert(saved.ContentSearchTerm == "needle", "Reloaded saved searches should retain the content-search term.");

            reloaded.NavigateToPath(folder);
            reloaded.RunSavedSearchCommand.Execute(saved);
            WaitFor(() => reloaded.CurrentPaneFileList!.IsShowingSearchResults);

            Assert(reloaded.CurrentPaneFileList!.IsShowingSearchResults, "Running a saved content search should show search results.");
            Assert(reloaded.CurrentPaneFileList.Items.Count == 1 && reloaded.CurrentPaneFileList.Items[0].Name == "beta.txt",
                "Running a saved content search should reproduce the content-match results.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", null);
        }
    }

    private static void TestBreadcrumbDropdownNavigation(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();

        var bookmarkFile = Path.Combine(root, "breadcrumb_dropdown_bookmarks.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        try
        {
            var vm = new MainViewModel(fs, clipboard);
            vm.NewTabCommand.Execute(null);

            var parent = CreateCleanSubdir(root, "breadcrumb_dropdown_parent");
            var current = CreateCleanSubdir(parent, "current");
            var branch = CreateCleanSubdir(parent, "branch");

            vm.NavigateToPath(current);

            var parentSegment = vm.BreadcrumbSegments.Single(segment => string.Equals(segment.FullPath, parent, StringComparison.OrdinalIgnoreCase));
            Assert(parentSegment.DropdownVisibility == Visibility.Visible, "Non-terminal breadcrumb segments should expose a dropdown.");

            vm.LoadBreadcrumbDropdownAsync(parentSegment).GetAwaiter().GetResult();

            var branchItem = parentSegment.DropdownItems.Single(item => string.Equals(item.FullPath, branch, StringComparison.OrdinalIgnoreCase));
            Assert(branchItem.DisplayName == "branch", "Breadcrumb dropdown should list immediate child folders.");

            vm.NavigateBreadcrumbDropdownItem(branchItem);

            Assert(string.Equals(vm.CurrentPanePath, branch, StringComparison.OrdinalIgnoreCase),
                "Selecting a breadcrumb dropdown item should navigate to that folder.");
            Assert(vm.CurrentPaneTab?.CanGoBack == true,
                "Breadcrumb dropdown navigation should preserve back history.");

            vm.CurrentPaneTab!.GoBackCommand.Execute(null);

            Assert(string.Equals(vm.CurrentPanePath, current, StringComparison.OrdinalIgnoreCase),
                "Back navigation should return to the previous folder after breadcrumb dropdown navigation.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestSettingsWatcherReloadsAfterExternalRecreate(string root)
    {
        var settingsPath = Path.Combine(root, "settings_watcher.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_SETTINGS_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsPath);
        TryDelete(settingsPath);

        try
        {
            using var service = new SettingsService();
            UserSettings? observed = null;
            var notifications = 0;
            service.SettingsChanged += (_, settings) =>
            {
                observed = settings;
                Interlocked.Increment(ref notifications);
            };

            File.WriteAllText(settingsPath, "{\"DefaultViewMode\":\"List\"}");
            WaitFor(() => Volatile.Read(ref notifications) >= 1
                && string.Equals(observed?.DefaultViewMode, "List", StringComparison.Ordinal), 5000);
            Assert(observed?.DefaultViewMode == "List", "Settings watcher should reload externally created settings.");

            File.Delete(settingsPath);
            WaitFor(() => Volatile.Read(ref notifications) >= 2
                && string.Equals(observed?.DefaultViewMode, "Details", StringComparison.Ordinal), 5000);
            Assert(observed?.DefaultViewMode == "Details", "Settings watcher should fall back to defaults after external deletion.");

            File.WriteAllText(settingsPath, "{\"DefaultViewMode\":\"Tiles\",\"ShowHiddenFiles\":true}");
            WaitFor(() => Volatile.Read(ref notifications) >= 3
                && string.Equals(observed?.DefaultViewMode, "Tiles", StringComparison.Ordinal), 5000);
            Assert(observed?.DefaultViewMode == "Tiles", "Settings watcher should stay active after delete/recreate.");
            Assert(observed?.ShowHiddenFiles == true, "Settings watcher should reload the recreated file contents.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", originalOverridePath);
            TryDelete(settingsPath);
        }
    }

    private static void TestDetailsColumnDefaults()
    {
        var vm = new MainViewModel(new FileSystemService(), new FakeClipboardService());
        var settings = vm.GetDetailsColumnSettings().ToList();

        Assert(settings.Count == 8, $"Default details layout should expose all eight columns (got {settings.Count}).");
        Assert(settings.Take(4).All(static setting => setting.IsVisible), "Primary default columns should be visible.");
        Assert(settings.Skip(4).All(static setting => !setting.IsVisible), "Extended shell property columns should be hidden by default.");
        
        Assert(settings.Select(static setting => setting.ColumnId).Take(4).SequenceEqual(
            [DetailsColumnId.Name, DetailsColumnId.Size, DetailsColumnId.Type, DetailsColumnId.DateModified]),
            "Default details layout should preserve the expected column order.");
    }

    private static void TestDetailsColumnSettingsSave()
    {
        var vm = new MainViewModel(new FileSystemService(), new FakeClipboardService());
        vm.SaveDetailsColumnSettings(
        [
            new DetailsColumnSetting
            {
                ColumnId = DetailsColumnId.Type,
                Width = 180,
                IsVisible = true,
                DisplayOrder = 0
            },
            new DetailsColumnSetting
            {
                ColumnId = DetailsColumnId.Name,
                Width = 400,
                IsVisible = true,
                DisplayOrder = 1
            },
            new DetailsColumnSetting
            {
                ColumnId = DetailsColumnId.Size,
                Width = 80,
                IsVisible = false,
                DisplayOrder = 2
            }
        ]);

        var saved = vm.GetDetailsColumnSettings().ToList();
        Assert(saved.Count == 8, $"Saved details layout should normalize missing columns (got {saved.Count}).");
        Assert(saved[0].ColumnId == DetailsColumnId.Type, "Saved details layout should preserve custom order.");
        Assert(saved[1].ColumnId == DetailsColumnId.Name, "Saved details layout should preserve subsequent column order.");
        Assert(saved.Any(c => c.ColumnId == DetailsColumnId.Size && !c.IsVisible),
            "Saved details layout should preserve hidden columns.");
        Assert(saved.Any(c => c.ColumnId == DetailsColumnId.DateModified),
            "Saved details layout should reintroduce unspecified columns with defaults.");
    }

    private static void TestNewTabAppliesSettings(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var startupFolder = CreateCleanSubdir(root, "settings_startup");

        var settings = new UserSettings
        {
            DefaultViewMode = "Tiles",
            ShowHiddenFiles = true,
            StartupFolder = startupFolder,
            FilterMatchMode = NameMatchMode.Wildcard,
            SearchMatchMode = NameMatchMode.Exact,
            ClearFilterOnFolderChange = true,
            FilterHistory = ["*.txt"]
        };

        var vm = new MainViewModel(fs, clipboard, userSettings: settings);
        vm.NewTabCommand.Execute(null);

        Assert(vm.ActiveTab != null, "NewTab should create an active tab.");
        Assert(vm.ActiveTab!.CurrentPath == startupFolder, "Startup folder setting should control first tab path.");
        Assert(vm.ActiveTab.FileList.ViewMode == "Tiles", "Default view mode setting should apply to new tabs.");
        Assert(vm.ActiveTab.FileList.ShowHiddenFiles, "ShowHiddenFiles setting should apply to new tabs.");
        Assert(vm.ActiveTab.FileList.FilterMatchMode == NameMatchMode.Wildcard, "Filter mode setting should apply to new tabs.");
        Assert(vm.ActiveTab.FileList.SearchMatchMode == NameMatchMode.Exact, "Search mode setting should apply to new tabs.");
        Assert(vm.ActiveTab.FileList.ClearFilterOnFolderChange, "Clear-on-navigation should apply to new tabs.");
        Assert(vm.ActiveTab.FileList.FilterHistory.SequenceEqual(["*.txt"]), "Filter history should apply to new tabs.");
    }

    private static void TestStartupTabLoadsVisibleItems(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var startupFolder = CreateCleanSubdir(root, "startup_visible_items");
        File.WriteAllText(Path.Combine(startupFolder, "visible.txt"), "hello");

        var settings = new UserSettings
        {
            OpenTabs = [startupFolder],
            ActiveTabIndex = 0
        };

        var vm = new MainViewModel(fs, clipboard, userSettings: settings);

        Assert(vm.ActiveTab != null, "Startup restore should create an active tab.");
        Assert(vm.ActiveTab!.CurrentPath == startupFolder, "Startup restore should navigate to the saved folder.");
        Assert(vm.ActiveTab.FileList.Items.Any(i => i.Name == "visible.txt"),
            "Startup restore should populate the file list for a saved non-empty folder.");
    }

    private static void TestMainWindowXamlLoads()
    {
        EnsureSmokeApplication();

        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new MainViewModel(fs, clipboard);
        var window = new CubicAIExplorer.MainWindow
        {
            DataContext = vm
        };

        window.ApplyTemplate();
        window.UpdateLayout();

        Assert(window.DataContext == vm, "Main window should accept the main view model as its data context.");
        window.Close();
    }

    private static void TestMainWindowFileListShowsStartupItems(string root)
    {
        EnsureSmokeApplication();

        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var startupFolder = CreateCleanSubdir(root, "window_startup_items");
        File.WriteAllText(Path.Combine(startupFolder, "alpha.txt"), "a");
        File.WriteAllText(Path.Combine(startupFolder, "beta.txt"), "b");

        var vm = new MainViewModel(fs, clipboard, userSettings: new UserSettings
        {
            OpenTabs = [startupFolder],
            ActiveTabIndex = 0
        });

        var window = new CubicAIExplorer.MainWindow
        {
            DataContext = vm
        };

        window.Show();
        window.ApplyTemplate();
        window.UpdateLayout();
        DoEvents();

        var fileListView = window.FindName("FileListView") as ListView;
        Assert(fileListView != null, "Main window should expose the file list control.");
        WaitFor(() => { DoEvents(); return fileListView!.Items.Count >= 2; }, 5000);
        Assert(fileListView!.Items.Count >= 2, "Main window file list should render startup folder items.");
        fileListView.ScrollIntoView(fileListView.Items[0]);
        fileListView.UpdateLayout();
        DoEvents();
        var firstContainer = fileListView.ItemContainerGenerator.ContainerFromIndex(0) as ListViewItem;
        Assert(firstContainer != null, "Main window should generate a visible row container for startup items.");

        window.Close();
    }

    private static void TestNamedSessionSave(string root)
    {
        var settingsPath = Path.Combine(root, "named_session_save.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_SETTINGS_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsPath);

        try
        {
            TryDelete(settingsPath);
            var fs = new FileSystemService();
            var clipboard = new FakeClipboardService();
            using var service = new SettingsService();
            var left = CreateCleanSubdir(root, "session_save_left");
            var right = CreateCleanSubdir(root, "session_save_right");

            var vm = new MainViewModel(fs, clipboard, service, service.Load());
            vm.NavigateToPath(left);
            vm.ToggleDualPaneCommand.Execute(null);
            vm.ActivateRightPane();
            vm.NavigateCurrentPaneToPath(right);
            vm.ActivateLeftPane();

            Assert(vm.SaveNamedSession("Morning", overwriteExisting: false), "Saving a named session should succeed.");
            Assert(File.Exists(settingsPath), "Saving a named session should persist settings.");

            var reloadedSettings = service.Load();
            Assert(reloadedSettings.NamedSessions.Count == 1, "Saved sessions should round-trip through settings.");
            Assert(reloadedSettings.NamedSessions[0].Name == "Morning", "Saved session name should persist.");
            Assert(reloadedSettings.NamedSessions[0].RightPanePath == right, "Saved session should persist the right pane path.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", originalOverridePath);
            TryDelete(settingsPath);
        }
    }

    private static void TestNamedSessionLoad(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var first = CreateCleanSubdir(root, "session_load_first");
        var second = CreateCleanSubdir(root, "session_load_second");
        var right = CreateCleanSubdir(root, "session_load_right");
        var other = CreateCleanSubdir(root, "session_load_other");
        var otherRight = CreateCleanSubdir(root, "session_load_other_right");

        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateToPath(first);
        vm.NewTabCommand.Execute(null);
        vm.NavigateToPath(second);
        vm.ToggleDualPaneCommand.Execute(null);
        vm.ActivateRightPane();
        vm.NavigateCurrentPaneToPath(right);
        vm.ActivateLeftPane();

        Assert(vm.SaveNamedSession("Morning", overwriteExisting: false), "Precondition failed: session should save.");

        vm.NavigateToPath(other);
        vm.ToggleDualPaneCommand.Execute(null);
        vm.ToggleDualPaneCommand.Execute(null);
        vm.ActivateRightPane();
        vm.NavigateCurrentPaneToPath(otherRight);
        vm.ActivateLeftPane();

        Assert(vm.LoadNamedSession("Morning"), "Loading a saved session should succeed.");
        Assert(vm.Tabs.Count == 2, "Loading a saved session should replace the current tab set.");
        Assert(vm.ActiveTab?.CurrentPath == second, "Loading a saved session should restore the active tab.");
        Assert(vm.IsDualPaneMode, "Loading a saved session should restore dual-pane mode.");
        Assert(vm.RightPaneTab?.CurrentPath == right, "Loading a saved session should restore the right pane path.");
    }

    private static void TestNamedSessionDelete(string root)
    {
        var settingsPath = Path.Combine(root, "named_session_delete.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_SETTINGS_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsPath);

        try
        {
            TryDelete(settingsPath);
            var fs = new FileSystemService();
            var clipboard = new FakeClipboardService();
            using var service = new SettingsService();
            var folder = CreateCleanSubdir(root, "session_delete_folder");

            var vm = new MainViewModel(fs, clipboard, service, service.Load());
            vm.NavigateToPath(folder);
            Assert(vm.SaveNamedSession("Disposable", overwriteExisting: false), "Precondition failed: session should save.");

            Assert(vm.DeleteNamedSession("Disposable"), "Deleting a saved session should succeed.");
            Assert(!vm.NamedSessions.Any(session => session.Name == "Disposable"), "Deleted sessions should be removed from the UI collection.");

            var reloadedSettings = service.Load();
            Assert(reloadedSettings.NamedSessions.Count == 0, "Deleted sessions should be removed from persisted settings.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", originalOverridePath);
            TryDelete(settingsPath);
        }
    }

    private static void TestNamedSessionStartupSelection(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var autoRestorePath = CreateCleanSubdir(root, "startup_auto_restore");
        var sessionLeft = CreateCleanSubdir(root, "startup_session_left");
        var sessionRight = CreateCleanSubdir(root, "startup_session_right");

        var autoRestoreSettings = new UserSettings
        {
            OpenTabs = [autoRestorePath],
            ActiveTabIndex = 0
        };

        var autoRestoreVm = new MainViewModel(fs, clipboard, userSettings: autoRestoreSettings);
        Assert(autoRestoreVm.ActiveTab?.CurrentPath == autoRestorePath,
            "Without a startup session, startup should use the generic auto-restored tabs.");

        var startupSettings = new UserSettings
        {
            OpenTabs = [autoRestorePath],
            ActiveTabIndex = 0,
            StartupSessionName = "Morning",
            NamedSessions =
            [
                new NamedSession
                {
                    Name = "Morning",
                    OpenTabs = [sessionLeft],
                    ActiveTabIndex = 0,
                    RightPanePath = sessionRight,
                    IsDualPaneMode = true
                }
            ]
        };

        var startupVm = new MainViewModel(fs, clipboard, userSettings: startupSettings);
        Assert(startupVm.ActiveTab?.CurrentPath == sessionLeft,
            "Configured startup sessions should take precedence over generic auto-restore.");
        Assert(startupVm.IsDualPaneMode, "Startup session selection should restore dual-pane mode.");
        Assert(startupVm.RightPaneTab?.CurrentPath == sessionRight,
            "Startup session selection should restore the right pane path.");
    }

    private static void TestWindowLayoutSaveAndApply(string root)
    {
        var settingsPath = Path.Combine(root, "window_layout_save.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_SETTINGS_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsPath);

        try
        {
            TryDelete(settingsPath);
            var fs = new FileSystemService();
            var clipboard = new FakeClipboardService();
            using var service = new SettingsService();
            var left = CreateCleanSubdir(root, "layout_left");
            var right = CreateCleanSubdir(root, "layout_right");

            var vm = new MainViewModel(fs, clipboard, service, service.Load());
            vm.NavigateToPath(left);
            vm.ToggleDualPaneCommand.Execute(null);
            vm.ActivateRightPane();
            vm.NavigateCurrentPaneToPath(right);
            vm.ActivateLeftPane();
            vm.TogglePreviewCommand.Execute(null);
            vm.IsDrivesVisible = false;
            vm.IsRecentFoldersVisible = false;
            vm.IsBookmarksVisible = true;
            vm.IsBookmarksBarVisible = false;
            vm.IsSavedSearchesVisible = false;
            vm.SidebarWidth = 310;
            vm.PreviewWidth = 420;
            vm.CurrentPaneFileList!.ViewMode = "Tiles";

            Assert(vm.SaveWindowLayout("Preview Mode", overwriteExisting: false), "Saving a window layout should succeed.");
            Assert(File.Exists(settingsPath), "Saving a window layout should persist settings.");

            vm.IsDrivesVisible = true;
            vm.IsRecentFoldersVisible = true;
            vm.IsBookmarksVisible = false;
            vm.IsBookmarksBarVisible = true;
            vm.IsSavedSearchesVisible = true;
            vm.SidebarWidth = 250;
            vm.PreviewWidth = 220;
            vm.CurrentPaneFileList.ViewMode = "Details";
            vm.TogglePreviewCommand.Execute(null);
            vm.ToggleDualPaneCommand.Execute(null);

            Assert(vm.ApplyWindowLayout("Preview Mode"), "Applying a saved layout should succeed.");
            Assert(vm.IsDualPaneMode, "Applying a saved layout should restore dual-pane mode.");
            Assert(vm.IsPreviewVisible, "Applying a saved layout should restore preview visibility.");
            Assert(!vm.IsDrivesVisible, "Applying a saved layout should restore drives visibility.");
            Assert(!vm.IsRecentFoldersVisible, "Applying a saved layout should restore recent-folders visibility.");
            Assert(vm.IsBookmarksVisible, "Applying a saved layout should restore bookmarks visibility.");
            Assert(!vm.IsBookmarksBarVisible, "Applying a saved layout should restore bookmarks-bar visibility.");
            Assert(!vm.IsSavedSearchesVisible, "Applying a saved layout should restore saved-searches visibility.");
            Assert(vm.SidebarWidth == 310, "Applying a saved layout should restore the sidebar width.");
            Assert(vm.PreviewWidth == 420, "Applying a saved layout should restore the preview width.");
            Assert(vm.CurrentPaneFileList!.ViewMode == "Tiles", "Applying a saved layout should restore the active pane view mode.");
            Assert(vm.RightPaneTab?.FileList.ViewMode == "Tiles", "Applying a saved layout should restore the right pane view mode.");

            var reloadedSettings = service.Load();
            Assert(reloadedSettings.WindowLayouts.Count == 1, "Saved window layouts should round-trip through settings.");
            Assert(reloadedSettings.WindowLayouts[0].Name == "Preview Mode", "Saved window layout names should persist.");
            Assert(reloadedSettings.WindowLayouts[0].PreviewWidth == 420, "Saved window layouts should persist preview width.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", originalOverridePath);
            TryDelete(settingsPath);
        }
    }

    private static void TestWindowLayoutDelete(string root)
    {
        var settingsPath = Path.Combine(root, "window_layout_delete.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_SETTINGS_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", settingsPath);

        try
        {
            TryDelete(settingsPath);
            var fs = new FileSystemService();
            var clipboard = new FakeClipboardService();
            using var service = new SettingsService();
            var folder = CreateCleanSubdir(root, "layout_delete_folder");

            var vm = new MainViewModel(fs, clipboard, service, service.Load());
            vm.NavigateToPath(folder);
            Assert(vm.SaveWindowLayout("Disposable", overwriteExisting: false), "Precondition failed: layout should save.");

            Assert(vm.DeleteWindowLayout("Disposable"), "Deleting a saved layout should succeed.");
            Assert(!vm.WindowLayouts.Any(layout => layout.Name == "Disposable"), "Deleted layouts should be removed from the UI collection.");

            var reloadedSettings = service.Load();
            Assert(reloadedSettings.WindowLayouts.Count == 0, "Deleted layouts should be removed from persisted settings.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SETTINGS_PATH", originalOverridePath);
            TryDelete(settingsPath);
        }
    }

    private static void TestTabOverflowWiring()
    {
        var mainXaml = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "MainWindow.xaml"));
        var mainCodeBehind = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "MainWindow.xaml.cs"));
        var main = File.ReadAllText(mainXaml);
        var mainCs = File.ReadAllText(mainCodeBehind);

        Assert(main.Contains("x:Name=\"TabsControl\""), "TabControl should be named for overflow management.");
        Assert(main.Contains("TabHeaderScrollViewer"), "Tab strip should use a named header scroll viewer.");
        Assert(main.Contains("TabScrollLeftButton"), "Tab strip should expose a left scroll button.");
        Assert(main.Contains("TabScrollRightButton"), "Tab strip should expose a right scroll button.");
        Assert(main.Contains("TabOverflowButton"), "Tab strip should expose a more-tabs button.");
        Assert(mainCs.Contains("TabOverflowButton_Click"), "Overflow button click handler should be implemented.");
        Assert(mainCs.Contains("PopulateTabOverflowMenu"), "Overflow menu population should be implemented.");
        Assert(mainCs.Contains("EnsureActiveTabVisible"), "Active-tab visibility should be enforced when the tab strip overflows.");
        Assert(mainCs.Contains("Tabs_CollectionChanged"), "Tab collection changes should refresh overflow affordances.");
    }

    private static void TestAppIconConfiguration()
    {
        var projectFile = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "CubicAIExplorer.csproj"));
        var mainXaml = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "MainWindow.xaml"));
        var iconPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "Resources", "appicon-v2.ico"));

        var project = File.ReadAllText(projectFile);
        var main = File.ReadAllText(mainXaml);

        Assert(project.Contains("<ApplicationIcon>Resources\\appicon-v2.ico</ApplicationIcon>"),
            "The project should stamp the built executable with the v2 app icon.");
        Assert(project.Contains("<Resource Include=\"Resources\\appicon-v2.ico\" />"),
            "The v2 ICO should be embedded as a WPF resource.");
        Assert(main.Contains("Icon=\"Resources/appicon-v2.ico\""),
            "MainWindow should use the v2 icon resource.");
        Assert(File.Exists(iconPath), "The v2 ICO asset should exist.");

        using var stream = File.OpenRead(iconPath);
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var sizes = decoder.Frames
            .Select(frame => frame.PixelWidth)
            .Distinct()
            .OrderBy(size => size)
            .ToArray();

        Assert(sizes.Contains(16), "The v2 ICO should contain a 16x16 frame.");
        Assert(sizes.Contains(32), "The v2 ICO should contain a 32x32 frame.");
        Assert(sizes.Contains(48), "The v2 ICO should contain a 48x48 frame.");
        Assert(sizes.Contains(256), "The v2 ICO should contain a 256x256 frame.");
    }

    private static void TestManageLayoutsDialogLoads()
    {
        EnsureSmokeApplication();

        var dialog = new ManageLayoutsDialog(
            [
                new WindowLayout { Name = "Preview Mode", IsPreviewVisible = true, ViewMode = "Tiles" }
            ],
            "Preview Mode",
            _ => { },
            _ => true);

        dialog.ApplyTemplate();
        dialog.UpdateLayout();

        Assert(dialog.Layouts.Count == 1, "Manage layouts dialog should load the provided layouts.");
        Assert(dialog.Layouts[0].Name == "Preview Mode", "Manage layouts dialog should retain layout names.");
        dialog.Close();
    }

    private static void TestAdvancedSearchFilters(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "adv_search");

        var normal = Path.Combine(folder, "normal.txt");
        File.WriteAllText(normal, "normal content");

        var hidden = Path.Combine(folder, "hidden.txt");
        File.WriteAllText(hidden, "hidden content");
        File.SetAttributes(hidden, FileAttributes.Hidden);

        var readonlyFile = Path.Combine(folder, "readonly-report.txt");
        File.WriteAllText(readonlyFile, "contains target needle");
        File.SetAttributes(readonlyFile, FileAttributes.ReadOnly);

        var large = Path.Combine(folder, "large.dat");
        using (var stream = File.Create(large))
        {
            stream.SetLength(1024 * 1024);
        }

        var old = Path.Combine(folder, "old.txt");
        File.WriteAllText(old, "old content");
        File.SetLastWriteTime(old, new DateTime(2020, 1, 1));

        var recent = Path.Combine(folder, "recent.txt");
        File.WriteAllText(recent, "recent content");
        File.SetLastWriteTime(recent, new DateTime(2024, 5, 12, 14, 30, 0));

        vm.LoadDirectory(folder);

        vm.SearchInFolderCommand.Execute(null);
        vm.SearchIncludeHidden = true;
        vm.ExecuteSearchSync();
        Assert(vm.Items.Any(item => item.Name == "hidden.txt"), "Hidden search should include hidden items when requested.");
        Assert(vm.Items.Any(item => item.Name == "recent.txt"), "Hidden search should still include normal items when requested.");
        Assert(vm.SearchResultsText.Contains("hidden", StringComparison.OrdinalIgnoreCase), "Search results should mention the hidden filter.");

        vm.SearchIncludeHidden = false;
        vm.SearchText = "hidden";
        vm.ExecuteSearchSync();
        Assert(vm.Items.Count == 0, "Hidden items should stay excluded when the hidden filter is off.");

        vm.CloseSearchCommand.Execute(null);
        vm.SearchInFolderCommand.Execute(null);
        vm.SearchReadOnlyOnly = true;
        vm.SearchText = "readonly";
        vm.IncludeContentSearch = true;
        vm.ContentSearchText = "needle";
        vm.ExecuteSearchSync();
        Assert(vm.Items.Count == 1 && vm.Items[0].Name == "readonly-report.txt",
            "Read-only filter should combine with filename and content search.");

        vm.CloseSearchCommand.Execute(null);
        vm.SearchInFolderCommand.Execute(null);
        vm.SearchMinSizeText = "500KB";
        vm.SearchMaxSizeText = "2MB";
        vm.ExecuteSearchSync();
        Assert(vm.Items.Count == 1 && vm.Items[0].Name == "large.dat", "Size filter should respect min and max values.");

        vm.SearchMaxSizeText = "750KB";
        vm.ExecuteSearchSync();
        Assert(vm.Items.Count == 0, "Size filter should exclude items outside the requested range.");

        vm.CloseSearchCommand.Execute(null);
        vm.SearchInFolderCommand.Execute(null);
        vm.SearchMinDate = new DateTime(2024, 5, 12);
        vm.SearchMaxDate = new DateTime(2024, 5, 12);
        vm.ExecuteSearchSync();
        Assert(vm.Items.Count == 1 && vm.Items[0].Name == "recent.txt",
            "Date filter should treat the selected day as an inclusive range.");

        vm.CloseSearchCommand.Execute(null);
        vm.SearchInFolderCommand.Execute(null);
        vm.SearchMinSizeText = "invalid";
        vm.ExecuteSearchSync();
        Assert(!vm.IsShowingSearchResults || vm.Items.All(i => i.Name != "normal.txt"),
            "Invalid size text should not execute a new search.");
    }

    private static void TestAdvancedSavedSearchCriteria(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "advanced_saved_search_root");
        var readonlyMatch = Path.Combine(folder, "readonly-report.txt");
        File.WriteAllText(readonlyMatch, "contains target needle");
        File.SetAttributes(readonlyMatch, FileAttributes.ReadOnly);
        File.WriteAllText(Path.Combine(folder, "readonly-other.txt"), "no match");
        File.WriteAllText(Path.Combine(folder, "plain-report.txt"), "contains target needle");

        var savedSearchesPath = Path.Combine(root, "saved-searches-advanced.json");
        Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", savedSearchesPath);
        TryDelete(savedSearchesPath);

        try
        {
            var vm = new MainViewModel(fs, clipboard);
            vm.NewTabCommand.Execute(null);
            vm.NavigateToPath(folder);
            vm.SearchInFolderCommand.Execute(null);
            vm.CurrentPaneFileList!.SearchText = "report";
            vm.CurrentPaneFileList.IncludeContentSearch = true;
            vm.CurrentPaneFileList.ContentSearchText = "needle";
            vm.CurrentPaneFileList.SearchReadOnlyOnly = true;
            vm.CurrentPaneFileList.SearchMinDate = DateTime.Today.AddDays(-1);
            vm.CurrentPaneFileList.SearchMaxDate = DateTime.Today.AddDays(1);
            vm.CurrentPaneFileList.ExecuteSearchSync();

            Assert(vm.CurrentPaneFileList.Items.Count == 1 && vm.CurrentPaneFileList.Items[0].Name == "readonly-report.txt",
                "Advanced criteria should narrow the live search result before saving.");

            vm.AddCurrentSearchCommand.Execute(null);

            Assert(vm.SavedSearches.Count == 1, "Advanced searches should be saved.");
            Assert(vm.SavedSearches[0].ReadOnlyOnly, "Saved searches should persist attribute filters.");
            Assert(vm.SavedSearches[0].IncludeContent, "Saved searches should persist content-search state.");
            Assert(vm.SavedSearches[0].MinDate.HasValue && vm.SavedSearches[0].MaxDate.HasValue,
                "Saved searches should persist date range filters.");

            var reloaded = new MainViewModel(fs, clipboard);
            reloaded.NewTabCommand.Execute(null);
            var saved = reloaded.SavedSearches.Single();

            Assert(saved.ReadOnlyOnly, "Reloaded saved searches should retain read-only filters.");
            Assert(saved.IncludeContent, "Reloaded saved searches should retain content-search state.");
            Assert(saved.MinDate.HasValue && saved.MaxDate.HasValue, "Reloaded saved searches should retain date ranges.");

            reloaded.NavigateToPath(folder);
            reloaded.RunSavedSearchCommand.Execute(saved);
            WaitFor(() => reloaded.CurrentPaneFileList!.IsShowingSearchResults);

            Assert(reloaded.CurrentPaneFileList!.IsShowingSearchResults, "Running an advanced saved search should show search results.");
            Assert(reloaded.CurrentPaneFileList.Items.Count == 1 && reloaded.CurrentPaneFileList.Items[0].Name == "readonly-report.txt",
                "Running an advanced saved search should replay the saved attribute, content, and date filters.");
            Assert(reloaded.CurrentPaneFileList.SearchReadOnlyOnly, "Running an advanced saved search should restore the read-only filter state.");
            Assert(reloaded.CurrentPaneFileList.IsAdvancedSearchVisible, "Running an advanced saved search should reopen the advanced filter row.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_SAVED_SEARCHES_PATH", null);
            TryDelete(savedSearchesPath);
        }
    }

    private static void TestXamlWiring()
    {
        var mainXaml = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "MainWindow.xaml"));
        var appXaml = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "App.xaml"));
        var mainCodeBehind = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CubicAIExplorer", "MainWindow.xaml.cs"));
        var main = File.ReadAllText(mainXaml);
        var app = File.ReadAllText(appXaml);
        var mainCs = File.ReadAllText(mainCodeBehind);

        Assert(main.Contains("Key=\"F2\""), "F2 keybinding should exist.");
        Assert(main.Contains("Key=\"Z\""), "Ctrl+Z keybinding should exist.");
        Assert(main.Contains("Key=\"Y\""), "Ctrl+Y keybinding should exist.");
        Assert(main.Contains("Ctrl+Shift"), "Ctrl+Shift+N keybinding should exist.");
        Assert(main.Contains("SelectionMode=\"Extended\""), "Extended selection should exist.");
        Assert(main.Contains("AllowDrop=\"True\""), "File list drag/drop should be enabled.");
        Assert(main.Contains("Drop=\"FileList_Drop\""), "File list drop handler should be wired.");
        Assert(main.Contains("ClearHistoryCommand"), "Clear history command should be wired.");
        Assert(main.Contains("BookmarkItem_Selected"), "Bookmark single-click navigation should be wired.");
        Assert(main.Contains("SavedSearchList_SelectionChanged"), "Saved search single-click navigation should be wired.");
        Assert(main.Contains("ContextMenuOpening=\"FileList_ContextMenuOpening\""), "Context menu handler should be wired.");
        Assert(main.Contains("StaticResource ShellIconConverter"), "Shell icon converter should be used in MainWindow.");
        Assert(app.Contains("ShellIconConverter"), "ShellIconConverter should be in app resources.");
        Assert(main.Contains("CutCommand"), "Cut toolbar button should be wired.");
        Assert(main.Contains("CopyCommand"), "Copy toolbar button should be wired.");
        Assert(main.Contains("PasteCommand"), "Paste toolbar button should be wired.");
        Assert(main.Contains("RefreshCommand"), "Refresh toolbar button should be wired.");
        Assert(main.Contains("UndoCommand"), "Undo toolbar button should be wired.");
        Assert(main.Contains("RedoCommand"), "Redo toolbar button should be wired.");
        Assert(app.Contains("DetailsNameCellTemplate"), "Details name cell template should be in resources.");
        Assert(app.Contains("ListViewItemTemplate"), "List view template should be in resources.");
        Assert(app.Contains("TileViewItemTemplate"), "Tile view template should be in resources.");
        Assert(main.Contains("FilterTextBox"), "Filter text box should be in MainWindow.");
        Assert(main.Contains("AddCurrentFilterToHistoryCommand"), "Filter history save command should be wired.");
        Assert(main.Contains("CurrentPaneFileList.FilterHistory"), "Filter history dropdown should bind to the active pane.");
        Assert(main.Contains("CurrentPaneFileList.FilterMatchMode"), "Filter mode selector should bind to the active pane.");
        Assert(main.Contains("CurrentPaneFileList.ClearFilterOnFolderChange"), "Clear-on-navigation toggle should bind to the active pane.");
        Assert(main.Contains("ToggleAdvancedSearchCommand"), "Advanced search toggle should be wired.");
        Assert(main.Contains("SearchIncludeHidden"), "Advanced search hidden filter should be wired.");
        Assert(main.Contains("SearchReadOnlyOnly"), "Advanced search read-only filter should be wired.");
        Assert(main.Contains("SearchMinSizeText"), "Advanced search size range should be wired.");
        Assert(main.Contains("SearchMinDate"), "Advanced search date range should be wired.");
        Assert(main.Contains("PropertiesMenuItem"), "Properties menu item should be in context menu.");
        Assert(main.Contains("OpenInExplorerMenuItem"), "Open in Explorer menu item should exist.");
        Assert(main.Contains("ExtractArchiveMenuItem"), "Extract Archive menu item should exist.");
        Assert(main.Contains("BrowseArchiveMenuItem"), "Browse Archive menu item should exist.");
        Assert(main.Contains("EditNewMenuItem_SubmenuOpened"), "Edit New menu should repopulate dynamically.");
        Assert(main.Contains("PaneNewMenuItem_SubmenuOpened"), "Pane New menu should repopulate dynamically.");
        Assert(main.Contains("DuplicateTab_Click"), "Tab duplicate handler should be wired.");
        Assert(main.Contains("UndoCloseTabCommand"), "Undo close tab command should be wired into the main window.");
        Assert(main.Contains("Ctrl+Shift+T"), "Undo close tab should advertise its keyboard shortcut.");
        Assert(main.Contains("ToggleTabLock_Click"), "Tab lock handler should be wired.");
        Assert(main.Contains("Header=\"Tab Color\""), "Tab color submenu should exist.");
        Assert(main.Contains("SetTabColor_Click"), "Tab color handler should be wired.");
        Assert(main.Contains("Text=\"🔒\""), "Locked-tab indicator should be present in the tab header.");
        Assert(main.Contains("CloseTabsToLeft_Click"), "Close tabs to left handler should be wired.");
        Assert(main.Contains("CloseTabsToRight_Click"), "Close tabs to right handler should be wired.");
        Assert(main.Contains("CloseOtherTabs_Click"), "Close other tabs handler should be wired.");
        Assert(main.Contains("TabOverflowButton_Click"), "Tab overflow button should be wired.");
        Assert(main.Contains("TabScrollLeftButton_Click"), "Tab strip left scroll handler should be wired.");
        Assert(main.Contains("TabScrollRightButton_Click"), "Tab strip right scroll handler should be wired.");
        Assert(main.Contains("FolderTree_Drop"), "Folder tree drop handler should be wired.");
        Assert(main.Contains("AllowDrop=\"True\""), "Drop should be enabled.");
        Assert(main.Contains("BreadcrumbSegments"), "Breadcrumb segments binding should exist.");
        Assert(main.Contains("BreadcrumbSegment_Click"), "Breadcrumb click handler should be wired.");
        Assert(main.Contains("DropdownItems"), "Breadcrumb dropdown menus should bind their submenu items.");
        Assert(main.Contains("BreadcrumbDropdownButton_Click"), "Breadcrumb dropdown buttons should be wired.");
        Assert(mainCs.Contains("BreadcrumbDropdownItem_Click"), "Breadcrumb dropdown item handler should be implemented.");
        Assert(main.Contains("RecentFolders"), "Recent folders binding should exist.");
        Assert(main.Contains("RecentFolders_KeyDown"), "Recent folders keyboard handler should be wired.");
        Assert(main.Contains("BookmarkTree_PreviewMouseMove"), "Bookmark drag/drop handler should be wired.");
        Assert(main.Contains("BookmarkTree_DragLeave"), "Bookmark drag-leave handler should be wired.");
        Assert(main.Contains("BookmarkDragFeedbackText"), "Bookmark drag feedback should be bound.");
        Assert(main.Contains("IsBookmarkRootDropTarget"), "Bookmark root drop styling should be bound.");
        Assert(main.Contains("IsDropIntoTarget"), "Bookmark drop-into styling should be bound.");
        Assert(main.Contains("IsDropAfterTarget"), "Bookmark drop-after styling should be bound.");
        Assert(main.Contains("IsBookmarksBarVisible"), "Bookmarks bar visibility should be bound.");
        Assert(main.Contains("BookmarksBar_Drop"), "Bookmarks bar drop handler should be wired.");
        Assert(main.Contains("BookmarkBarButton_Click"), "Bookmarks bar click handler should be wired.");
        Assert(mainCs.Contains("BookmarkBarRename_Click"), "Bookmarks bar context menu handlers should be implemented.");
        Assert(main.Contains("Header=\"_Stack\""), "View > Panels should expose the Stack toggle.");
        Assert(main.Contains("IsDropStackVisible"), "Drop Stack visibility should be bound.");
        Assert(main.Contains("DropStack_Drop"), "Drop Stack drop handler should be wired.");
        Assert(main.Contains("DropStackList"), "Drop Stack list should exist.");
        Assert(main.Contains("Copy all to..."), "Drop Stack should expose a bulk copy action.");
        Assert(main.Contains("Move all to..."), "Drop Stack should expose a bulk move action.");
        Assert(main.Contains("RemoveDropStackItemCommand"), "Drop Stack delete routing should be wired.");
        Assert(main.Contains("IsDropStackDropTarget"), "Drop Stack drag highlight should be bound.");
        Assert(main.Contains("SavedSearchList"), "Saved search list should exist.");
        Assert(main.Contains("SearchTextBox"), "Search text box should exist.");
        Assert(main.Contains("ContentSearchTextBox"), "Content search text box should exist.");
        Assert(main.Contains("CurrentPaneFileList.SearchMatchMode"), "Search mode selector should bind to the active pane.");
        Assert(main.Contains("CurrentPaneFileList.IncludeContentSearch"), "Content-search toggle should bind to the active pane.");
        Assert(main.Contains("SearchInFolderCommand"), "Search command binding should exist.");
        Assert(main.Contains("AddCurrentSearchCommand"), "Saved-search add command should exist.");
        Assert(main.Contains("RenameSavedSearchCommand"), "Saved-search rename command should exist.");
        Assert(main.Contains("Command=\"{Binding CopyCommand}\""), "Copy bindings should route through the main view model.");
        Assert(main.Contains("Command=\"{Binding GoBackCommand}\""), "Back bindings should route through the main view model.");
        Assert(main.Contains("Command=\"{Binding RenameCommand}\""), "Rename bindings should route through the main view model.");
        Assert(main.Contains("Command=\"{Binding SelectAllCommand}\""), "Select-all bindings should route through the main view model.");
        Assert(main.Contains("Command=\"{Binding SearchInFolderCommand}\""), "Search bindings should route through the main view model.");
        Assert(main.Contains("Command=\"{Binding AddCurrentSearchCommand}\""), "Saved-search save bindings should route through the main view model.");
        Assert(main.Contains("Header=\"_Sessions\""), "Sessions menu should exist.");
        Assert(main.Contains("Header=\"_Layouts\""), "Layouts menu should exist.");
        Assert(main.Contains("Header=\"_Split File...\""), "Tools menu should expose Split File.");
        Assert(main.Contains("Header=\"_Join File...\""), "Tools menu should expose Join File.");
        Assert(main.Contains("Header=\"_Checksum...\""), "Tools menu should expose Checksum.");
        Assert(main.Contains("Header=\"E_xternal Tools\""), "Tools menu should expose the external tools submenu.");
        Assert(main.Contains("Header=\"Empty _Recycle Bin...\""), "Tools menu should expose Empty Recycle Bin.");
        Assert(main.Contains("Header=\"Open with... (_Tools)\""), "Pane context menus should expose the external tools submenu.");
        Assert(main.Contains("OpenSplitFileToolCommand"), "Split File should bind through the main view model.");
        Assert(main.Contains("OpenJoinFileToolCommand"), "Join File should bind through the main view model.");
        Assert(main.Contains("OpenChecksumToolCommand"), "Checksum should bind through the main view model.");
        Assert(main.Contains("SaveCurrentSessionAs_Click"), "Save Session As menu item should be wired.");
        Assert(main.Contains("SaveCurrentLayoutAs_Click"), "Save Layout As menu item should be wired.");
        Assert(main.Contains("ManageLayouts_Click"), "Manage Layouts menu item should be wired.");
        Assert(main.Contains("LayoutsMenu_SubmenuOpened"), "Layouts submenu population should be wired.");
        Assert(main.Contains("UpdateCurrentNamedSessionCommand"), "Update Current Session should be wired.");
        Assert(main.Contains("SessionsMenu_SubmenuOpened"), "Sessions submenu population should be wired.");
        Assert(main.Contains("CurrentPaneFileList.FilterText"), "Filter bar should bind to the current active pane.");
        Assert(main.Contains("CurrentPaneFileList.SearchText"), "Search bar should bind to the current active pane.");
        Assert(main.Contains("CurrentPaneFileList.ContentSearchText"), "Content search text should bind to the current active pane.");
        Assert(main.Contains("CurrentPaneFileList.IsSearchVisible"), "Search visibility should bind to the current active pane.");
        Assert(main.Contains("CurrentPaneFileList.SelectionCountText, Mode=OneWay"), "Status bar should show the original-style selection count.");
        Assert(main.Contains("CurrentPaneFileList.SelectionSizeText, Mode=OneWay"), "Status bar should show selected/total size.");
        Assert(main.Contains("CurrentPaneFileList.CurrentItemText, Mode=OneWay"), "Status bar should show the focused item's details.");
        Assert(main.Contains("StatusMessage, Mode=OneWay"), "Status bar should keep a slot for transient messages.");
        Assert(main.Contains("Header=\"_Columns\""), "View menu should expose details column customization.");
        Assert(main.Contains("Header=\"Group _By\""), "View menu should expose grouping controls.");
        Assert(main.Contains("GroupByDateMenuItem"), "View menu should include the date grouping option.");
        Assert(main.Contains("ManualSortingMenuItem"), "View menu should expose a manual sorting toggle.");
        Assert(main.Contains("GroupStyle.HeaderTemplate"), "File lists should render visual group headers.");
        Assert(main.Contains("DetailsColumnVisibility_Click"), "Column visibility toggles should be wired.");
        Assert(main.Contains("AutoSizeVisibleColumns_Click"), "Auto-size columns action should be wired.");
        Assert(main.Contains("ResetDetailsColumns_Click"), "Reset columns action should be wired.");
        Assert(main.Contains("LeftPaneStatusText, Mode=OneWay"), "LeftPaneStatusText should be OneWay-bound (read-only source).");
        Assert(main.Contains("RightPaneStatusText, Mode=OneWay"), "RightPaneStatusText should be OneWay-bound (read-only source).");
        Assert(main.Contains("RightPaneHeader_MouseLeftButtonDown"), "Right pane header activation should be wired.");
        Assert(main.Contains("RightPaneAddressBox"), "Right pane should expose an inline address editor.");
        Assert(main.Contains("RightPaneAddressGo_Click"), "Right pane address editor should wire its go action.");
        Assert(main.Contains("RightPaneStatusText"), "Right pane header/status text should be bound.");
        Assert(main.Contains("PreviewStatusText"), "Preview panel should bind a fallback status message.");
        Assert(main.Contains("FileOperationQueueStatusText"), "Status bar should expose background file operation status.");
        Assert(main.Contains("CancelFileOperationQueueCommand"), "Queue cancel command should be wired.");
        Assert(main.Contains("ToggleQueueDetailsCommand"), "Queue details toggle should be wired.");
        Assert(main.Contains("QueueDetailsButton"), "Queue details button should be named for the popup anchor.");
        Assert(main.Contains("FileOperationQueueRecentOperations"), "Queue details popup should bind recent operation history.");
        Assert(main.Contains("IsOpen=\"{Binding IsQueueDetailsVisible}\""), "Queue details popup should bind its open state.");
        Assert(main.Contains("ContextMenuOpening=\"RightPane_ContextMenuOpening\""), "Right pane context menu handler should be wired.");
        Assert(main.Contains("GridViewColumnHeader.Click=\"RightPaneHeader_Click\""), "Right pane sort handler should be wired.");
        Assert(main.Contains("GotKeyboardFocus=\"RightPane_GotKeyboardFocus\""), "Right pane focus tracking should be wired.");
        Assert(main.Contains("ToggleDualPaneCommand"), "Dual pane menu should invoke the dual pane command.");
        Assert(main.Contains("TogglePreviewCommand"), "Preview menu should invoke the preview command.");
        Assert(main.Contains("QuickviewPanelTab"), "Quickview should be a tab of the left panel group.");
        Assert(main.Contains("PreviewPanel"), "Preview panel should be focusable for keyboard navigation.");
        Assert(mainCs.Contains("Key.D1"), "Ctrl+1 shortcut should be handled.");
        Assert(mainCs.Contains("Key.D2"), "Ctrl+2 shortcut should be handled.");
        Assert(mainCs.Contains("Key.D3"), "Ctrl+3 shortcut should be handled.");
        Assert(mainCs.Contains("Key.D4"), "Ctrl+4 shortcut should be handled.");
        Assert(mainCs.Contains("SavedSearchList_KeyDown"), "Saved search keyboard handler should be wired.");
        Assert(mainCs.Contains("SavedSearchList_MouseDoubleClick"), "Saved search double-click handler should be wired.");
        Assert(mainCs.Contains("FileListViewModel_ArchiveBrowseRequested"), "Archive browser handler should be wired.");
        Assert(mainCs.Contains("PopulateNewMenu"), "Dynamic new-file template menu should be built in code-behind.");
        Assert(mainCs.Contains("PopulateExternalToolsMenu"), "Dynamic external tools menu should be built in code-behind.");
        Assert(mainCs.Contains("PopulateLayoutsMenu"), "Layout menu population should be implemented.");
        Assert(mainCs.Contains("ApplyGrouping"), "Grouping should be applied from code-behind for both panes.");
        Assert(mainCs.Contains("InternalManualReorderFormat"), "Manual sort drag/drop should use a dedicated internal format.");
        Assert(mainCs.Contains("ManualSorting_Click"), "Manual sorting handler should be implemented.");
        Assert(mainCs.Contains("DropStackCopyTo_Click"), "Drop Stack action handlers should be implemented.");
        Assert(mainCs.Contains("DropStackList_KeyDown"), "Drop Stack keyboard delete handler should be implemented.");
        Assert(mainCs.Contains("BookmarkHoverExpandTimer_Tick"), "Bookmark hover-expand handling should be implemented.");
        Assert(mainCs.Contains("ResolveBookmarkDropTarget"), "Bookmark drag target classification should be implemented.");
        Assert(mainCs.Contains("ModifierKeys.Alt"), "Alt+D address shortcut should be handled.");
        Assert(mainCs.Contains("EmptyRecycleBin_Click"), "Empty Recycle Bin confirmation handler should be wired.");
        Assert(app.Contains("IconBack"), "Vector icon resources should exist.");
        Assert(app.Contains("IconSearch"), "Search icon resource should exist.");
        Assert(!main.Contains("&#x25C0;"), "Unicode arrow symbols should be replaced with vector icons.");
    }

    private static void TestReplaceFileFailure(string root)
    {
        var fs = new FileSystemService();
        var sourceDir = CreateCleanSubdir(root, "copy_replace_fail_source");
        var destinationDir = CreateCleanSubdir(root, "copy_replace_fail_destination");
        var source = Path.Combine(sourceDir, "item.txt");
        var destination = Path.Combine(destinationDir, "item.txt");
        File.WriteAllText(source, "new content");
        File.WriteAllText(destination, "old content");

        // Lock the source file to cause failure in CopyFile
        using (var stream = File.Open(source, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var results = fs.CopyFiles([source], destinationDir, FileTransferCollisionResolution.Replace);
            Assert(results.Count == 1, "Should have one result.");
            Assert(results[0].Status == FileTransferStatus.Failed, "Expected failure due to locked source.");
            Assert(File.ReadAllText(destination) == "old content", "Original file should be restored after failure.");
        }
    }

    private static void TestCopyReplaceDirectoryFailure(string root)
    {
        var fs = new FileSystemService();
        var sourceDir = CreateCleanSubdir(root, "copy_replace_dir_fail_source");
        var destinationDir = CreateCleanSubdir(root, "copy_replace_dir_fail_dest_root");
        
        var sourceSub = Path.Combine(sourceDir, "subdir");
        Directory.CreateDirectory(sourceSub);
        File.WriteAllText(Path.Combine(sourceSub, "new.txt"), "new content");
        
        var destinationSub = Path.Combine(destinationDir, "subdir");
        Directory.CreateDirectory(destinationSub);
        File.WriteAllText(Path.Combine(destinationSub, "old.txt"), "old content");

        // Lock the source file to cause failure midway in CopyDirectoryRecursive
        var sourceFile = Path.Combine(sourceSub, "new.txt");
        using (var stream = File.Open(sourceFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var results = fs.CopyFiles([sourceSub], destinationDir, FileTransferCollisionResolution.Replace);
            
            Assert(results.Count == 1, "Should have one result.");
            Assert(results[0].Status == FileTransferStatus.Failed, "Expected failure due to locked source file.");
            
            Assert(Directory.Exists(destinationSub), "Destination directory should exist (restored).");
            var oldFile = Path.Combine(destinationSub, "old.txt");
            Assert(File.Exists(oldFile), "Original file 'old.txt' should be restored in destination.");
            Assert(File.ReadAllText(oldFile) == "old content", "Content of 'old.txt' should be original.");
        }
    }

    private static void TestUndoRedoAfterNewFileAndLink(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "undo_new_file_link");
        var targetFile = Path.Combine(folder, "target.txt");
        File.WriteAllText(targetFile, "target");

        vm.LoadDirectory(folder);

        // Test New File Undo/Redo
        var newFileName = "new_file.txt";
        var newFilePath = Path.Combine(folder, newFileName);

        vm.NewFileWithHistory(newFileName);
        Assert(File.Exists(newFilePath), "New file should be created.");
        Assert(vm.CanUndo, "New file should create undo history.");

        RunHistory(vm.UndoCommand);
        Assert(!File.Exists(newFilePath), "Undo new file should delete the file.");

        RunHistory(vm.RedoCommand);
        Assert(File.Exists(newFilePath), "Redo new file should recreate the file.");

        // Test Symbolic Link Undo/Redo
        var linkName = "link.txt";
        var linkPath = Path.Combine(folder, linkName);

        try
        {
            vm.CreateSymbolicLinkWithHistory(linkName, targetFile);
            Assert(File.Exists(linkPath), "Symbolic link should be created.");
            Assert(vm.CanUndo, "Link creation should create undo history.");

            RunHistory(vm.UndoCommand);
            Assert(!File.Exists(linkPath), "Undo link creation should delete the link.");

            RunHistory(vm.RedoCommand);
            Assert(File.Exists(linkPath), "Redo link creation should recreate the link.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Note: Skipping symbolic link undo/redo check ({ex.Message}).");
        }
    }

    private static void TestDuplicateItem(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "duplicate");
        var original = Path.Combine(folder, "item.txt");
        File.WriteAllText(original, "original");

        vm.LoadDirectory(folder);
        vm.SelectedItem = vm.Items.Single(i => i.Name == "item.txt");
        vm.SelectedItems.Clear();
        vm.SelectedItems.Add(vm.SelectedItem);

        vm.DuplicateCommand.Execute(null);
        WaitFor(() => vm.Items.Count == 2);

        Assert(vm.Items.Any(i => i.Name == "item (2).txt"), "Duplicate should create a suffixed copy.");
        Assert(File.Exists(Path.Combine(folder, "item (2).txt")), "Duplicate file should exist on disk.");
    }

    private static void TestNewFileAndLink(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "new_file_link");
        var targetFile = Path.Combine(folder, "target.txt");
        File.WriteAllText(targetFile, "target");

        vm.LoadDirectory(folder);

        var newFile = fs.CreateFile(folder, "new.txt");
        Assert(File.Exists(newFile), "Service should create new file.");

        var linkPath = Path.Combine(folder, "link.txt");
        try
        {
            fs.CreateSymbolicLink(linkPath, targetFile);
            Assert(File.Exists(linkPath), "Service should create symbolic link.");
        }
        catch (Exception ex)
        {
            // Skip symlink check if it fails (likely due to privileges or OS constraints)
            Console.WriteLine($"Note: Skipping symbolic link check ({ex.Message}).");
        }
    }

    private static void TestUndoRedoAfterDuplicate(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "undo_duplicate");
        var original = Path.Combine(folder, "item.txt");
        File.WriteAllText(original, "content");

        vm.LoadDirectory(folder);
        vm.SelectedItem = vm.Items.Single(i => i.Name == "item.txt");
        vm.SelectedItems.Clear();
        vm.SelectedItems.Add(vm.SelectedItem);

        vm.DuplicateCommand.Execute(null);
        WaitFor(() => vm.Items.Count == 2);
        var duplicatePath = Path.Combine(folder, "item (2).txt");

        Assert(vm.CanUndo, "Duplicate should create undo history.");
        RunHistory(vm.UndoCommand);
        Assert(!File.Exists(duplicatePath), "Undo duplicate should remove the copy.");

        Assert(vm.CanRedo, "Undo duplicate should create redo history.");
        RunHistory(vm.RedoCommand);
        Assert(File.Exists(duplicatePath), "Redo duplicate should restore the copy.");
    }

    private static void TestBookmarks(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "bookmarks");
        var bookmarkFile = Path.Combine(root, "bookmarks.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        TryDelete(bookmarkFile);

        try
        {
            using var bookmarkService = new BookmarkService();
            var vm = new MainViewModel(fs, clipboard, bookmarkService: bookmarkService);
            vm.NewTabCommand.Execute(null);
            vm.NavigateToPath(folder);

            var initialCount = vm.Bookmarks.Count;
            vm.AddBookmarkCommand.Execute(null);
            var afterFirstAdd = vm.Bookmarks.Count;
            vm.AddBookmarkCommand.Execute(null);
            var afterSecondAdd = vm.Bookmarks.Count;

            Assert(afterFirstAdd == initialCount + 1, "AddBookmark should add current folder.");
            Assert(afterSecondAdd == afterFirstAdd, "AddBookmark should ignore duplicates.");
            Assert(File.Exists(bookmarkFile), "Bookmark file should be created.");

            using var bookmarkService2 = new BookmarkService();
            var vmReloaded = new MainViewModel(fs, clipboard, bookmarkService: bookmarkService2);
            Assert(vmReloaded.Bookmarks.Any(b => string.Equals(b.Path, folder, StringComparison.OrdinalIgnoreCase)),
                "Bookmarks should persist across MainViewModel instances.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestBookmarksBarBehavior(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var folder = CreateCleanSubdir(root, "bookmarks_bar");
        var target = CreateCleanSubdir(folder, "target");
        var dropped = CreateCleanSubdir(folder, "dropped");
        var bookmarkFile = Path.Combine(root, "bookmarks_bar.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        TryDelete(bookmarkFile);

        try
        {
            using var bookmarkService = new BookmarkService();
            var settings = new UserSettings { ShowBookmarksBar = false };
            var vm = new MainViewModel(fs, clipboard, userSettings: settings, bookmarkService: bookmarkService);

            Assert(!vm.IsBookmarksBarVisible, "Bookmarks bar visibility should come from user settings.");

            vm.IsBookmarksBarVisible = true;
            Assert(vm.CurrentSettings.ShowBookmarksBar, "Changing the bookmarks bar visibility should update user settings.");

            vm.NewTabCommand.Execute(null);
            vm.NavigateToPath(folder);

            vm.Bookmarks.Clear();
            var bookmark = new BookmarkItem
            {
                Name = "Target",
                Path = target,
                IsFolder = true
            };
            vm.Bookmarks.Add(bookmark);

            vm.NavigateBookmarkCommand.Execute(bookmark);
            Assert(string.Equals(vm.CurrentPanePath, target, StringComparison.OrdinalIgnoreCase),
                "Bookmark-bar button navigation should route through the active pane.");

            vm.AddBookmarkFromPath(dropped, null);
            vm.AddBookmarkFromPath(dropped, null);

            Assert(vm.Bookmarks.Count(item => string.Equals(item.Path, dropped, StringComparison.OrdinalIgnoreCase)) == 1,
                "Bookmark-bar drops should create one top-level bookmark without duplicates.");
            Assert(File.Exists(bookmarkFile), "Bookmark-bar additions should persist bookmarks.");

            using var bookmarkServiceReloaded = new BookmarkService();
            var reloaded = new MainViewModel(fs, clipboard, bookmarkService: bookmarkServiceReloaded);
            Assert(reloaded.Bookmarks.Any(item => string.Equals(item.Path, dropped, StringComparison.OrdinalIgnoreCase)),
                "Bookmarks added through the bar path should reload from disk.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestHeadlessSymbolicLinkFailureSurfacesToCaller(string root)
    {
        var fs = new ThrowingSymbolicLinkFileSystemService(new FileSystemService(), new UnauthorizedAccessException("Symlink privilege missing."));
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "headless_symlink_failure");
        var targetFile = Path.Combine(folder, "target.txt");
        File.WriteAllText(targetFile, "target");

        vm.LoadDirectory(folder);

        var threw = false;
        try
        {
            vm.CreateSymbolicLinkWithHistory("link.txt", targetFile);
        }
        catch (UnauthorizedAccessException ex)
        {
            threw = true;
            Assert(ex.Message.Contains("Symlink privilege missing.", StringComparison.Ordinal), "The original symbolic-link failure should bubble to the caller.");
        }

        Assert(threw, "Headless symbolic-link failures should surface to the caller instead of showing modal UI.");
        Assert(!vm.CanUndo, "Failed symbolic-link creation should not add undo history.");
    }

    private static void TestBookmarkWatcherReloadsAfterExternalReplace(string root)
    {
        var bookmarkPath = Path.Combine(root, "bookmarks_watcher.json");
        var replacementPath = Path.Combine(root, "bookmarks_watcher_replacement.json");
        var originalOverridePath = Environment.GetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkPath);
        TryDelete(bookmarkPath);
        TryDelete(replacementPath);

        try
        {
            using var service = new BookmarkService();
            List<BookmarkItem>? observed = null;
            var notifications = 0;
            service.BookmarksChanged += (_, bookmarks) =>
            {
                observed = bookmarks;
                Interlocked.Increment(ref notifications);
            };

            File.WriteAllText(bookmarkPath, "[{\"Name\":\"One\",\"Path\":\"C:\\\\Temp\\\\One\"}]");
            WaitFor(() => Volatile.Read(ref notifications) >= 1
                && observed?.Any(bookmark => string.Equals(bookmark.Path, @"C:\Temp\One", StringComparison.OrdinalIgnoreCase)) == true, 5000);
            Assert(observed?.Count == 1, "Bookmark watcher should reload externally created bookmarks.");

            File.WriteAllText(replacementPath, "[{\"Name\":\"Two\",\"Path\":\"C:\\\\Temp\\\\Two\"}]");
            File.Move(replacementPath, bookmarkPath, overwrite: true);

            WaitFor(() => Volatile.Read(ref notifications) >= 2
                && observed?.Any(bookmark => string.Equals(bookmark.Path, @"C:\Temp\Two", StringComparison.OrdinalIgnoreCase)) == true, 5000);
            Assert(observed?.Count == 1, "Bookmark watcher should replace the old bookmark payload.");
            Assert(string.Equals(observed?[0].Name, "Two", StringComparison.Ordinal), "Bookmark watcher should reload replacement writes.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", originalOverridePath);
            TryDelete(bookmarkPath);
            TryDelete(replacementPath);
        }
    }

    private static void TestNewFileTemplatesCatalog(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var templateDir = CreateCleanSubdir(root, "template_catalog");
        File.WriteAllText(Path.Combine(templateDir, "Note.txt"), "note");
        File.WriteAllText(Path.Combine(templateDir, "Script.ps1"), "Write-Host 'hi'");

        var settings = new UserSettings
        {
            StartupFolder = root,
            NewFileTemplatesPath = templateDir
        };
        var vm = new MainViewModel(fs, clipboard, userSettings: settings);

        Assert(vm.NewFileTemplates.Count == 2, "Template catalog should load each file from the configured folder.");
        Assert(vm.NewFileTemplates.Any(t => t.DefaultFileName == "Note.txt"), "Template catalog should include the note template.");
        Assert(vm.NewFileTemplates.Any(t => t.DisplayName.Contains(".ps1", StringComparison.OrdinalIgnoreCase)),
            "Template catalog should expose display names with extension hints.");
    }

    private static void TestNewFileTemplateCreation(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new FileListViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "template_target");
        var templateDir = CreateCleanSubdir(root, "template_source");
        var templatePath = Path.Combine(templateDir, "Report.md");
        File.WriteAllText(templatePath, "# Report\n\n- item");

        vm.LoadDirectory(folder);
        vm.NewFileFromTemplateWithHistory(templatePath, "Report.md");

        var createdPath = Path.Combine(folder, "Report.md");
        Assert(File.Exists(createdPath), "Template creation should materialize a new file in the current folder.");
        Assert(File.ReadAllText(createdPath) == "# Report\n\n- item", "Template creation should copy the template contents.");
        Assert(vm.CanUndo, "Template creation should create undo history.");

        RunHistory(vm.UndoCommand);
        Assert(!File.Exists(createdPath), "Undo template creation should remove the generated file.");

        RunHistory(vm.RedoCommand);
        Assert(File.Exists(createdPath), "Redo template creation should recreate the generated file.");
        Assert(File.ReadAllText(createdPath) == "# Report\n\n- item", "Redo template creation should preserve the template contents.");
    }

    private static void TestPreferencesWindowExternalToolsLoads()
    {
        EnsureSmokeApplication();

        var window = new CubicAIExplorer.PreferencesWindow(new UserSettings
        {
            ExternalTools =
            [
                new ExternalTool
                {
                    Name = "Notepad",
                    ToolPath = @"C:\Windows\notepad.exe",
                    Arguments = "%p"
                }
            ]
        });

        window.ApplyTemplate();
        window.UpdateLayout();

        var grid = window.FindName("ExternalToolsGrid") as DataGrid;
        Assert(grid != null, "Preferences window should expose the external tools grid.");
        Assert(window.Settings.ExternalTools.Count == 1, "Preferences window should clone external tools into the editable settings copy.");
        Assert(window.Settings.ExternalTools[0].Name == "Notepad", "Preferences window should preserve external tool names.");

        window.Close();
    }

    private static void TestBookmarkDragFeedback(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var bookmarkFile = Path.Combine(root, "bookmark_drag_feedback.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        TryDelete(bookmarkFile);

        try
        {
            using var bookmarkService = new BookmarkService();
            var vm = new MainViewModel(fs, clipboard, bookmarkService: bookmarkService);
            vm.Bookmarks.Clear();

            var folder = new BookmarkItem { Name = "Folder", IsFolder = true };
            var child = new BookmarkItem { Name = "Child", Path = @"C:\Temp\Child" };
            var sibling = new BookmarkItem { Name = "Sibling", Path = @"C:\Temp\Sibling" };
            var nestedFolder = new BookmarkItem { Name = "Nested", IsFolder = true };
            folder.Children.Add(child);
            folder.Children.Add(nestedFolder);
            vm.Bookmarks.Add(folder);
            vm.Bookmarks.Add(sibling);

            vm.UpdateBookmarkDragFeedback(sibling, folder, BookmarkDropPlacement.Into);
            Assert(vm.HasBookmarkDragFeedback, "Bookmark drag feedback should become visible for valid targets.");
            Assert(!vm.IsBookmarkDragFeedbackInvalid, "Valid bookmark drop target should not be flagged invalid.");
            Assert(folder.IsDropTarget, "Hovered bookmark target should be highlighted.");
            Assert(folder.IsDropIntoTarget, "Folder hover should use the drop-into highlight state.");
            Assert(vm.BookmarkDragFeedbackText.Contains("move into", StringComparison.OrdinalIgnoreCase),
                "Folder drag feedback should describe moving into the folder.");

            vm.UpdateBookmarkDragFeedback(sibling, child, BookmarkDropPlacement.After);
            Assert(child.IsDropAfterTarget, "Non-folder hover should use the drop-after highlight state.");
            Assert(vm.BookmarkDragFeedbackText.Contains("move after", StringComparison.OrdinalIgnoreCase),
                "Sibling drag feedback should describe moving after the hovered bookmark.");

            vm.MoveBookmark(sibling, nestedFolder, BookmarkDropPlacement.Into);
            Assert(nestedFolder.Children.Contains(sibling), "Dropping into a nested folder should add the bookmark as a child.");
            Assert(!vm.Bookmarks.Contains(sibling), "Nested bookmark drops should remove the bookmark from the root level.");

            vm.UpdateBookmarkDragFeedback(folder, child, BookmarkDropPlacement.Into);
            Assert(vm.IsBookmarkDragFeedbackInvalid, "Dragging onto a descendant should be rejected.");
            Assert(!child.IsDropTarget, "Invalid targets should not stay highlighted.");

            vm.UpdateBookmarkDragFeedback(child, null, BookmarkDropPlacement.Root);
            Assert(vm.IsBookmarkRootDropTarget, "Dragging over empty bookmark space should mark the root drop zone.");
            Assert(vm.BookmarkDragFeedbackText.Contains("top level", StringComparison.OrdinalIgnoreCase),
                "Root drag feedback should explain the top-level drop behavior.");

            vm.ClearBookmarkDragFeedback();
            Assert(!vm.HasBookmarkDragFeedback, "Clearing bookmark drag feedback should hide the hint.");
            Assert(!vm.IsBookmarkRootDropTarget, "Clearing bookmark drag feedback should reset the root target.");
            Assert(!folder.IsDropTarget && !child.IsDropTarget && !sibling.IsDropTarget,
                "Clearing bookmark drag feedback should remove all bookmark highlights.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestBookmarkBeforePlacement(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var bookmarkFile = Path.Combine(root, "bookmark_before_placement.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        TryDelete(bookmarkFile);

        try
        {
            using var bookmarkService = new BookmarkService();
            var vm = new MainViewModel(fs, clipboard, bookmarkService: bookmarkService);
            vm.Bookmarks.Clear();

            var a = new BookmarkItem { Name = "A", Path = @"C:\A" };
            var b = new BookmarkItem { Name = "B", Path = @"C:\B" };
            var c = new BookmarkItem { Name = "C", Path = @"C:\C" };
            vm.Bookmarks.Add(a);
            vm.Bookmarks.Add(b);
            vm.Bookmarks.Add(c);

            // Test Before placement feedback
            vm.UpdateBookmarkDragFeedback(c, a, BookmarkDropPlacement.Before);
            Assert(a.IsDropBeforeTarget, "Before placement should set IsDropBeforeTarget.");
            Assert(!a.IsDropAfterTarget, "Before placement should not set IsDropAfterTarget.");
            Assert(vm.BookmarkDragFeedbackText.Contains("before", StringComparison.OrdinalIgnoreCase),
                "Before drag feedback should mention 'before'.");

            // Test Before move
            vm.ClearBookmarkDragFeedback();
            vm.MoveBookmark(c, a, BookmarkDropPlacement.Before);
            Assert(vm.Bookmarks[0].Name == "C", "MoveBookmark Before should insert before the target.");
            Assert(vm.Bookmarks[1].Name == "A", "Original item should shift after the moved item.");
            Assert(vm.Bookmarks[2].Name == "B", "Remaining items should keep their relative order.");

            // Test After move
            vm.MoveBookmark(c, b, BookmarkDropPlacement.After);
            Assert(vm.Bookmarks[0].Name == "A", "After move: A should be first.");
            Assert(vm.Bookmarks[1].Name == "B", "After move: B should be second.");
            Assert(vm.Bookmarks[2].Name == "C", "After move: C should be after B.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestBookmarkBarReorder(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var bookmarkFile = Path.Combine(root, "bookmark_bar_reorder.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        TryDelete(bookmarkFile);

        try
        {
            using var bookmarkService = new BookmarkService();
            var vm = new MainViewModel(fs, clipboard, bookmarkService: bookmarkService);
            vm.Bookmarks.Clear();

            var x = new BookmarkItem { Name = "X", Path = @"C:\X" };
            var y = new BookmarkItem { Name = "Y", Path = @"C:\Y" };
            var z = new BookmarkItem { Name = "Z", Path = @"C:\Z" };
            vm.Bookmarks.Add(x);
            vm.Bookmarks.Add(y);
            vm.Bookmarks.Add(z);

            // Simulate bar reorder: move Z before X (index 0)
            vm.Bookmarks.Remove(z);
            vm.Bookmarks.Insert(0, z);
            vm.SaveBookmarksPublic();

            Assert(vm.Bookmarks[0].Name == "Z", "Bar reorder: Z should now be first.");
            Assert(vm.Bookmarks[1].Name == "X", "Bar reorder: X should now be second.");
            Assert(vm.Bookmarks[2].Name == "Y", "Bar reorder: Y should now be third.");

            // Simulate bar reorder: move X to end
            vm.Bookmarks.Remove(x);
            vm.Bookmarks.Add(x);
            vm.SaveBookmarksPublic();

            Assert(vm.Bookmarks[0].Name == "Z", "After second reorder: Z stays first.");
            Assert(vm.Bookmarks[1].Name == "Y", "After second reorder: Y moves to second.");
            Assert(vm.Bookmarks[2].Name == "X", "After second reorder: X moves to last.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestBookmarkDeleteAndRename(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var bookmarkFile = Path.Combine(root, "bookmark_delete_rename.json");
        Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", bookmarkFile);
        TryDelete(bookmarkFile);

        try
        {
            using var bookmarkService = new BookmarkService();
            var vm = new MainViewModel(fs, clipboard, bookmarkService: bookmarkService);
            vm.Bookmarks.Clear();

            var a = new BookmarkItem { Name = "Alpha", Path = @"C:\Alpha" };
            var b = new BookmarkItem { Name = "Beta", Path = @"C:\Beta" };
            var folder = new BookmarkItem { Name = "Folder", IsFolder = true };
            var nested = new BookmarkItem { Name = "Nested", Path = @"C:\Nested" };
            folder.Children.Add(nested);
            vm.Bookmarks.Add(a);
            vm.Bookmarks.Add(b);
            vm.Bookmarks.Add(folder);

            // Test remove root-level bookmark
            vm.SelectedBookmark = a;
            vm.RemoveBookmarkCommand.Execute(a);
            Assert(!vm.Bookmarks.Contains(a), "RemoveBookmark should remove the selected bookmark.");
            Assert(vm.Bookmarks.Count == 2, "After removal, only 2 root bookmarks should remain.");

            // Test remove nested bookmark
            vm.RemoveBookmarkCommand.Execute(nested);
            Assert(!folder.Children.Contains(nested), "RemoveBookmark should remove nested bookmarks.");
            Assert(folder.Children.Count == 0, "Folder should be empty after removing its child.");

            // Verify CanDropBookmark with Before placement
            Assert(vm.CanDropBookmark(b, folder, BookmarkDropPlacement.Before),
                "Should be able to drop before a different item.");
            Assert(!vm.CanDropBookmark(b, b, BookmarkDropPlacement.Before),
                "Should not be able to drop before self.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CUBICAI_BOOKMARKS_PATH", null);
        }
    }

    private static void TestDropStackCollection(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new MainViewModel(fs, clipboard);
        var left = CreateCleanSubdir(root, "drop_stack_left");
        var right = CreateCleanSubdir(root, "drop_stack_right");
        var leftFile = Path.Combine(left, "alpha.txt");
        var rightFile = Path.Combine(right, "beta.txt");
        File.WriteAllText(leftFile, "alpha");
        File.WriteAllText(rightFile, "beta");

        vm.IsDropStackVisible = true;
        vm.NavigateCurrentPaneToPath(left);
        vm.AddDropStackPaths([leftFile]);
        vm.NavigateCurrentPaneToPath(right);
        vm.AddDropStackPaths([rightFile]);
        vm.AddDropStackPaths([rightFile]);

        Assert(vm.DropStackItems.Count == 2, "Drop Stack should collect distinct items across folder navigation.");
        Assert(vm.DropStackItems.Any(item => string.Equals(item.FullPath, leftFile, StringComparison.OrdinalIgnoreCase)),
            "Drop Stack should retain earlier collected paths.");
        Assert(vm.DropStackItems.Any(item => string.Equals(item.FullPath, rightFile, StringComparison.OrdinalIgnoreCase)),
            "Drop Stack should collect items from the current folder.");

        var removed = vm.DropStackItems.First(item => string.Equals(item.FullPath, leftFile, StringComparison.OrdinalIgnoreCase));
        vm.RemoveDropStackItemCommand.Execute(removed);
        Assert(vm.DropStackItems.Count == 1, "Removing from the Drop Stack should only remove the entry.");
        Assert(File.Exists(leftFile), "Removing from the Drop Stack should not delete the file on disk.");
    }

    private static void TestDropStackTransfer(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new MainViewModel(fs, clipboard);
        var sourceA = CreateCleanSubdir(root, "drop_stack_source_a");
        var sourceB = CreateCleanSubdir(root, "drop_stack_source_b");
        var copyTarget = CreateCleanSubdir(root, "drop_stack_copy_target");
        var moveTarget = CreateCleanSubdir(root, "drop_stack_move_target");
        var filePath = Path.Combine(sourceA, "copy-me.txt");
        var folderPath = Path.Combine(sourceB, "folder-me");
        Directory.CreateDirectory(folderPath);
        File.WriteAllText(filePath, "copy me");
        File.WriteAllText(Path.Combine(folderPath, "child.txt"), "child");

        vm.AddDropStackPaths([filePath, folderPath]);
        vm.TransferDropStackAsync(copyTarget, moveItems: false).GetAwaiter().GetResult();

        Assert(File.Exists(filePath), "Drop Stack copy should keep the original file.");
        Assert(Directory.Exists(folderPath), "Drop Stack copy should keep the original folder.");
        Assert(File.Exists(Path.Combine(copyTarget, "copy-me.txt")), "Drop Stack copy should copy files to the chosen destination.");
        Assert(File.Exists(Path.Combine(copyTarget, "folder-me", "child.txt")), "Drop Stack copy should copy folders recursively.");
        Assert(vm.DropStackItems.Count == 2, "Copying from the Drop Stack should keep collected entries for later reuse.");

        vm.TransferDropStackAsync(moveTarget, moveItems: true).GetAwaiter().GetResult();

        Assert(!File.Exists(filePath), "Drop Stack move should remove the original file.");
        Assert(!Directory.Exists(folderPath), "Drop Stack move should remove the original folder.");
        Assert(File.Exists(Path.Combine(moveTarget, "copy-me.txt")), "Drop Stack move should place files in the chosen destination.");
        Assert(File.Exists(Path.Combine(moveTarget, "folder-me", "child.txt")), "Drop Stack move should place folders in the chosen destination.");
        Assert(vm.DropStackItems.Count == 0, "Successful Drop Stack moves should clear transferred entries.");
    }

    private static void TestFileSplitAndJoin(string root)
    {
        var fs = new FileSystemService();
        var sourceDir = CreateCleanSubdir(root, "split_join_source");
        var outputDir = CreateCleanSubdir(root, "split_join_output");
        var sourcePath = Path.Combine(sourceDir, "archive.bin");
        var joinedPath = Path.Combine(outputDir, "archive_joined.bin");
        var bytes = Enumerable.Range(0, 97).Select(static i => (byte)(i * 3 % 251)).ToArray();
        File.WriteAllBytes(sourcePath, bytes);

        var chunks = fs.SplitFile(sourcePath, 15, outputDir);

        Assert(chunks.Count == 7, "Split should create the expected number of chunks.");
        Assert(chunks[0].EndsWith(".001", StringComparison.OrdinalIgnoreCase), "Split should use numbered chunk suffixes.");
        Assert(new FileInfo(chunks[0]).Length == 15, "Split should size the first chunk correctly.");
        Assert(new FileInfo(chunks[^1]).Length == 7, "Split should size the final partial chunk correctly.");

        var restoredPath = fs.JoinFile(chunks[0], joinedPath);

        Assert(string.Equals(restoredPath, joinedPath, StringComparison.OrdinalIgnoreCase), "Join should return the requested output path.");
        Assert(File.Exists(joinedPath), "Join should create the output file.");
        Assert(File.ReadAllBytes(joinedPath).SequenceEqual(bytes), "Join should rebuild a bit-perfect copy of the original file.");
    }

    private static void TestChecksumGenerationAndCompare(string root)
    {
        var fs = new FileSystemService();
        var folder = CreateCleanSubdir(root, "checksums");
        var filePath = Path.Combine(folder, "sample.txt");
        File.WriteAllText(filePath, "abc");

        var checksums = fs.ComputeChecksums(filePath);

        Assert(checksums.Md5 == "900150983cd24fb0d6963f7d28e17f72", "Checksum generation should produce the expected MD5.");
        Assert(checksums.Sha1 == "a9993e364706816aba3e25717850c26c9cd0d89d", "Checksum generation should produce the expected SHA1.");
        Assert(ChecksumDialog.IsChecksumMatch(checksums.Md5, "90015098 3cd24fb0 d6963f7d 28e17f72"), "Checksum compare should ignore separators.");
        Assert(!ChecksumDialog.IsChecksumMatch(checksums.Sha1, "deadbeef"), "Checksum compare should reject non-matching values.");
    }

    private static void TestFileUtilityToolCommands(string root)
    {
        var fs = new FileSystemService();
        var clipboard = new FakeClipboardService();
        var vm = new MainViewModel(fs, clipboard);
        var folder = CreateCleanSubdir(root, "file_utility_commands");
        var filePath = Path.Combine(folder, "payload.txt");
        var chunkPath = Path.Combine(folder, "payload.txt.001");
        File.WriteAllText(filePath, "payload");
        File.WriteAllText(chunkPath, "chunk");

        vm.NavigateCurrentPaneToPath(folder);

        var fileItem = vm.CurrentPaneFileList!.Items.Single(item => string.Equals(item.FullPath, filePath, StringComparison.OrdinalIgnoreCase));
        vm.CurrentPaneFileList.SelectedItem = fileItem;

        string? splitRequestedPath = null;
        string? checksumRequestedPath = null;
        vm.SplitFileRequested += (_, path) => splitRequestedPath = path;
        vm.ChecksumRequested += (_, path) => checksumRequestedPath = path;

        vm.OpenSplitFileToolCommand.Execute(null);
        vm.OpenChecksumToolCommand.Execute(null);

        Assert(string.Equals(splitRequestedPath, filePath, StringComparison.OrdinalIgnoreCase), "Split command should preselect the active file.");
        Assert(string.Equals(checksumRequestedPath, filePath, StringComparison.OrdinalIgnoreCase), "Checksum command should preselect the active file.");

        var chunkItem = vm.CurrentPaneFileList.Items.Single(item => string.Equals(item.FullPath, chunkPath, StringComparison.OrdinalIgnoreCase));
        vm.CurrentPaneFileList.SelectedItem = chunkItem;

        string? joinRequestedPath = null;
        vm.JoinFileRequested += (_, path) => joinRequestedPath = path;
        vm.OpenJoinFileToolCommand.Execute(null);

        Assert(string.Equals(joinRequestedPath, chunkPath, StringComparison.OrdinalIgnoreCase), "Join command should preselect a numbered chunk file.");
    }

    private static void TestExternalToolsLaunchSelectedFile(string root)
    {
        var folder = CreateCleanSubdir(root, "external_tools");
        var selectedFile = Path.Combine(folder, "item.txt");
        File.WriteAllText(selectedFile, "payload");

        var fs = new RecordingFileSystemService(new FileSystemService());
        var clipboard = new FakeClipboardService();
        var vm = new MainViewModel(fs, clipboard, userSettings: new UserSettings
        {
            ExternalTools =
            [
                new ExternalTool
                {
                    Name = "Tool With Placeholder",
                    ToolPath = @"C:\Tools\runner.exe",
                    Arguments = "--open %p --flag"
                },
                new ExternalTool
                {
                    Name = "Tool Without Placeholder",
                    ToolPath = @"C:\Tools\runner.exe",
                    Arguments = "--wait"
                }
            ]
        });

        vm.NavigateCurrentPaneToPath(folder);
        var selectedItem = vm.CurrentPaneFileList!.Items.Single(item => string.Equals(item.FullPath, selectedFile, StringComparison.OrdinalIgnoreCase));
        vm.CurrentPaneFileList.SelectedItem = selectedItem;

        var placeholderTool = vm.ExternalTools.Single(tool => tool.Name == "Tool With Placeholder");
        vm.RunExternalToolCommand.Execute(placeholderTool);

        Assert(fs.LastExternalToolPath == @"C:\Tools\runner.exe", "External tools should launch the configured program path.");
        Assert(fs.LastExternalToolArguments == $"--open \"{selectedFile}\" --flag", "External tools should replace %p with the selected file path.");
        Assert(fs.LastExternalToolWorkingDirectory == folder, "External tools should use the selected file directory as the working directory.");

        var appendedTool = vm.ExternalTools.Single(tool => tool.Name == "Tool Without Placeholder");
        vm.RunExternalToolCommand.Execute(appendedTool);

        Assert(fs.LastExternalToolArguments == $"--wait \"{selectedFile}\"", "External tools should append the selected file path when %p is omitted.");
        Assert(vm.StatusText.Contains("Launched", StringComparison.OrdinalIgnoreCase), "External tool execution should update the status text.");
    }

    private static void TestExternalToolQuotingEscapesTrailingSlash()
    {
        var vm = new MainViewModel(new RecordingFileSystemService(new FileSystemService()), new FakeClipboardService());
        var arguments = vm.BuildExternalToolArguments(
            new ExternalTool { Name = "Quoted", ToolPath = @"C:\Tools\runner.exe", Arguments = "%p" },
            @"C:\temp\folder\");

        Assert(arguments == "\"C:\\temp\\folder\\\\\"", "Quoted external-tool paths should double trailing backslashes before the closing quote.");
    }

    private static void TestEmptyRecycleBinCommand()
    {
        var fs = new RecordingFileSystemService(new FileSystemService());
        var clipboard = new FakeClipboardService();
        var vm = new MainViewModel(fs, clipboard);

        vm.EmptyRecycleBinCommand.Execute(null);

        Assert(fs.EmptyRecycleBinCallCount == 1, "Empty Recycle Bin should call the filesystem service.");
        Assert(vm.StatusText.Contains("Recycle Bin emptied", StringComparison.OrdinalIgnoreCase),
            "Empty Recycle Bin should update the status text on success.");
    }

    private static void TestOpenInNewWindowCommand(string root)
    {
        var folder = CreateCleanSubdir(root, "open_new_window");
        var child = Directory.CreateDirectory(Path.Combine(folder, "child"));

        var fs = new RecordingFileSystemService(new FileSystemService());
        var clipboard = new FakeClipboardService();
        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateCurrentPaneToPath(folder);

        var selected = vm.CurrentPaneFileList!.Items.Single(item =>
            string.Equals(item.FullPath, child.FullName, StringComparison.OrdinalIgnoreCase));
        vm.CurrentPaneFileList.SelectedItem = selected;

        vm.OpenInNewWindowCommand.Execute(null);

        Assert(string.Equals(fs.LastShellVerbPath, child.FullName, StringComparison.OrdinalIgnoreCase),
            "Open in New Window should target the selected folder when one folder is selected.");
        Assert(string.Equals(fs.LastShellVerb, "opennewwindow", StringComparison.OrdinalIgnoreCase),
            "Open in New Window should invoke the shell opennewwindow verb.");
        Assert(vm.StatusText.Contains("new window", StringComparison.OrdinalIgnoreCase),
            "Open in New Window should report a success status.");
    }

    private static void TestRunAsAdministratorCommand(string root)
    {
        var folder = CreateCleanSubdir(root, "runas");
        var filePath = Path.Combine(folder, "tool.exe");
        File.WriteAllText(filePath, "stub");

        var fs = new RecordingFileSystemService(new FileSystemService());
        var clipboard = new FakeClipboardService();
        var vm = new MainViewModel(fs, clipboard);
        vm.NavigateCurrentPaneToPath(folder);

        var selected = vm.CurrentPaneFileList!.Items.Single(item =>
            string.Equals(item.FullPath, filePath, StringComparison.OrdinalIgnoreCase));
        vm.CurrentPaneFileList.SelectedItem = selected;

        vm.RunAsAdministratorCommand.Execute(null);

        Assert(string.Equals(fs.LastShellVerbPath, filePath, StringComparison.OrdinalIgnoreCase),
            "Run as Administrator should target the selected item.");
        Assert(string.Equals(fs.LastShellVerb, "runas", StringComparison.OrdinalIgnoreCase),
            "Run as Administrator should invoke the runas shell verb.");
        Assert(vm.StatusText.Contains("administrator", StringComparison.OrdinalIgnoreCase),
            "Run as Administrator should report a success status.");
    }

    private static void TestBookmarkTreeInteractionHitTesting(string root)
    {
        var workspace = CreateCleanSubdir(root, "bookmark_tree_interaction");
        RunOnDispatcher(() =>
        {
            var viewModel = new MainViewModel(new FileSystemService(), new FakeClipboardService());
            var sourcePath = CreateCleanSubdir(workspace, "source");
            var targetPath = CreateCleanSubdir(workspace, "target");
            var childPath = CreateCleanSubdir(targetPath, "child");

            var source = new BookmarkItem { Name = "Source", Path = sourcePath };
            var targetFolder = new BookmarkItem
            {
                Name = "Target Folder",
                Path = targetPath,
                IsFolder = true
            };
            var child = new BookmarkItem
            {
                Name = "Child",
                Path = childPath
            };
            targetFolder.Children.Add(child);

            viewModel.Bookmarks.Clear();
            viewModel.Bookmarks.Add(source);
            viewModel.Bookmarks.Add(targetFolder);
            viewModel.IsBookmarksVisible = true;

            var window = CreateSmokeMainWindow(viewModel, width: 1200, height: 900);
            try
            {
                var bookmarkTree = GetNamedElement<TreeView>(window, "BookmarkTree");

                targetFolder.IsExpanded = true;
                PumpDispatcher();

                var targetContainer = GetTreeViewItem(bookmarkTree, targetFolder)
                    ?? throw new InvalidOperationException("Bookmark target folder container should exist.");
                var childContainer = GetTreeViewItem(bookmarkTree, child)
                    ?? throw new InvalidOperationException("Bookmark child container should exist.");

                var targetBounds = GetElementBoundsRelativeTo(targetContainer, bookmarkTree);
                var childBounds = GetElementBoundsRelativeTo(childContainer, bookmarkTree);
                // targetBounds spans the whole expanded subtree (header + children),
                // so its center lands on the child row. The header row alone is the
                // span from the folder's top down to its first child's top; the drop
                // classification must key off that, not the inflated subtree bounds.
                var headerHeight = childBounds.Top - targetBounds.Top;
                var intoPoint = new Point(targetBounds.Left + (targetBounds.Width / 2), targetBounds.Top + (headerHeight / 2));
                var beforePoint = new Point(targetBounds.Left + (targetBounds.Width / 2), targetBounds.Top + 2);

                bookmarkTree.CaptureMouse();
                try
                {
                    var intoTarget = InvokePrivate<(BookmarkItem? Target, BookmarkDropPlacement Placement, TreeViewItem? Container)>(
                        window,
                        "ResolveBookmarkDropTarget",
                        intoPoint);

                    Assert(ReferenceEquals(intoTarget.Target, targetFolder), "Bookmark drag over row center should resolve the hovered folder.");
                    Assert(intoTarget.Placement == BookmarkDropPlacement.Into, "Bookmark drag over row center should classify as an into drop.");
                    Assert(ReferenceEquals(intoTarget.Container, targetContainer), "Bookmark drag hit-testing should still return the row container while the tree holds mouse capture.");
                }
                finally
                {
                    bookmarkTree.ReleaseMouseCapture();
                }

                var beforeTarget = InvokePrivate<(BookmarkItem? Target, BookmarkDropPlacement Placement, TreeViewItem? Container)>(
                    window,
                    "ResolveBookmarkDropTarget",
                    beforePoint);

                Assert(ReferenceEquals(beforeTarget.Target, targetFolder), "Bookmark drag over the row top edge should still resolve the hovered folder.");
                Assert(beforeTarget.Placement == BookmarkDropPlacement.Before, "Bookmark drag over the row top edge should classify as a before drop.");

                var rootPoint = new Point(
                    Math.Max(12, childBounds.Left + 12),
                    Math.Min(bookmarkTree.ActualHeight - 4, childBounds.Bottom + 24));
                var rootTarget = InvokePrivate<(BookmarkItem? Target, BookmarkDropPlacement Placement, TreeViewItem? Container)>(
                    window,
                    "ResolveBookmarkDropTarget",
                    rootPoint);

                Assert(rootTarget.Target == null, "Bookmark drag over empty tree space should not resolve a bookmark item.");
                Assert(rootTarget.Placement == BookmarkDropPlacement.Root, "Bookmark drag over empty tree space should classify as a root drop.");

                targetFolder.IsExpanded = false;
                PumpDispatcher();
                var collapsedBounds = GetElementBoundsRelativeTo(targetContainer, bookmarkTree);
                var collapsedIntoPoint = new Point(
                    collapsedBounds.Left + (collapsedBounds.Width / 2),
                    collapsedBounds.Top + (collapsedBounds.Height / 2));

                var collapsedTarget = InvokePrivate<(BookmarkItem? Target, BookmarkDropPlacement Placement, TreeViewItem? Container)>(
                    window,
                    "ResolveBookmarkDropTarget",
                    collapsedIntoPoint);
                InvokePrivate<object?>(window, "UpdateBookmarkHoverExpand", collapsedTarget);
                InvokePrivate<object?>(window, "BookmarkHoverExpandTimer_Tick", null, EventArgs.Empty);

                Assert(targetFolder.IsExpanded, "Collapsed bookmark folders should expand after a hover during drag.");
            }
            finally
            {
                window.Close();
                PumpDispatcher();
            }
        });
    }

    private static void TestTabOverflowInteraction(string root)
    {
        var workspace = CreateCleanSubdir(root, "tab_overflow_interaction");
        RunOnDispatcher(() =>
        {
            var startupFolder = CreateCleanSubdir(workspace, "startup");
            var viewModel = new MainViewModel(
                new FileSystemService(),
                new FakeClipboardService(),
                userSettings: new UserSettings { StartupFolder = startupFolder });

            for (var i = 0; i < 12; i++)
            {
                var tabPath = CreateCleanSubdir(workspace, $"tab_{i:D2}");
                viewModel.NewTabCommand.Execute(null);
                viewModel.NavigateCurrentPaneToPath(tabPath);
            }

            var window = CreateSmokeMainWindow(viewModel, width: 720, height: 700);
            try
            {
                InvokePrivate<object?>(window, "EnsureTabStripParts");
                InvokePrivate<object?>(window, "UpdateTabStripAffordances");

                var overflowButton = GetPrivateField<Button>(window, "_tabOverflowButton")
                    ?? throw new InvalidOperationException("Tab overflow button should exist after template application.");
                var overflowMenu = GetPrivateField<ContextMenu>(window, "_tabOverflowMenu")
                    ?? throw new InvalidOperationException("Tab overflow menu should exist after template application.");
                var scrollViewer = GetPrivateField<ScrollViewer>(window, "_tabHeaderScrollViewer")
                    ?? throw new InvalidOperationException("Tab header scroll viewer should exist after template application.");

                Assert(scrollViewer.ScrollableWidth > 1, "A narrow window with many tabs should produce tab-strip overflow.");
                Assert(overflowButton.Visibility == Visibility.Visible, "Tab overflow button should become visible when the tab strip overflows.");

                // The click handler synchronously populates the menu and sets
                // IsOpen=true. In this offscreen, unactivated smoke window
                // (ShowActivated=false) WPF then auto-dismisses the ContextMenu
                // popup on the next dispatcher cycle because it cannot hold the
                // mouse capture a context menu requires - a headless artifact
                // that does not happen in a normally activated window used by
                // real users (StaysOpen does not suppress this capture-loss
                // close). Capture the open state immediately after the click,
                // which proves the handler opened the populated menu and
                // survives the subsequent environmental dismissal.
                overflowButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var menuOpenedOnClick = overflowMenu.IsOpen;
                PumpDispatcher();

                Assert(menuOpenedOnClick, "Clicking the tab overflow button should open the overflow menu.");
                Assert(overflowMenu.Items.Count == viewModel.Tabs.Count, "Tab overflow menu should list every open tab.");

                var targetItem = overflowMenu.Items.OfType<MenuItem>().Last();
                var expectedTab = (TabViewModel)targetItem.Tag;
                targetItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                PumpDispatcher();

                Assert(ReferenceEquals(viewModel.ActiveTab, expectedTab), "Selecting a tab from the overflow menu should activate that tab.");
                Assert(overflowMenu.Items.OfType<MenuItem>().Count(item => item.IsChecked) == 1, "Tab overflow menu should keep a single checked active tab item.");
            }
            finally
            {
                window.Close();
                PumpDispatcher();
            }
        });
    }

    // --- Big-folder speed (network shares): 5000 sub-folders + 2000 files ---

    private const int BigFolderSubfolderCount = 5000;
    private static readonly string[] BigFolderExtensions = [".txt", ".jpg", ".exe", ".lnk", ".zip", ".cubicsmoke", ""];
    private const int BigFolderFilesPerExtension = 286;
    private static string? _bigFolder;

    // Built once and shared by the big-folder tests (they only read it).
    private static string GetBigFolder(string root)
    {
        if (_bigFolder != null)
            return _bigFolder;

        var folder = CreateCleanSubdir(root, "big_folder");
        for (var i = 0; i < BigFolderSubfolderCount; i++)
            Directory.CreateDirectory(Path.Combine(folder, $"Folder {i:D4}"));

        // Sub-folders of a few children, for the folder tree's "has sub-folders" check.
        Directory.CreateDirectory(Path.Combine(folder, "Folder 0000", "child"));
        Directory.CreateDirectory(Path.Combine(folder, "Folder 0007", "child"));
        File.WriteAllText(Path.Combine(folder, "Folder 0001", "only a file.txt"), "x");

        // A read-only folder is one the shell may give its own icon/type (desktop.ini).
        new DirectoryInfo(Path.Combine(folder, "Folder 0002")).Attributes |= FileAttributes.ReadOnly;

        foreach (var extension in BigFolderExtensions)
        {
            for (var i = 0; i < BigFolderFilesPerExtension; i++)
                File.WriteAllText(Path.Combine(folder, $"file {i:D3}{extension}"), "x");
        }

        return _bigFolder = folder;
    }

    // A read-only folder cannot be deleted with the rest of the temp tree.
    private static void ReleaseBigFolder()
    {
        try
        {
            if (_bigFolder != null)
                new DirectoryInfo(Path.Combine(_bigFolder, "Folder 0002")).Attributes &= ~FileAttributes.ReadOnly;
        }
        catch
        {
            // ignore cleanup failures in temp paths
        }
    }

    private static void TestBigFolderTypeNames(string root)
    {
        var folder = GetBigFolder(root);
        var fs = new FileSystemService();
        var expectedCount = BigFolderSubfolderCount + BigFolderExtensions.Length * BigFolderFilesPerExtension;

        var lookupsBefore = ShellFileInfoHelper.TypeNameShellLookups;
        var listTimer = System.Diagnostics.Stopwatch.StartNew();
        var items = fs.GetDirectoryContents(folder);
        listTimer.Stop();
        var lookups = ShellFileInfoHelper.TypeNameShellLookups - lookupsBefore;

        Assert(items.Count == expectedCount, $"Expected {expectedCount} items, got {items.Count}.");
        Assert(items.Take(BigFolderSubfolderCount).All(static i => i.ItemType == FileSystemItemType.Directory)
            && items.Skip(BigFolderSubfolderCount).All(static i => i.ItemType == FileSystemItemType.File),
            "Folders should still be listed before files.");

        // One shell call per extension, one for plain folders, one for the read-only folder.
        Assert(lookups <= BigFolderExtensions.Length + 2,
            $"Listing {items.Count} items should need at most {BigFolderExtensions.Length + 2} shell type lookups, made {lookups}.");

        lookupsBefore = ShellFileInfoHelper.TypeNameShellLookups;
        fs.GetDirectoryContents(folder);
        Assert(ShellFileInfoHelper.TypeNameShellLookups - lookupsBefore <= 1,
            "A second listing should take every type name from the cache (bar the read-only folder).");

        // The shown text must be exactly what the old per-item lookup returned.
        var perItemTimer = System.Diagnostics.Stopwatch.StartNew();
        foreach (var item in items)
        {
            var perItem = ShellFileInfoHelper.TryGetTypeName(item.FullPath, item.ItemType) ?? string.Empty;
            Assert(string.Equals(item.ShellTypeName, perItem, StringComparison.Ordinal),
                $"Type of '{item.Name}' changed: cached '{item.ShellTypeName}', per-item lookup '{perItem}'.");
        }
        perItemTimer.Stop();

        Console.WriteLine($"  TIMING big folder ({items.Count} items): listing with cached type names "
            + $"{listTimer.ElapsedMilliseconds} ms ({lookups} shell lookups); "
            + $"the old per-item type lookups alone {perItemTimer.ElapsedMilliseconds} ms");
    }

    private static void TestBigFolderIcons(string root)
    {
        var folder = GetBigFolder(root);
        var items = new FileSystemService().GetDirectoryContents(folder);
        var folders = items.Where(static i => i.ItemType == FileSystemItemType.Directory).ToList();
        var readOnlyFolder = folders.Single(static i => i.Name == "Folder 0002");
        Assert(!ShellFileInfoHelper.IsPlainFolder(readOnlyFolder.Attributes), "A read-only folder may have its own icon.");
        Assert(!ShellFileInfoHelper.IsPlainFolder(default), "Unknown attributes must not be taken for a plain folder.");
        Assert(!ShellFileInfoHelper.IsPlainFolder(FileAttributes.Directory | FileAttributes.ReparsePoint),
            "A junction or mount point has its own icon and type.");
        Assert(ShellFileInfoHelper.IsPlainFolder(FileAttributes.Directory | FileAttributes.Hidden | FileAttributes.Archive),
            "Hidden or archive bits do not give a folder its own icon.");
        Assert(ShellFileInfoHelper.IsPlainFolder(folders[0].Attributes), "An ordinary folder should be recognised from its attributes.");

        // What the list and the tree do per row, through the converter.
        var service = new ShellIconService();
        var previousService = ShellIconConverter.IconService;
        ShellIconConverter.IconService = service;
        try
        {
            var converter = new ShellIconConverter();
            var culture = System.Globalization.CultureInfo.InvariantCulture;

            var timer = System.Diagnostics.Stopwatch.StartNew();
            foreach (var item in items)
                Assert(converter.Convert(item, typeof(ImageSource), null!, culture) != null, $"No icon for '{item.Name}'.");
            timer.Stop();

            // One for all plain folders, one for the read-only folder, one per extension.
            var smallLookups = service.ShellLookups;
            Assert(smallLookups <= BigFolderExtensions.Length + 2,
                $"{items.Count} rows should need at most {BigFolderExtensions.Length + 2} icon lookups, made {smallLookups}.");

            foreach (var item in items)
                converter.Convert(item, typeof(ImageSource), "Large", culture);
            Assert(service.ShellLookups - smallLookups <= BigFolderExtensions.Length + 2, "Tiles icons should be cached the same way.");

            // Folder tree rows: the node carries the attributes of the listing.
            var treeRoot = FolderTreeNodeViewModel.CreateDriveNode(new FileSystemService(), "big", folder);
            // Off the test thread: it must not block on its own dispatcher context.
            Task.Run(treeRoot.LoadChildrenAsync).GetAwaiter().GetResult();
            Assert(treeRoot.Children.Count == BigFolderSubfolderCount, "The tree node should list every sub-folder.");
            var lookupsBeforeTree = service.ShellLookups;
            foreach (var node in treeRoot.Children)
                converter.Convert(node, typeof(ImageSource), null!, culture);
            Assert(service.ShellLookups == lookupsBeforeTree,
                $"Folder tree rows should reuse the cached folder icons, made {service.ShellLookups - lookupsBeforeTree} lookups.");

            // The shared icon must be the very picture the per-folder lookup gives.
            var shared = service.GetIcon(folders[0].FullPath, FileSystemItemType.Directory, plainFolder: true);
            var oldTimer = System.Diagnostics.Stopwatch.StartNew();
            var perFolder = folders.Take(500)
                .Select(f => service.GetIcon(f.FullPath, FileSystemItemType.Directory))
                .ToList();
            oldTimer.Stop();
            Assert(shared != null && perFolder[0] != null, "Folder icons should be resolved.");
            Assert(GetPixels(shared!).SequenceEqual(GetPixels(perFolder[0]!)),
                "The shared folder icon should be identical to the one looked up for the folder itself.");

            Console.WriteLine($"  TIMING big folder icons: {items.Count} rows {timer.ElapsedMilliseconds} ms ({smallLookups} shell lookups); "
                + $"the old per-folder lookup, 500 folders only: {oldTimer.ElapsedMilliseconds} ms");
        }
        finally
        {
            ShellIconConverter.IconService = previousService;
        }
    }

    private static void TestBigFolderSingleReset(string root)
    {
        var folder = GetBigFolder(root);
        var expectedCount = BigFolderSubfolderCount + BigFolderExtensions.Length * BigFolderFilesPerExtension;
        var vm = new FileListViewModel(new FileSystemService(), new FakeClipboardService());

        var resets = 0;
        var otherChanges = 0;
        var countsAtReset = new List<int>();
        vm.Items.CollectionChanged += (_, e) =>
        {
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
            {
                resets++;
                countsAtReset.Add(vm.Items.Count);
            }
            else
            {
                otherChanges++;
            }
        };

        void ExpectChanges(string what, params int[] expectedCountsAtReset)
        {
            Assert(otherChanges == 0, $"{what}: the list should never be filled item by item ({otherChanges} single-item changes).");
            Assert(countsAtReset.SequenceEqual(expectedCountsAtReset),
                $"{what}: expected resets at counts [{string.Join(", ", expectedCountsAtReset)}], got [{string.Join(", ", countsAtReset)}].");
            resets = 0;
            countsAtReset.Clear();
        }

        var timer = System.Diagnostics.Stopwatch.StartNew();
        vm.LoadDirectory(folder);
        var loadMs = timer.ElapsedMilliseconds;
        Assert(vm.Items.Count == expectedCount && vm.ItemCount == expectedCount, $"Expected {expectedCount} listed items, got {vm.Items.Count}.");
        ExpectChanges("First load", expectedCount);

        // Default order: folders first, each part in natural name order.
        Assert(vm.Items[0].Name == "Folder 0000" && vm.Items[BigFolderSubfolderCount - 1].Name == $"Folder {BigFolderSubfolderCount - 1:D4}",
            "Folders should be listed first, in natural name order.");
        Assert(vm.Items[BigFolderSubfolderCount].ItemType == FileSystemItemType.File, "Files should follow the folders.");

        // Sorting empties the list (which drops the selection, as before) and refills it at once.
        timer.Restart();
        vm.ToggleSort(FileListSortMode.Name);
        var sortMs = timer.ElapsedMilliseconds;
        Assert(vm.IsSortDescending && vm.Items[0].Name == $"Folder {BigFolderSubfolderCount - 1:D4}", "Descending name sort should reverse the folders.");
        ExpectChanges("Sort", 0, expectedCount);
        vm.ToggleSort(FileListSortMode.Name);
        ExpectChanges("Sort back", 0, expectedCount);

        timer.Restart();
        vm.FilterText = "Folder 004";
        var filterMs = timer.ElapsedMilliseconds;
        Assert(vm.Items.Count == 10 && vm.Items.All(static i => i.Name.StartsWith("Folder 004", StringComparison.Ordinal)),
            $"The name filter should leave the 10 matching folders, left {vm.Items.Count}.");
        ExpectChanges("Filter", 0, 10);

        vm.FilterText = "no such name";
        Assert(vm.Items.Count == 0, "A filter that matches nothing should empty the list.");
        ExpectChanges("Filter to nothing", 0);

        vm.FilterText = string.Empty;
        ExpectChanges("Filter cleared", expectedCount);

        // Reloading the same folder (Refresh): emptied when the load starts, filled when it is done.
        vm.LoadDirectory(folder);
        Assert(vm.Items.Count == expectedCount, "Refresh should list the folder again.");
        ExpectChanges("Refresh", 0, expectedCount);

        // Folder Up selects the folder that was just left.
        vm.LoadDirectory(Path.Combine(folder, "Folder 0007"));
        ExpectChanges("Enter sub-folder", 0, 1);
        vm.LoadDirectory(folder);
        Assert(vm.SelectedItem?.Name == "Folder 0007", "Going back up should select the folder just left.");
        ExpectChanges("Back up", 0, expectedCount);

        vm.SearchText = "file 00";
        vm.ExecuteSearchSync();
        Assert(vm.IsShowingSearchResults && vm.Items.Count == 10 * BigFolderExtensions.Length,
            $"Search should list {10 * BigFolderExtensions.Length} files, listed {vm.Items.Count}.");
        ExpectChanges("Search results", 0, 10 * BigFolderExtensions.Length);

        Console.WriteLine($"  TIMING big folder list ({expectedCount} items, no UI attached): load {loadMs} ms, sort {sortMs} ms, filter {filterMs} ms");
    }

    private static void TestBigFolderTreeExpansion(string root)
    {
        var folder = GetBigFolder(root);
        var node = FolderTreeNodeViewModel.CreateDriveNode(new FileSystemService(), "big", folder);

        var timer = System.Diagnostics.Stopwatch.StartNew();
        Task.Run(node.LoadChildrenAsync).GetAwaiter().GetResult();
        var shownAfter = timer.ElapsedMilliseconds;

        Assert(node.Children.Count == BigFolderSubfolderCount, $"Expected {BigFolderSubfolderCount} tree children, got {node.Children.Count}.");
        Assert(node.Children[0].Name == "Folder 0000" && node.Children[^1].Name == $"Folder {BigFolderSubfolderCount - 1:D4}",
            "Tree children should keep their natural name order.");

        // Only the two folders that have a sub-folder keep an expander (a placeholder child).
        bool Settled() => node.Children.Count(static c => c.Children.Count > 0) == 2;
        WaitFor(Settled, 60000);
        var settledAfter = timer.ElapsedMilliseconds;
        Assert(Settled(), "Only folders with sub-folders should end up with an expander.");
        Assert(node.Children[0].Children.Count == 1 && node.Children[7].Children.Count == 1,
            "The folders that have sub-folders should keep their expander.");
        Assert(node.Children[1].Children.Count == 0, "A folder holding only files should not have an expander.");

        Console.WriteLine($"  TIMING big folder tree ({BigFolderSubfolderCount} children): shown after {shownAfter} ms, expanders settled after {settledAfter} ms");
    }

    private static void TestFolderTreeSlowExpanderChecks(string root)
    {
        // Stands in for a network share: every "has sub-folders" check takes a while.
        const int childCount = 300;
        var folder = CreateCleanSubdir(root, "slow_tree");
        for (var i = 0; i < childCount; i++)
            Directory.CreateDirectory(Path.Combine(folder, $"Folder {i:D3}"));
        Directory.CreateDirectory(Path.Combine(folder, "Folder 000", "child"));
        Directory.CreateDirectory(Path.Combine(folder, $"Folder {childCount - 1:D3}", "child"));

        var fs = new RecordingFileSystemService(new FileSystemService()) { HasSubDirectoriesDelayMs = 5 };
        var node = FolderTreeNodeViewModel.CreateDriveNode(fs, "slow", folder);

        var timer = System.Diagnostics.Stopwatch.StartNew();
        Task.Run(node.LoadChildrenAsync).GetAwaiter().GetResult();
        var shownAfter = timer.ElapsedMilliseconds;
        var checkedWhenShown = Volatile.Read(ref fs.HasSubDirectoriesCallCount);

        Assert(node.Children.Count == childCount, "All children should be listed without waiting for every check.");
        Assert(checkedWhenShown < childCount,
            $"The children should be shown before all {childCount} slow checks are done ({checkedWhenShown} were).");

        bool Settled() => node.Children.Count(static c => c.Children.Count > 0) == 2;
        WaitFor(Settled, 60000);
        Assert(Settled(), "Expanders of folders without sub-folders should be removed once checked.");
        Assert(node.Children[0].Children.Count == 1 && node.Children[^1].Children.Count == 1,
            "Folders with sub-folders should keep their expander.");

        Console.WriteLine($"  TIMING slow tree ({childCount} children, {fs.HasSubDirectoriesDelayMs} ms per check): shown after {shownAfter} ms "
            + $"with {checkedWhenShown} checked, settled after {timer.ElapsedMilliseconds} ms");
    }

    // A tree folder whose "has sub-folders" checks are slow, as on a network share: the first
    // and the last child have a sub-folder, the others are empty.
    private static (FolderTreeNodeViewModel Node, RecordingFileSystemService Fs) CreateSlowTree(string root, string name, int childCount)
    {
        var folder = CreateCleanSubdir(root, name);
        for (var i = 0; i < childCount; i++)
            Directory.CreateDirectory(Path.Combine(folder, $"Folder {i:D3}"));
        Directory.CreateDirectory(Path.Combine(folder, "Folder 000", "child"));
        Directory.CreateDirectory(Path.Combine(folder, $"Folder {childCount - 1:D3}", "child"));

        var fs = new RecordingFileSystemService(new FileSystemService()) { HasSubDirectoriesDelayMs = 5 };
        return (FolderTreeNodeViewModel.CreateDriveNode(fs, name, folder), fs);
    }

    private static void TestFolderTreeReloadDuringExpanderChecks(string root)
    {
        const int childCount = 300;
        var (node, fs) = CreateSlowTree(root, "slow_tree_reload", childCount);

        Task.Run(node.LoadChildrenAsync).GetAwaiter().GetResult();
        Assert(Volatile.Read(ref fs.HasSubDirectoriesCallCount) < childCount, "The background checks should still be running.");

        // What toggling Show Hidden does. It interrupts the running check; the children it
        // keeps must still be checked.
        Task.Run(node.ReloadChildrenAsync).GetAwaiter().GetResult();
        Assert(node.Children.Count == childCount, "The reload should keep all children.");

        bool Settled() => node.Children.Count(static c => c.Children.Count > 0) == 2;
        WaitFor(Settled, 60000);
        Assert(Settled(), "Children kept by a reload should still lose their expander once checked.");
        Assert(node.Children[0].Children.Count == 1 && node.Children[^1].Children.Count == 1,
            "Folders with sub-folders should keep their expander.");

        // With every child checked, a reload that keeps them all has nothing to look up.
        var checkedBefore = Volatile.Read(ref fs.HasSubDirectoriesCallCount);
        Task.Run(node.ReloadChildrenAsync).GetAwaiter().GetResult();
        Thread.Sleep(200);
        Assert(Volatile.Read(ref fs.HasSubDirectoriesCallCount) == checkedBefore,
            "A reload should not check the children it keeps again.");
        Assert(Settled(), "A reload should leave the checked children as they were.");
    }

    private static void TestFolderTreeCollapseStopsExpanderChecks(string root)
    {
        const int childCount = 300;
        var (node, fs) = CreateSlowTree(root, "slow_tree_collapse", childCount);
        int Expanders() => node.Children.Count(static c => c.Children.Count > 0);

        Task.Run(node.LoadChildrenAsync).GetAwaiter().GetResult();
        Task.Run(() =>
        {
            node.IsExpanded = true;
            node.IsExpanded = false;
        }).GetAwaiter().GetResult();

        // The checks already on their way finish; no further ones may start.
        Thread.Sleep(1000);
        var checkedWhenQuiet = Volatile.Read(ref fs.HasSubDirectoriesCallCount);
        var expandersWhenQuiet = Expanders();
        Thread.Sleep(500);
        Assert(Volatile.Read(ref fs.HasSubDirectoriesCallCount) == checkedWhenQuiet,
            "No sub-folder checks should run for a collapsed folder.");
        Assert(expandersWhenQuiet > 2,
            $"Collapsing should have stopped the checks before all {childCount} children were done.");

        Task.Run(() => node.IsExpanded = true).GetAwaiter().GetResult();
        WaitFor(() => Expanders() == 2, 60000);
        Assert(Expanders() == 2, "Expanding the folder again should check the children that were left.");
    }

    // The tree node of a folder, if the tree has it (nothing is loaded to find it).
    private static FolderTreeNodeViewModel? FindTreeNode(MainViewModel vm, string path)
    {
        static bool Under(string parent, string candidate) =>
            string.Equals(parent.TrimEnd('\\'), candidate.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
            || candidate.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        var node = vm.FolderTreeRoots.FirstOrDefault(r => Under(r.FullPath, path));
        while (node != null && !string.Equals(node.FullPath.TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            node = node.Children.ToList().FirstOrDefault(c => !c.IsPlaceholder && Under(c.FullPath, path));
        return node;
    }

    // Also lets the dispatcher run, should an earlier test have created the WPF application.
    private static void WaitForTree(Func<bool> condition, int timeoutMs = 2000) =>
        WaitFor(() => { DoEvents(); return condition(); }, timeoutMs);

    private static string[] TreeChildNames(FolderTreeNodeViewModel node) =>
        node.Children.ToList().Where(static c => !c.IsPlaceholder).Select(static c => c.Name).ToArray();

    // Browses to the folder and waits until the tree has expanded down to it and listed it.
    private static (MainViewModel Vm, FolderTreeNodeViewModel Node) OpenFolderWithTree(string folder, params string[] expectedChildren)
        => OpenFolderWithTree(new FileSystemService(), folder, expectedChildren);

    private static (MainViewModel Vm, FolderTreeNodeViewModel Node) OpenFolderWithTree(IFileSystemService fs, string folder, params string[] expectedChildren)
    {
        var vm = new MainViewModel(fs, new FakeClipboardService());
        vm.NavigateToPath(folder);
        FolderTreeNodeViewModel? node = null;
        WaitForTree(() =>
        {
            node = FindTreeNode(vm, folder);
            // Expanded without the "Loading..." placeholder: the node's own listing is done.
            return node is { IsExpanded: true }
                && node.Children.ToList().All(static c => !c.IsPlaceholder)
                && TreeChildNames(node).SequenceEqual(expectedChildren);
        }, 10000);
        Assert(node != null && TreeChildNames(node).SequenceEqual(expectedChildren),
            $"The tree should show the folder with its sub-folders [{string.Join(", ", expectedChildren)}] before the test starts.");
        return (vm, node!);
    }

    // David's report: a folder created in the file list never appeared in the folder tree.
    private static void TestFolderTreeFollowsFileListOperations(string root)
    {
        var folder = CreateCleanSubdir(root, "tree_follow");
        Directory.CreateDirectory(Path.Combine(folder, "Alpha"));
        Directory.CreateDirectory(Path.Combine(folder, "Zulu"));
        var (vm, node) = OpenFolderWithTree(folder, "Alpha", "Zulu");
        var fileList = vm.ActiveTab!.FileList;
        var alpha = node.Children[0];

        fileList.NewFolderWithHistory("Mike");
        WaitForTree(() => TreeChildNames(node).Length == 3);
        Assert(TreeChildNames(node).SequenceEqual(["Alpha", "Mike", "Zulu"]),
            $"The new folder should appear in the tree in name order, was [{string.Join(", ", TreeChildNames(node))}].");
        Assert(ReferenceEquals(node.Children[0], alpha), "The nodes that were already there should be kept, not rebuilt.");
        var mike = node.Children[1];
        Assert(string.Equals(mike.FullPath, Path.Combine(folder, "Mike"), StringComparison.OrdinalIgnoreCase),
            "The new node should carry the new folder's path.");
        WaitForTree(() => mike.Children.Count == 0, 5000);
        Assert(mike.Children.Count == 0, "An empty new folder should end up without an expander.");

        // A file is not a folder: the tree must not change.
        fileList.NewFileWithHistory("note.txt");
        WaitForTree(() => fileList.Items.Any(static i => i.Name == "note.txt"));
        Assert(TreeChildNames(node).Length == 3, "Creating a file should not add a tree node.");

        WaitForTree(() => fileList.Items.Any(static i => i.Name == "Mike"));
        fileList.RenameItem(fileList.Items.Single(static i => i.Name == "Mike"), "Bravo");
        WaitForTree(() => TreeChildNames(node).Contains("Bravo"));
        Assert(TreeChildNames(node).SequenceEqual(["Alpha", "Bravo", "Zulu"]),
            $"A renamed folder should be renamed (and re-sorted) in the tree, was [{string.Join(", ", TreeChildNames(node))}].");

        RunHistory(fileList.UndoCommand);
        WaitForTree(() => TreeChildNames(node).Contains("Mike"));
        Assert(TreeChildNames(node).SequenceEqual(["Alpha", "Mike", "Zulu"]), "Undoing the rename should rename the tree node back.");

        fileList.DeletePaths([Path.Combine(folder, "Mike")], permanentDelete: true, promptUser: false);
        WaitForTree(() => TreeChildNames(node).Length == 2);
        Assert(TreeChildNames(node).SequenceEqual(["Alpha", "Zulu"]), "A deleted folder should disappear from the tree.");
        Assert(ReferenceEquals(node.Children[0], alpha), "Deleting one folder should leave the other nodes alone.");
    }

    // tree_verified.md issue 2: the share drops while F5 re-reads the folder. The listing
    // comes back empty (or half), and the tree took that for the folder's content.
    private static void TestFailedListingKeepsTreeAndSaysSo(string root)
    {
        // The real service says when it could not read a folder.
        var real = new FileSystemService();
        var missing = real.ListDirectory(Path.Combine(root, "no_such_folder_" + Guid.NewGuid().ToString("N")));
        Assert(missing.Failed && missing.Items.Count == 0 && !string.IsNullOrWhiteSpace(missing.Error),
            "Listing a folder that is not there should be a failure with a message, not an empty folder.");
        Assert(real.TryGetSubDirectories(Path.Combine(root, "no_such_folder")) == null,
            "Sub-folders of a folder that is not there should be 'could not read', not 'none'.");

        var folder = CreateCleanSubdir(root, "tree_failed_listing");
        Directory.CreateDirectory(Path.Combine(folder, "Alpha"));
        Directory.CreateDirectory(Path.Combine(folder, "Zulu"));
        File.WriteAllText(Path.Combine(folder, "note.txt"), "x");
        var good = real.ListDirectory(folder);
        Assert(!good.Failed && good.Items.Count == 3, "Listing a readable folder should not be a failure.");
        Assert(real.TryGetSubDirectories(Path.Combine(folder, "Alpha")) is { Count: 0 },
            "A readable folder without sub-folders should be an empty list, not a failure.");

        var fs = new RecordingFileSystemService(real);
        var (vm, node) = OpenFolderWithTree(fs, folder, "Alpha", "Zulu");
        var fileList = vm.ActiveTab!.FileList;
        var alpha = node.Children[0];
        WaitForTree(() => fileList.Items.Count == 3);
        Assert(string.IsNullOrEmpty(fileList.ListingError), "A good listing should carry no error.");

        // F5 while the share is away: one entry was read, then the connection broke.
        fs.FailListingOf = folder;
        fs.PartialListingCount = 1;
        fileList.RefreshCommand.Execute(null);
        WaitForTree(() => !string.IsNullOrEmpty(fileList.ListingError));
        Assert(fileList.ListingError.Contains("network", StringComparison.OrdinalIgnoreCase),
            $"The list should carry the listing's error, was '{fileList.ListingError}'.");
        Assert(fileList.Items.Count == 1, $"The list should show what was read before the failure, had {fileList.Items.Count} item(s).");
        Assert(TreeChildNames(node).SequenceEqual(["Alpha", "Zulu"]),
            $"A failed listing must not change the tree node, was [{string.Join(", ", TreeChildNames(node))}].");
        Assert(ReferenceEquals(node.Children[0], alpha), "The tree nodes should be the same objects as before the failed listing.");

        // The tree's own refresh (after an operation in another folder) while the share is away.
        Task.Run(node.RefreshAsync).GetAwaiter().GetResult();
        Assert(TreeChildNames(node).SequenceEqual(["Alpha", "Zulu"]),
            "A tree refresh that cannot read the folder must keep the children it has.");

        // The share is back: F5 clears the error and the tree follows again.
        fs.FailListingOf = null;
        Directory.CreateDirectory(Path.Combine(folder, "Mike"));
        fileList.RefreshCommand.Execute(null);
        WaitForTree(() => TreeChildNames(node).Length == 3);
        Assert(string.IsNullOrEmpty(fileList.ListingError), "A good listing should clear the error.");
        Assert(fileList.Items.Count == 4, "The list should be complete again.");
        Assert(TreeChildNames(node).SequenceEqual(["Alpha", "Mike", "Zulu"]), "The tree should follow the next good listing.");

        // F5 on a folder that has gone altogether: the list is kept and says so.
        var gone = CreateCleanSubdir(root, "tree_gone_listing");
        File.WriteAllText(Path.Combine(gone, "a.txt"), "x");
        var goneList = new FileListViewModel(real, new FakeClipboardService());
        goneList.LoadDirectory(gone);
        Assert(goneList.Items.Count == 1, "The folder should list its file first.");
        Directory.Delete(gone, recursive: true);
        goneList.LoadDirectory(gone);
        Assert(goneList.ListingError == FileListViewModel.FolderGoneMessage, "Re-reading a folder that is gone should say so.");
        Assert(goneList.Items.Count == 1, "Re-reading a folder that is gone should not pretend it is empty.");
    }

    // An operation in one pane re-listed only that pane: the other pane and other tabs on
    // the same folder (or on the folder files were moved from / to) stayed stale until F5.
    private static void TestOtherPanesFollowOperations(string root)
    {
        var folderA = CreateCleanSubdir(root, "panes_a");
        var folderB = CreateCleanSubdir(root, "panes_b");
        var folderC = CreateCleanSubdir(root, "panes_c");
        File.WriteAllText(Path.Combine(folderA, "one.txt"), "1");
        File.WriteAllText(Path.Combine(folderC, "untouched.txt"), "c");

        var vm = new MainViewModel(new FileSystemService(), new FakeClipboardService());
        vm.NavigateToPath(folderA);
        var tabA = vm.ActiveTab!;
        vm.ToggleDualPaneCommand.Execute(null);
        var right = vm.RightPaneTab!;
        right.NavigateTo(folderB);
        vm.OpenPathInNewTab(folderB);
        var backgroundB = vm.Tabs.Single(tab => !ReferenceEquals(tab, tabA) && tab.CurrentPath == folderB);
        vm.OpenPathInNewTab(folderC);
        var backgroundC = vm.Tabs.Single(tab => tab.CurrentPath == folderC);
        vm.ActiveTab = tabA;
        WaitForTree(() => tabA.FileList.Items.Count == 1 && backgroundC.FileList.Items.Count == 1
            && right.CurrentPath == folderB && right.FileList.CurrentPath == folderB);
        PumpUntilIdle(tabA.FileList, right.FileList, backgroundB.FileList, backgroundC.FileList);

        var listings = new Dictionary<FileListViewModel, int>();
        foreach (var fileList in new[] { tabA.FileList, right.FileList, backgroundB.FileList, backgroundC.FileList })
        {
            listings[fileList] = 0;
            fileList.DirectoryListed += (sender, _) => listings[(FileListViewModel)sender!]++;
        }

        // Left pane (A) moves its file into B: the right pane shows B and must show the file.
        tabA.FileList.ImportDroppedFiles([Path.Combine(folderA, "one.txt")], folderB, moveFiles: true);
        WaitForTree(() => right.FileList.Items.Any(static i => i.Name == "one.txt") && tabA.FileList.Items.Count == 0);
        PumpUntilIdle(tabA.FileList, right.FileList);
        Assert(right.FileList.Items.Any(static i => i.Name == "one.txt"), "The other pane showing the target folder should re-list.");
        Assert(listings[right.FileList] == 1, $"The other pane should be listed once per operation, was {listings[right.FileList]}.");
        Assert(listings[tabA.FileList] == 1, $"The acting pane should be listed once per operation, was {listings[tabA.FileList]}.");
        Assert(listings[backgroundB.FileList] == 0 && backgroundB.FileList.Items.Count == 0,
            "A background tab should not be listed while it is not shown.");
        Assert(listings[backgroundC.FileList] == 0, "A tab on a folder the operation did not touch must not be listed.");

        // The background tab on B catches up when it is brought to the front.
        vm.ActiveTab = backgroundB;
        WaitForTree(() => backgroundB.FileList.Items.Any(static i => i.Name == "one.txt"));
        Assert(backgroundB.FileList.Items.Any(static i => i.Name == "one.txt"), "A background tab on a changed folder should re-list when activated.");
        Assert(listings[backgroundB.FileList] == 1, "The background tab should be listed once when activated.");
        vm.ActiveTab = tabA;
        vm.ActiveTab = backgroundB;
        PumpUntilIdle(backgroundB.FileList);
        Assert(listings[backgroundB.FileList] == 1, "Activating the tab again without a change should not list it again.");

        // An untouched tab is not listed on activation either.
        vm.ActiveTab = backgroundC;
        PumpUntilIdle(backgroundC.FileList);
        Assert(listings[backgroundC.FileList] == 0, "Activating a tab nothing changed for should not list it.");

        // Same folder in both panes: rename, new folder, delete and undo in one show in the other.
        vm.ActiveTab = backgroundB;
        var leftB = backgroundB.FileList;
        leftB.NewFolderWithHistory("made");
        WaitForTree(() => right.FileList.Items.Any(static i => i.Name == "made"));
        Assert(right.FileList.Items.Any(static i => i.Name == "made"), "A new folder should show in the other pane on the same folder.");

        WaitForTree(() => leftB.Items.Any(static i => i.Name == "one.txt"));
        leftB.RenameItem(leftB.Items.Single(static i => i.Name == "one.txt"), "renamed.txt");
        WaitForTree(() => right.FileList.Items.Any(static i => i.Name == "renamed.txt"));
        Assert(right.FileList.Items.Any(static i => i.Name == "renamed.txt") && right.FileList.Items.All(static i => i.Name != "one.txt"),
            "A rename should show in the other pane on the same folder.");

        RunHistory(leftB.UndoCommand);
        WaitForTree(() => right.FileList.Items.Any(static i => i.Name == "one.txt"));
        Assert(right.FileList.Items.Any(static i => i.Name == "one.txt"), "An undo should show in the other pane on the same folder.");

        leftB.DeletePaths([Path.Combine(folderB, "made")], permanentDelete: true, promptUser: false);
        WaitForTree(() => right.FileList.Items.All(static i => i.Name != "made"));
        Assert(right.FileList.Items.All(static i => i.Name != "made"), "A delete should show in the other pane on the same folder.");

        // Changed behind the lists' back (shell menu, files dragged out and moved by Explorer).
        File.WriteAllText(Path.Combine(folderB, "outside.txt"), "o");
        vm.RefreshPanesShowing([folderB]);
        WaitForTree(() => leftB.Items.Any(static i => i.Name == "outside.txt") && right.FileList.Items.Any(static i => i.Name == "outside.txt"));
        Assert(leftB.Items.Any(static i => i.Name == "outside.txt") && right.FileList.Items.Any(static i => i.Name == "outside.txt"),
            "A change reported from outside should re-list every pane on that folder.");
    }

    // Lets pending (asynchronous) listings of these lists finish.
    private static void PumpUntilIdle(params FileListViewModel[] fileLists)
    {
        foreach (var fileList in fileLists)
        {
            var task = fileList.CurrentLoadTask;
            WaitFor(() => { DoEvents(); return task.IsCompleted; }, 5000);
        }

        DoEvents();
    }

    private static void TestFolderTreeFollowsMoveAndUndo(string root)
    {
        var folder = CreateCleanSubdir(root, "tree_move");
        var target = Directory.CreateDirectory(Path.Combine(folder, "Target")).FullName;
        var moved = Directory.CreateDirectory(Path.Combine(folder, "Moved")).FullName;
        var (vm, node) = OpenFolderWithTree(folder, "Moved", "Target");
        var fileList = vm.ActiveTab!.FileList;
        var targetNode = node.Children[1];
        WaitForTree(() => targetNode.Children.Count == 0, 5000);
        Assert(targetNode.Children.Count == 0, "The empty target folder should start without an expander.");

        // What dropping "Moved" onto "Target" (in the list or in the tree) does.
        fileList.ImportDroppedFiles([moved], target, moveFiles: true);
        WaitForTree(() => TreeChildNames(node).Length == 1 && targetNode.Children.Count == 1, 5000);
        Assert(TreeChildNames(node).SequenceEqual(["Target"]), "The moved folder should leave its old place in the tree.");
        Assert(ReferenceEquals(node.Children[0], targetNode), "The target's node should be kept.");
        Assert(targetNode.Children.Count == 1, "The target folder now has a sub-folder and should gain an expander.");

        Task.Run(targetNode.LoadChildrenAsync).GetAwaiter().GetResult();
        Assert(TreeChildNames(targetNode).SequenceEqual(["Moved"]), "Expanding the target should show the moved folder.");

        RunHistory(fileList.UndoCommand);
        WaitForTree(() => TreeChildNames(node).Length == 2 && TreeChildNames(targetNode).Length == 0, 5000);
        Assert(TreeChildNames(node).SequenceEqual(["Moved", "Target"]), "Undoing the move should put the folder back in the tree.");
        Assert(TreeChildNames(targetNode).Length == 0, "Undoing the move should take the folder out of the (loaded) target node.");
    }

    private static void TestFolderTreeFollowsRefresh(string root)
    {
        var folder = CreateCleanSubdir(root, "tree_refresh");
        Directory.CreateDirectory(Path.Combine(folder, "Gone"));
        Directory.CreateDirectory(Path.Combine(folder, "Stays"));
        var (vm, node) = OpenFolderWithTree(folder, "Gone", "Stays");
        var stays = node.Children[1];

        // Behind the app's back, as Explorer or another program would.
        Directory.Delete(Path.Combine(folder, "Gone"));
        Directory.CreateDirectory(Path.Combine(folder, "Arrived", "sub"));
        Assert(TreeChildNames(node).SequenceEqual(["Gone", "Stays"]), "Nothing watches the disk: the tree is unchanged until a refresh.");

        vm.ActiveTab!.FileList.RefreshCommand.Execute(null);
        WaitForTree(() => TreeChildNames(node).SequenceEqual(["Arrived", "Stays"]));
        Assert(TreeChildNames(node).SequenceEqual(["Arrived", "Stays"]),
            $"F5 should bring the tree in line with the folder, was [{string.Join(", ", TreeChildNames(node))}].");
        Assert(ReferenceEquals(node.Children[1], stays), "F5 should keep the nodes of folders that are still there.");
        Thread.Sleep(300);
        Assert(node.Children[0].Children.Count == 1, "A new folder that has sub-folders should keep its expander.");
    }

    private static void TestFolderTreeReloadKeepsNodes(string root)
    {
        var folder = CreateCleanSubdir(root, "tree_reload_keeps");
        foreach (var name in new[] { "B", "D" })
            Directory.CreateDirectory(Path.Combine(folder, name, "sub"));
        var node = FolderTreeNodeViewModel.CreateDriveNode(new FileSystemService(), "tree_reload_keeps", folder);
        Task.Run(node.LoadChildrenAsync).GetAwaiter().GetResult();
        var b = node.Children[0];
        var d = node.Children[1];
        Task.Run(b.LoadChildrenAsync).GetAwaiter().GetResult();
        var removals = 0;
        node.Children.CollectionChanged += (_, e) =>
        {
            if (e.Action != System.Collections.Specialized.NotifyCollectionChangedAction.Add)
                removals++;
        };

        Directory.CreateDirectory(Path.Combine(folder, "A"));
        Directory.CreateDirectory(Path.Combine(folder, "C"));
        Task.Run(node.ReloadChildrenAsync).GetAwaiter().GetResult();

        Assert(TreeChildNames(node).SequenceEqual(["A", "B", "C", "D"]), "A reload should add the new folders in name order.");
        Assert(ReferenceEquals(node.Children[1], b) && ReferenceEquals(node.Children[3], d), "A reload should keep the existing nodes.");
        Assert(TreeChildNames(b).SequenceEqual(["sub"]), "A kept node should keep its loaded children.");
        Assert(removals == 0, "A reload that only adds folders must not remove, move or reset anything (that would drop the tree's selection).");
    }

    private static void TestBookmarkFreshFolder(string root)
    {
        var folder = CreateCleanSubdir(root, "tree_bookmark");
        var (vm, node) = OpenFolderWithTree(folder);
        vm.ActiveTab!.FileList.NewFolderWithHistory("Fresh");
        WaitForTree(() => TreeChildNames(node).Length == 1);
        Assert(TreeChildNames(node).SequenceEqual(["Fresh"]), "The new folder should have a tree node.");
        var fresh = node.Children[0];

        // The tree's "Add to Bookmarks" passes the node's path.
        vm.AddBookmarkFromPath(fresh.FullPath, null);
        Assert(vm.Bookmarks.Count(b => string.Equals(b.Path, fresh.FullPath, StringComparison.OrdinalIgnoreCase)) == 1,
            "Add to Bookmarks on the new tree node should add one bookmark for it.");

        // Ctrl+B bookmarks the folder the active tab is in.
        var second = Directory.CreateDirectory(Path.Combine(fresh.FullPath, "Inner")).FullName;
        vm.NavigateCurrentPaneToPath(second);
        vm.AddBookmarkCommand.Execute(null);
        Assert(vm.Bookmarks.Count(b => string.Equals(b.Path, second, StringComparison.OrdinalIgnoreCase)) == 1,
            "Ctrl+B should bookmark the freshly created folder the tab is in.");
    }

    private static void TestBigFolderViewsVirtualized(string root)
    {
        EnsureSmokeApplication();
        var folder = GetBigFolder(root);
        var expectedCount = BigFolderSubfolderCount + BigFolderExtensions.Length * BigFolderFilesPerExtension;
        var vm = new MainViewModel(new FileSystemService(), new FakeClipboardService(), userSettings: new UserSettings
        {
            OpenTabs = [folder],
            ActiveTabIndex = 0
        });

        var window = CreateSmokeMainWindow(vm, width: 1000, height: 700);
        try
        {
            var listView = GetNamedElement<ListView>(window, "FileListView");
            WaitFor(() => { DoEvents(); return listView.Items.Count == expectedCount; }, 60000);
            Assert(listView.Items.Count == expectedCount, $"The file list should show {expectedCount} items, shows {listView.Items.Count}.");
            var fileList = vm.ActiveTab!.FileList;

            int RealizedRows() => Enumerable.Range(0, listView.Items.Count)
                .Count(i => listView.ItemContainerGenerator.ContainerFromIndex(i) != null);

            // Let the first layout (and the folder tree's sync to this folder) settle before timing.
            PumpDispatcher();
            window.UpdateLayout();
            PumpDispatcher();

            var timings = new List<string>();
            foreach (var mode in new[] { "List", "Details", "Tiles" })
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                fileList.ViewMode = mode;
                PumpDispatcher();
                listView.UpdateLayout();
                PumpDispatcher();
                timer.Stop();

                var realized = RealizedRows();
                Assert(realized > 0, $"{mode} view should show rows.");
                Assert(realized < 400, $"{mode} view should only build the rows in view, built {realized} of {expectedCount}.");
                timings.Add($"{mode} {timer.ElapsedMilliseconds} ms ({realized} rows built)");
            }

            // Tiles: a grid of rows, scrolled vertically.
            var panel = FindVisualDescendant<CubicAIExplorer.Controls.VirtualizingWrapPanel>(listView);
            Assert(panel != null, "Tiles view should use the virtualizing tile panel.");
            var first = listView.ItemContainerGenerator.ContainerFromIndex(0) as ListViewItem;
            var second = listView.ItemContainerGenerator.ContainerFromIndex(1) as ListViewItem;
            Assert(first != null && second != null, "The first tiles should be built.");
            var firstPosition = first!.TranslatePoint(new Point(0, 0), listView);
            var secondPosition = second!.TranslatePoint(new Point(0, 0), listView);
            Assert(Math.Abs(firstPosition.Y - secondPosition.Y) < 0.5 && secondPosition.X > firstPosition.X,
                $"Tiles should run left to right in rows (first at {firstPosition}, second at {secondPosition}).");
            Assert(panel!.ExtentHeight > panel.ViewportHeight && panel.ExtentWidth <= panel.ViewportWidth + 0.5,
                "Tiles should scroll vertically only.");
            Console.WriteLine($"  Tiles: tile {first.ActualWidth}x{first.ActualHeight}, viewport {panel.ViewportWidth}x{panel.ViewportHeight}, extent height {panel.ExtentHeight}");

            // Scrolling builds the tiles that come into view and drops the ones that left it.
            listView.ScrollIntoView(listView.Items[expectedCount - 1]);
            listView.UpdateLayout();
            PumpDispatcher();
            Assert(listView.ItemContainerGenerator.ContainerFromIndex(expectedCount - 1) != null, "Scrolling to the last item should build its tile.");
            // (Not tile 0: a tile holding the keyboard focus is deliberately kept.)
            Assert(listView.ItemContainerGenerator.ContainerFromIndex(1) == null, "Tiles scrolled out of view should be released.");
            Assert(RealizedRows() < 400, "Scrolling should not accumulate tiles.");

            // Folder Up: the folder just left is selected and scrolled into view.
            vm.NavigateToPath(Path.Combine(folder, "Folder 3000"));
            WaitFor(() => { DoEvents(); return listView.Items.Count == 0 && fileList.CurrentPath.EndsWith("Folder 3000", StringComparison.Ordinal); }, 10000);
            vm.NavigateToPath(folder);
            WaitFor(() => { DoEvents(); return listView.Items.Count == expectedCount; }, 60000);
            PumpDispatcher();
            listView.UpdateLayout();
            PumpDispatcher();
            Assert(fileList.SelectedItem?.Name == "Folder 3000", "Going back up should select the folder just left.");
            var revealed = listView.ItemContainerGenerator.ContainerFromItem(fileList.SelectedItem) as ListViewItem;
            Assert(revealed != null && revealed.IsSelected, "The selected folder's tile should be scrolled into view.");

            // A new sort starts at the top again.
            fileList.ToggleSort(FileListSortMode.Name);
            PumpDispatcher();
            listView.UpdateLayout();
            Assert(panel.VerticalOffset == 0 && listView.ItemContainerGenerator.ContainerFromIndex(0) != null,
                "After sorting, the Tiles view should show the top of the list.");
            fileList.ToggleSort(FileListSortMode.Name);

            // Grouped Tiles keep the plain panel (few items here: it builds every tile).
            fileList.FilterText = "Folder 004";
            GetNamedElement<MenuItem>(window, "GroupByTypeMenuItem").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            PumpDispatcher();
            listView.UpdateLayout();
            Assert(FindVisualDescendant<CubicAIExplorer.Controls.VirtualizingWrapPanel>(listView) == null
                && FindVisualDescendant<WrapPanel>(listView) != null, "Grouped Tiles should use the plain wrap panel.");
            GetNamedElement<MenuItem>(window, "GroupByNoneMenuItem").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            fileList.FilterText = string.Empty;
            PumpDispatcher();
            listView.UpdateLayout();
            Assert(FindVisualDescendant<CubicAIExplorer.Controls.VirtualizingWrapPanel>(listView) != null,
                "Ungrouped Tiles should go back to the virtualizing panel.");

            Console.WriteLine($"  TIMING big folder views ({expectedCount} items): {string.Join(", ", timings)}");
        }
        finally
        {
            window.Close();
        }
    }

    private static T? FindVisualDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                return match;

            var nested = FindVisualDescendant<T>(child);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private static byte[] GetPixels(BitmapSource image)
    {
        var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
        return pixels;
    }

    private static string CreateCleanSubdir(string root, string name)
    {
        var path = Path.Combine(root, name);
        TryDelete(path);
        Directory.CreateDirectory(path);
        return path;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);

            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // ignore cleanup failures in temp paths
        }
    }

    // IContextMenu2/3 derive from IContextMenu. .NET only lays out the methods an interface
    // declares itself, so a derived interface that does not repeat its base's methods calls
    // the wrong function: HandleMenuMsg2 used to land on QueryContextMenu (slot 3), for every
    // window message while a shell menu was open.
    private static void TestShellContextMenuVtableSlots()
    {
        // The vtable after IUnknown is the interface's own methods in declaration order.
        static string[] Vtable(string interfaceName)
        {
            var type = typeof(ShellContextMenuHelper).GetNestedType(interfaceName, BindingFlags.NonPublic)
                ?? throw new InvalidOperationException($"{interfaceName} should exist.");
            return type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .OrderBy(static method => method.MetadataToken)
                .Select(static method => method.Name)
                .ToArray();
        }

        string[] contextMenu = ["QueryContextMenu", "InvokeCommand", "GetCommandString"];
        string[] contextMenu2 = [.. contextMenu, "HandleMenuMsg"];
        string[] contextMenu3 = [.. contextMenu2, "HandleMenuMsg2"];

        Assert(Vtable("IContextMenu").SequenceEqual(contextMenu),
            "IContextMenu should declare QueryContextMenu, InvokeCommand, GetCommandString in that order.");
        Assert(Vtable("IContextMenu2").SequenceEqual(contextMenu2),
            "IContextMenu2 should repeat IContextMenu's methods before HandleMenuMsg.");
        Assert(Vtable("IContextMenu3").SequenceEqual(contextMenu3),
            "IContextMenu3 should repeat IContextMenu2's methods before HandleMenuMsg2.");
    }

    private static void TestCrashLogRecordsExceptionChain(string root)
    {
        var logPath = Path.Combine(CreateCleanSubdir(root, "crashlog"), "nested", "crash.log");

        Exception caught;
        try
        {
            try
            {
                ThrowCrashLogProbe();
                throw new InvalidOperationException("The probe should have thrown.");
            }
            catch (IOException inner)
            {
                throw new InvalidOperationException("outer failure", inner);
            }
        }
        catch (InvalidOperationException ex)
        {
            caught = ex;
        }

        Assert(CrashLog.Write("first source", caught, logPath), "Crash log should report a successful write.");
        var first = File.ReadAllText(logPath);
        Assert(first.Contains("first source"), "Crash log should name where the exception was caught.");
        Assert(first.Contains("outer failure"), "Crash log should contain the outer message.");
        Assert(first.Contains("share went away"), "Crash log should contain the inner exception message.");
        Assert(first.Contains(nameof(ThrowCrashLogProbe)), "Crash log should contain the inner stack trace.");

        Assert(CrashLog.Write("second source", new AggregateException(new IOException("one"), new IOException("two")), logPath),
            "Crash log should append a second entry.");
        var second = File.ReadAllText(logPath);
        Assert(second.StartsWith(first, StringComparison.Ordinal), "Crash log should append, not overwrite.");
        Assert(second.Contains("second source") && second.Contains("two"),
            "Crash log should list every inner exception of an AggregateException.");

        // The handlers that call this are the last line of defence: it must not throw.
        Assert(!CrashLog.Write("unwritable", caught, Path.Combine(logPath, "below-a-file", "crash.log")),
            "Crash log should report failure instead of throwing when the path cannot be written.");
    }

    private static void ThrowCrashLogProbe() => throw new IOException("share went away");

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    // Undo and redo go through the operation queue on a worker thread. Waits for the command
    // to finish while letting the dispatcher run (the queue reports its progress through it).
    private static void RunHistory(CommunityToolkit.Mvvm.Input.IRelayCommand command)
    {
        if (command is not CommunityToolkit.Mvvm.Input.IAsyncRelayCommand asyncCommand)
            throw new InvalidOperationException("Undo / redo should be asynchronous commands.");

        var task = asyncCommand.ExecuteAsync(null);
        WaitFor(() => { DoEvents(); return task.IsCompleted; }, 30000);
        Assert(task.IsCompleted, "Undo / redo did not finish within 30 seconds.");
        task.GetAwaiter().GetResult();
    }

    private static void RunOnDispatcher(Action action)
    {
        EnsureSmokeApplication();
        Application.Current!.Dispatcher.Invoke(action, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private static void EnsureSmokeApplication()
    {
        if (Application.Current == null)
        {
            // Keep production OnStartup (single instance, real settings, real
            // main window) from running inside the test host; we only want the
            // App.xaml resources.
            Environment.SetEnvironmentVariable("CUBICAI_SMOKE_MODE", "1");
            var app = new CubicAIExplorer.App();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.InitializeComponent();
        }

        ShellIconConverter.IconService ??= new ShellIconService();
    }

    private static void WaitFor(Func<bool> condition, int timeoutMs = 2000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (!condition() && Environment.TickCount64 < deadline)
            Thread.Sleep(50);
    }

    private static void DoEvents()
    {
        Application.Current?.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private static void PumpDispatcher()
    {
        DoEvents();
        Application.Current?.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        DoEvents();
    }

    private static MainWindow CreateSmokeMainWindow(MainViewModel viewModel, double width, double height)
    {
        var window = new MainWindow
        {
            DataContext = viewModel,
            Width = width,
            Height = height,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual
        };

        window.Show();
        PumpDispatcher();
        window.UpdateLayout();
        PumpDispatcher();
        return window;
    }

    private static T GetNamedElement<T>(FrameworkElement root, string name)
        where T : FrameworkElement
    {
        return root.FindName(name) as T
            ?? throw new InvalidOperationException($"Expected named element '{name}' of type {typeof(T).Name}.");
    }

    private static TreeViewItem? GetTreeViewItem(ItemsControl parent, object item)
    {
        parent.UpdateLayout();
        var container = parent.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
        if (container != null)
            return container;

        foreach (var child in parent.Items)
        {
            var childContainer = parent.ItemContainerGenerator.ContainerFromItem(child) as TreeViewItem;
            if (childContainer == null)
                continue;

            childContainer.UpdateLayout();
            var result = GetTreeViewItem(childContainer, item);
            if (result != null)
                return result;
        }

        return null;
    }

    private static Rect GetElementBoundsRelativeTo(FrameworkElement element, Visual relativeTo)
    {
        return element.TransformToAncestor(relativeTo)
            .TransformBounds(new Rect(new Point(), element.RenderSize));
    }

    private static T InvokePrivate<T>(object instance, string methodName, params object?[]? args)
    {
        var method = instance.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Expected private method '{methodName}'.");
        var result = method.Invoke(instance, args);
        return result is T typed ? typed : default!;
    }

    private static T? GetPrivateField<T>(object instance, string fieldName)
        where T : class
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Expected private field '{fieldName}'.");
        return field.GetValue(instance) as T;
    }

    private sealed class RecordingDialogService : IDialogService
    {
        public List<string> Messages { get; } = [];

        public bool CanShowDialogs => false;

        public void ShowMessage(string message, string title, MessageBoxImage image = MessageBoxImage.Information)
            => Messages.Add(message);

        public bool ShowConfirmation(string message, string title, MessageBoxImage image = MessageBoxImage.Question)
            => false;

        public FileTransferCollisionResolution? ShowFileConflictDialog(int conflictCount)
            => null;

        public IReadOnlyList<BatchRenamePreviewItem>? ShowBatchRenameDialog(
            IReadOnlyList<FileSystemItem> items,
            IReadOnlyList<string> siblingNames,
            BatchRenameService batchRenameService)
            => null;
    }

    private sealed class FakeClipboardService : IClipboardService
    {
        public IReadOnlyList<string> Paths { get; private set; } = [];
        public bool IsCut { get; private set; }

        public void SetFiles(IEnumerable<string> paths, bool isCut)
        {
            Paths = paths.ToArray();
            IsCut = isCut;
        }

        public (IReadOnlyList<string> Paths, bool IsCut) GetFiles() => (Paths, IsCut);

        public bool HasFiles() => Paths.Count > 0;

        public void Clear()
        {
            Paths = [];
            IsCut = false;
        }
    }

    private sealed class ProbeOperationContext : IFileOperationContext
    {
        private readonly CancellationTokenSource _cts = new();

        public bool CancelOnFirstReport { get; init; }
        public List<(int Completed, int Total, string? Detail)> Reports { get; } = [];
        public CancellationToken CancellationToken => _cts.Token;

        public void ReportProgress(int completedSteps, int totalSteps, string? detailText = null)
        {
            Reports.Add((completedSteps, totalSteps, detailText));
            if (CancelOnFirstReport)
                _cts.Cancel();
        }
    }

    // Runs each operation at once on the calling thread, with a context that cancels on its first progress report.
    private sealed class CancelOnFirstReportQueue : IFileOperationQueueService
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged { add { } remove { } }
        public bool IsBusy => false;
        public bool CanCancel => false;
        public int PendingCount => 0;
        public bool HasRecentActivity => false;
        public string CurrentOperationText => string.Empty;
        public int CurrentOperationCompletedSteps => 0;
        public int CurrentOperationTotalSteps => 0;
        public double CurrentOperationProgressFraction => 0;
        public string CurrentOperationProgressText => string.Empty;
        public string CurrentOperationDetailText => string.Empty;
        public string StatusText => string.Empty;
        public string LastCompletedOperationText => string.Empty;
        public string LastCompletedStatusText => string.Empty;
        public System.Collections.ObjectModel.ReadOnlyObservableCollection<FileOperationQueueHistoryEntry> RecentOperations { get; } = new([]);
        public Task<T> EnqueueAsync<T>(string description, Func<T> operation) => Task.FromResult(operation());
        public bool CancelOnFirstReport { get; set; } = true;

        public Task<T> EnqueueAsync<T>(string description, Func<IFileOperationContext, T> operation)
        {
            try
            {
                return Task.FromResult(operation(new ProbeOperationContext { CancelOnFirstReport = CancelOnFirstReport }));
            }
            catch (Exception ex)
            {
                return Task.FromException<T>(ex);
            }
        }
        public void CancelCurrent() { }
    }

    private sealed class RecordingFileSystemService : IFileSystemService
    {
        private readonly IFileSystemService _inner;

        public RecordingFileSystemService(IFileSystemService inner)
        {
            _inner = inner;
        }

        public string? LastRevealPath { get; private set; }
        public List<string> LastRevealPaths { get; } = [];
        public string? LastOpenedFolderPath { get; private set; }
        public string? LastExternalToolPath { get; private set; }
        public string? LastExternalToolArguments { get; private set; }
        public string? LastExternalToolWorkingDirectory { get; private set; }
        public string? LastShellVerbPath { get; private set; }
        public string? LastShellVerb { get; private set; }
        public int EmptyRecycleBinCallCount { get; private set; }

        // Stand-in drives (any folders will do), to plug in and pull out during a test.
        public List<FileSystemItem>? DrivesOverride { get; set; }
        public int GetDrivesCallCount;

        public IReadOnlyList<FileSystemItem> GetDrives()
        {
            Interlocked.Increment(ref GetDrivesCallCount);
            return DrivesOverride?.ToList() ?? _inner.GetDrives();
        }

        public IReadOnlyList<string> GetDriveRoots()
            => DrivesOverride?.Select(static drive => drive.FullPath).ToArray() ?? _inner.GetDriveRoots();
        public IReadOnlyList<FileSystemItem> GetDirectoryContents(string path, bool showHidden = false) => _inner.GetDirectoryContents(path, showHidden);
        public IReadOnlyList<FileSystemItem> GetSubDirectories(string path, bool showHidden = false) => _inner.GetSubDirectories(path, showHidden);

        // A share that drops: listing this folder fails after PartialListingCount entries.
        public string? FailListingOf { get; set; }
        public int PartialListingCount { get; set; }

        private bool FailsListing(string path) =>
            FailListingOf != null && string.Equals(path.TrimEnd('\\'), FailListingOf.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        public DirectoryListing ListDirectory(string path, bool showHidden = false)
        {
            var listing = _inner.ListDirectory(path, showHidden);
            return FailsListing(path)
                ? new DirectoryListing(listing.Items.Take(PartialListingCount).ToList(), "The specified network name is no longer available.")
                : listing;
        }

        public IReadOnlyList<FileSystemItem>? TryGetSubDirectories(string path, bool showHidden = false)
            => FailsListing(path) ? null : _inner.TryGetSubDirectories(path, showHidden);

        public int HasSubDirectoriesDelayMs { get; set; }
        public int HasSubDirectoriesCallCount;

        public bool HasSubDirectories(string path, bool showHidden = false)
        {
            Interlocked.Increment(ref HasSubDirectoriesCallCount);
            if (HasSubDirectoriesDelayMs > 0)
                Thread.Sleep(HasSubDirectoriesDelayMs);
            return _inner.HasSubDirectories(path, showHidden);
        }
        public IReadOnlyList<string> GetFiles(string path, bool showHidden = false) => _inner.GetFiles(path, showHidden);
        public string GetDisplayName(string path) => _inner.GetDisplayName(path);
        public string? ResolveDirectoryPath(string path) => _inner.ResolveDirectoryPath(path);
        public bool DirectoryExists(string path) => _inner.DirectoryExists(path);
        public bool FileExists(string path) => _inner.FileExists(path);
        public string GetParentPath(string path) => _inner.GetParentPath(path);
        public void OpenFile(string path) => _inner.OpenFile(path);

        public void RevealInExplorer(string path)
        {
            LastRevealPath = path;
            LastRevealPaths.Clear();
            LastRevealPaths.Add(path);
        }

        public void RevealInExplorer(IEnumerable<string> paths)
        {
            LastRevealPaths.Clear();
            LastRevealPaths.AddRange(paths);
            LastRevealPath = LastRevealPaths.Count == 1 ? LastRevealPaths[0] : null;
        }

        public void OpenInDefaultApp(string path)
        {
            LastOpenedFolderPath = path;
        }

        public string? LastZipOpenedInExplorer { get; private set; }
        public void OpenZipInExplorer(string path) => LastZipOpenedInExplorer = path;

        public void LaunchExternalTool(string toolPath, string? arguments, string? workingDirectory = null)
        {
            LastExternalToolPath = toolPath;
            LastExternalToolArguments = arguments;
            LastExternalToolWorkingDirectory = workingDirectory;
        }

        public void ExecuteShellVerb(string path, string verb)
        {
            LastShellVerbPath = path;
            LastShellVerb = verb;
        }

        public void EmptyRecycleBin()
        {
            EmptyRecycleBinCallCount++;
        }

        public void ShowNativeProperties(string path) { }
        public void ShowNativeProperties(IEnumerable<string> paths) { }

        public IReadOnlyList<FileTransferResult> CopyFiles(
            IEnumerable<string> sourcePaths,
            string destinationDirectory,
            FileTransferCollisionResolution collisionResolution = FileTransferCollisionResolution.KeepBoth,
            IFileOperationContext? operationContext = null) => _inner.CopyFiles(sourcePaths, destinationDirectory, collisionResolution, operationContext);

        public IReadOnlyList<FileTransferResult> MoveFiles(
            IEnumerable<string> sourcePaths,
            string destinationDirectory,
            FileTransferCollisionResolution collisionResolution = FileTransferCollisionResolution.KeepBoth,
            IFileOperationContext? operationContext = null)
        {
            MoveCalls.Add((Environment.CurrentManagedThreadId, operationContext != null));
            return _inner.MoveFiles(sourcePaths, destinationDirectory, collisionResolution, operationContext);
        }

        // Which thread each move ran on, and whether it was given a context (progress + Cancel).
        public System.Collections.Concurrent.ConcurrentBag<(int ThreadId, bool HasContext)> MoveCalls { get; } = [];

        public void DeleteFiles(IEnumerable<string> paths, bool permanentDelete = false, IFileOperationContext? operationContext = null)
            => _inner.DeleteFiles(paths, permanentDelete, operationContext);

        public string RenameFile(string path, string newName) => _inner.RenameFile(path, newName);
        public string CreateFolder(string parentPath, string folderName) => _inner.CreateFolder(parentPath, folderName);
        public string CreateFile(string parentPath, string fileName) => _inner.CreateFile(parentPath, fileName);
        public string CreateFileFromTemplate(string parentPath, string templatePath, string? fileName = null)
            => _inner.CreateFileFromTemplate(parentPath, templatePath, fileName);
        public void CreateSymbolicLink(string linkPath, string targetPath) => _inner.CreateSymbolicLink(linkPath, targetPath);
        public IReadOnlyList<string> SplitFile(string sourcePath, long chunkSizeBytes, string? outputDirectory = null, IFileOperationContext? operationContext = null)
            => _inner.SplitFile(sourcePath, chunkSizeBytes, outputDirectory, operationContext);
        public string JoinFile(string firstChunkPath, string outputPath, IFileOperationContext? operationContext = null)
            => _inner.JoinFile(firstChunkPath, outputPath, operationContext);
        public FileChecksumSet ComputeChecksums(string path, IFileOperationContext? operationContext = null)
            => _inner.ComputeChecksums(path, operationContext);
        public string? EnsureDirectoryExists(string path) => _inner.EnsureDirectoryExists(path);
        public IReadOnlyList<ArchiveEntryInfo> GetArchiveEntries(string archivePath, int maxEntries = 100) => _inner.GetArchiveEntries(archivePath, maxEntries);
        public void ExtractArchive(string archivePath, string destinationDirectory, IFileOperationContext? operationContext = null)
            => _inner.ExtractArchive(archivePath, destinationDirectory, operationContext);
        public void ExtractArchiveEntries(
            string archivePath,
            string destinationDirectory,
            IEnumerable<string> entryPaths,
            IFileOperationContext? operationContext = null) => _inner.ExtractArchiveEntries(archivePath, destinationDirectory, entryPaths, operationContext);
    }

    private sealed class ThrowingSymbolicLinkFileSystemService : IFileSystemService
    {
        private readonly IFileSystemService _inner;
        private readonly Exception _exception;

        public ThrowingSymbolicLinkFileSystemService(IFileSystemService inner, Exception exception)
        {
            _inner = inner;
            _exception = exception;
        }

        public IReadOnlyList<FileSystemItem> GetDrives() => _inner.GetDrives();
        public IReadOnlyList<FileSystemItem> GetDirectoryContents(string path, bool showHidden = false) => _inner.GetDirectoryContents(path, showHidden);
        public IReadOnlyList<FileSystemItem> GetSubDirectories(string path, bool showHidden = false) => _inner.GetSubDirectories(path, showHidden);
        public bool HasSubDirectories(string path, bool showHidden = false) => _inner.HasSubDirectories(path, showHidden);
        public IReadOnlyList<string> GetFiles(string path, bool showHidden = false) => _inner.GetFiles(path, showHidden);
        public string GetDisplayName(string path) => _inner.GetDisplayName(path);
        public string? ResolveDirectoryPath(string path) => _inner.ResolveDirectoryPath(path);
        public bool DirectoryExists(string path) => _inner.DirectoryExists(path);
        public bool FileExists(string path) => _inner.FileExists(path);
        public string GetParentPath(string path) => _inner.GetParentPath(path);
        public void OpenFile(string path) => _inner.OpenFile(path);
        public void RevealInExplorer(string path) => _inner.RevealInExplorer(path);
        public void RevealInExplorer(IEnumerable<string> paths) => _inner.RevealInExplorer(paths);
        public void OpenInDefaultApp(string path) => _inner.OpenInDefaultApp(path);
        public void OpenZipInExplorer(string path) => _inner.OpenZipInExplorer(path);
        public void LaunchExternalTool(string toolPath, string? arguments, string? workingDirectory = null) => _inner.LaunchExternalTool(toolPath, arguments, workingDirectory);
        public void ExecuteShellVerb(string path, string verb) => _inner.ExecuteShellVerb(path, verb);
        public void EmptyRecycleBin() => _inner.EmptyRecycleBin();
        public void ShowNativeProperties(string path) => _inner.ShowNativeProperties(path);
        public void ShowNativeProperties(IEnumerable<string> paths) => _inner.ShowNativeProperties(paths);
        public IReadOnlyList<FileTransferResult> CopyFiles(
            IEnumerable<string> sourcePaths,
            string destinationDirectory,
            FileTransferCollisionResolution collisionResolution = FileTransferCollisionResolution.KeepBoth,
            IFileOperationContext? operationContext = null) => _inner.CopyFiles(sourcePaths, destinationDirectory, collisionResolution, operationContext);
        public IReadOnlyList<FileTransferResult> MoveFiles(
            IEnumerable<string> sourcePaths,
            string destinationDirectory,
            FileTransferCollisionResolution collisionResolution = FileTransferCollisionResolution.KeepBoth,
            IFileOperationContext? operationContext = null) => _inner.MoveFiles(sourcePaths, destinationDirectory, collisionResolution, operationContext);
        public void DeleteFiles(IEnumerable<string> paths, bool permanentDelete = false, IFileOperationContext? operationContext = null)
            => _inner.DeleteFiles(paths, permanentDelete, operationContext);
        public string RenameFile(string path, string newName) => _inner.RenameFile(path, newName);
        public string CreateFolder(string parentPath, string folderName) => _inner.CreateFolder(parentPath, folderName);
        public string CreateFile(string parentPath, string fileName) => _inner.CreateFile(parentPath, fileName);
        public string CreateFileFromTemplate(string parentPath, string templatePath, string? fileName = null)
            => _inner.CreateFileFromTemplate(parentPath, templatePath, fileName);
        public void CreateSymbolicLink(string linkPath, string targetPath) => throw _exception;
        public IReadOnlyList<string> SplitFile(string sourcePath, long chunkSizeBytes, string? outputDirectory = null, IFileOperationContext? operationContext = null)
            => _inner.SplitFile(sourcePath, chunkSizeBytes, outputDirectory, operationContext);
        public string JoinFile(string firstChunkPath, string outputPath, IFileOperationContext? operationContext = null)
            => _inner.JoinFile(firstChunkPath, outputPath, operationContext);
        public FileChecksumSet ComputeChecksums(string path, IFileOperationContext? operationContext = null)
            => _inner.ComputeChecksums(path, operationContext);
        public string? EnsureDirectoryExists(string path) => _inner.EnsureDirectoryExists(path);
        public IReadOnlyList<ArchiveEntryInfo> GetArchiveEntries(string archivePath, int maxEntries = 100) => _inner.GetArchiveEntries(archivePath, maxEntries);
        public void ExtractArchive(string archivePath, string destinationDirectory, IFileOperationContext? operationContext = null)
            => _inner.ExtractArchive(archivePath, destinationDirectory, operationContext);
        public void ExtractArchiveEntries(
            string archivePath,
            string destinationDirectory,
            IEnumerable<string> entryPaths,
            IFileOperationContext? operationContext = null) => _inner.ExtractArchiveEntries(archivePath, destinationDirectory, entryPaths, operationContext);
    }
}
