# Continuation Instructions for Next Session

> Last updated: 2026-03-15
> Branch: `master`
> HEAD: `884eb63` on local `master` after spec 023 code review fixes v2 completion
> Status: All numbered specs in this checkout are complete; no queued roadmap slice remains in the current planning set, and the planning docs are aligned with the post-spec-023 repo state.

Continue in `C:\dev\CubicAI_rewrite` on `CubicAIExplorer.sln`.

## Status

- Local `master` contains the latest verified roadmap slices in this checkout.
- The branch builds and the smoke harness passes, including queue failure-history coverage and the forced symbolic-link failure regression.
- Specs `001`, `002`, `003`, `004`, `005`, `006`, `007`, `008`, `009-empty-recycle-bin`, `010-shell-verb-execution`, and `011-file-watcher-hardening` are complete in this checkout.
- Spec `009-batch-rename` is now complete in this checkout.
- Spec `010-breadcrumb-dropdowns` is now complete in this checkout.
- Spec `011-content-search` is now complete in this checkout.
- Spec `012-bookmarks-bar` is now complete in this checkout.
- Spec `013-tab-locking-coloring` is now complete in this checkout.
- Spec `014-file-utilities` is now complete in this checkout.
- Spec `015-layout-manager` is now complete in this checkout.
- Spec `016-advanced-search-filters` is now complete in this checkout.
- Spec `017-grouping-manual-sort` is now complete in this checkout.
- Spec `018-external-tools` is now complete in this checkout.
- Spec `019-drop-stack` is now complete in this checkout.
- Spec `020-bookmark-drop-target-visibility` is now complete in this checkout.
- Spec `020-code-review-fixes` is now complete in this checkout.
- The remaining post-spec roadmap item, improved queue-history error reporting, is also complete in this checkout.
- Spec `021-undo-close-tab` is now complete in this checkout.
- Spec `022-wpf-interaction-smoke-tests` is now complete.
- Remaining untracked paths are mostly local Ralph/tooling folders and user-local design scratch files.

## Latest Completed

- **Branch `fable-fidelity`: original-CubicExplorer look and layout** (not merged, not yet run on Windows)
  - Reshapes the main window to the original's default layout; the gap list, what was fixed and the Windows checklist are in `docs/fidelity-review.md`.
  - Pass 2 was a code review of the whole branch: fixed the address-bar suggestion popup opening on every navigation in text mode, a half-typed path being lost on Alt+Tab, the new-bookmark reveal failing behind another panel tab, and stale tree connector lines. Findings that need WPF to confirm are listed in the same document.
  - Pass 3 closed the remaining behaviour gaps: folder tree auto-collapse and centre-on-browse, select-previous-folder and Left/Right browsing in the file list, single-click bookmarks, equal-width auto-fit tabs with drag-hover switching and drop-on-tab, the original tab context menu, View → Arrange By / Always On Top, Tools → Map / Disconnect Network Drive, the missing shortcuts (Ctrl+F4, Ctrl+PgUp/PgDn, F4, F8) and the original column widths.
  - Pass 4 was a visual polish pass against the original's default "Chrome" skin (`SpTBXChromeSkin.pas`) and pixel measurements of its screenshots: toolbar hover/checked colours (white lift / blue latch instead of gold), tab strip, panel caption, panel-tab, status bar, tree (24px indent, 17px rows), file list header and row metrics, Tiles layout, first-run window size 916x669. Details and the open visual items (#30–#34) are in the "Pass 4" section of `docs/fidelity-review.md`.
  - Pass 5 was a second, independent code review of the whole branch: `FileListViewModel.cs` got its CRLF endings back (the branch diff there is 211 lines again, not 4293), a bookmark click is acted on once (Alt+click no longer also browses the current tab), a tab is no drop target for files already in its folder. It also added the Back / Forward history drop-downs, the drive bar grip and the right-aligned Size caption (#33, #34). Open: #26 (needs a decision), #27, #28, #30–#32. See the "Pass 5" section of `docs/fidelity-review.md`.
  - Still open (rows #26–#28 in the gap list): a Show Extensions toggle (needs a decision on the default), name-only selection highlight in the file list, and CE's own items in the shell background menu.
  - Built on Linux only (`dotnet build CubicAIExplorer.sln -p:EnableWindowsTargeting=true`, 0 warnings). Before merging: run the smoke tests and walk the "Needs a Windows test" list.

- **Branch `fable-fidelity`: big-folder speed on network drives** (2026-12-14; not merged, not yet run on Windows)
  - Report: a network folder with ~1000 sub-folders opened very slowly. Every listed item cost several network round trips (existence checks + a shell call for the type text; a shell icon lookup per folder on the UI thread; a sub-folder check per tree child before anything was shown), and the list was filled one `CollectionChanged` at a time.
  - Fixed in five commits (`229d9e0`..`27d7de9`): type names cached per extension (`ShellFileInfoHelper.GetListingTypeName`), one shared icon for ordinary folders (`IShellIconService.GetIcon(..., plainFolder:)`), tree children shown before the sub-folder checks finish (`FolderTreeNodeViewModel.CheckExpandersAsync`), the file list filled with a Reset (`RangeObservableCollection.ReplaceAll`), Tiles virtualized (`Controls/VirtualizingWrapPanel`).
  - Nothing is meant to look different. Details, what was deliberately left alone (grouped lists and the tree are still not virtualized; a tree-sync bug after jumping to a deep path) and the Windows checklist: `docs/fidelity-review.md`, "Network big-folder speed" and "Needs a Windows test".
  - Six new smoke tests (`big folder: ...`, `folder tree shows children ...`) build a 5000-folder temp folder and print `TIMING` lines; they have not been run. The Tiles panel is the piece most likely to need a fix on Windows.
  - Review fixes (Neon review verified by Ember, `086af6c`..`bd9e9b1`): the Tiles panel tells the ScrollViewer when new content resets the offset, `BringIndexIntoView` lays out before and after scrolling, a Move removes the container at its old position; reparse-point folders (junctions, mount points) are no longer "plain"; the folder tree re-checks children a reload interrupted (`_expanderUnchecked`), stops the background checks of a collapsed branch or a rebuilt tree (`StopExpanderChecks`) and resumes them on expand, and a reload no longer checks the children it keeps. Tree `Children` are still added one by one (left alone). Windows checks: "Review fixes" bullet under "Needs a Windows test" in `docs/fidelity-review.md`.

- **Branch `fable-fidelity`: crash fixes** (2026-12-16; not merged, not yet run on Windows)
  - Reports: right-clicking folders / items (e.g. to create a new folder) closes the program; copying folders across a network closes the program. No stack trace was available.
  - `155d507` global crash handler: unhandled exceptions are written to `%LOCALAPPDATA%\CubicAIExplorer\crash.log`; UI-thread ones show a message box and the app keeps running.
  - `40c779e` shell context menu: the `IContextMenu2/3` declarations called `QueryContextMenu` instead of `HandleMenuMsg(2)` for every window message while the menu was open; PIDL double free; list reloads after a shell command. `a5fc2cc` shell menu only for selections inside one folder.
  - `0eff736` dropping onto the folder tree deadlocked the UI thread against the copy. `1423cb1` copying / moving a folder into itself recursed without end; a partial folder copy now says so. `832cf2f` the app's own pane menu "New" was an empty submenu.
  - Crash 1: defect confirmed from code. Crash 2: suspected (three candidates). Repro steps and what was left alone: `docs/fidelity-review.md`, "Crash fixes (2026-12-16)".
  - Five new smoke tests, built but not run (the smoke-test project is not part of the solution; build it separately).

- **Branch `fable-fidelity`: folder tree follows file operations** (2026-12-16; not merged, not yet run on Windows)
  - Report: a newly created folder never showed in the folder tree (so it could not be bookmarked from there). The file list re-listed itself after every operation; the tree was never told.
  - `b282a79` tree node: `SyncChildren` (takes a listing already made, no disk access), `RefreshAsync` (one listing if loaded, else one expander check), and `ReloadChildrenAsync` now merges instead of clear + refill. `b41197f` wiring: `FileListViewModel.DirectoryListed` / `OtherFoldersChanged` -> `MainViewModel.OnFileListDirectoryListed` / `RefreshFolderTreeFolders`.
  - Covers new folder, rename, delete, paste / drop / move (both ends), undo / redo, Drop Stack; F5 and browsing pick up outside changes. No `FileSystemWatcher`.
  - Five new smoke tests, built but not run. The node logic was run on Linux against a temp folder. Windows steps and what was left alone: `docs/fidelity-review.md`, "Folder tree refresh (2026-12-16)".

- **Branch `fable-fidelity`: drag-drop from Explorer, zips in Explorer, text-box keys** (2026-12-16; not merged, not yet run on Windows)
  - Reports: cannot drag files from Explorer into Cubic; zips should open in Windows Explorer; Alt+D then Ctrl+C does not copy the path.
  - `81ab594`, `d62b61f` drops: one effect rule (`Services/DropEffectChooser.cs` - same volume moves, other volume / share copies, Ctrl / Shift, never outside what the source allows) for list, right pane, tree and tabs; drop handlers answer Windows and queue the copy instead of awaiting it; refused drags from other programs are logged to `%LOCALAPPDATA%\CubicAIExplorer\dragdrop.log`. Cause of the report: suspected only.
  - `9383b69` a `.zip` opens with `explorer.exe "<path>"` (`OpenZipInExplorer`), also from Open in Explorer on a single selected zip; Browse Archive / Extract and other archive types unchanged.
  - `bbc16b7` while a text box has the focus, the window's file shortcuts cannot fire (`RootPanel_KeyDown`, `Services/TextBoxKeys.cs`). F2 / Ctrl+D leaking to the files is confirmed; why Ctrl+C failed for David was not found - by WPF's source the text box already wins that key.
  - Four new smoke tests, built but not run. Windows steps: `docs/fidelity-review.md`, "Drag-drop from Explorer, zips in Explorer, address-bar Ctrl+C (2026-12-16)".

- **Branch `fable-fidelity`: nine known issues** (2026-12-17; not merged, not yet run on Windows)
  - The items left in the "Noticed, not changed" lists and review notes of the 2026-12-16 passes. `e74af1b`..`45c0c65`; causes, changes, the text-box shortcut table and Windows test steps per item: `docs/fidelity-review.md`, "Nine known issues (2026-12-17)".
  - `e74af1b` `FileListViewModel.cs` has its CRLF endings back (it is the one CRLF file; keep it that way - compare `git diff --stat` with `git diff --ignore-cr-at-eol --stat`).
  - `375c3b6` folder copies report per file (throttled) and Cancel stops between files; a cancelled transfer returns results (`FileTransferStatus.Canceled`) instead of throwing.
  - `e4cb9e5` `IFileSystemService.ListDirectory` / `TryGetSubDirectories` say when a folder could not be read; the list shows `ListingError`, the tree is not synced from a failed listing.
  - `69e72db` undo / redo are async commands running through the file operation queue (history actions take the operation context and may only touch the disk; `afterUndo` / `afterRedo` run back on the caller).
  - `8d9c126` every file-list operation ends in `RefreshAfterOperation` -> `FoldersChanged`; `MainViewModel` re-lists other panes on those folders (background tabs when shown), also after shell-menu commands and files dragged out.
  - `ff1f695` a press on one of several selected items keeps the selection so a drag carries all of them (`Services/DragSelection.cs`); the tree drop effect was already right since `81ab594` and got a test.
  - `dab7692` virtual-file drops (`FileGroupDescriptorW` + `FileContents`: zip folder items, Outlook attachments): `Services/VirtualFileDrop.cs` (parsing, name checks, staging), `VirtualFileDropReader.cs` (COM), `DragSessionTracker.cs` (the drag is read once, a refusal logged once).
  - `8a5023a` drive bar and tree roots follow `WM_DEVICECHANGE` and, on window activation, a changed set of drive letters; drives are merged, not rebuilt.
  - `a657435` text boxes: an allow-list of shortcuts that reach the window while typing (`Services/TextBoxKeys.cs`); a new `KeyBinding` must be classified in the `text box key routing` smoke test.
  - Ten new or reworked smoke tests, built but not run. Open afterwards: the "Noticed, not changed" list of that section (whole Outlook messages, virtual drops block the window while the source hands over content, staging folders in `%TEMP%` are never cleaned).

- **Spec 023: Code Review Fixes v2** (New in this session)
  - Fixed advanced-search hidden/system inclusion semantics, the saved-search replay navigation race, and folder-tree sync overlap/path-prefix bugs.
  - Hardened single-instance IPC payload handling, zip extraction directory checks, bookmark-properties path sanitization, shell-context-menu static state, and external-tool argument quoting.
  - Replaced the flagged async-over-sync wrappers with true synchronous implementations where needed, cleaned up CTS disposal/lifetime handling, and added targeted smoke regressions for the reviewed issues.

- **Spec 022: WPF Interaction Smoke Tests** (New in this session)
  - Added dispatcher-based smoke helpers that create hidden `MainWindow` instances and interact with real WPF controls deterministically.
  - Added bookmark-tree interaction coverage for actual `TreeViewItem` hit-testing, `into`/`after`/root targeting, hover-expand behavior, and mouse-capture resilience.
  - Added a tab-strip overflow interaction test that validates real layout overflow, overflow-menu population, and tab activation through the WPF menu surface.

- **Spec 021: Undo Close Tab** (New in this session)
  - Added a bounded recently-closed-tab stack in `MainViewModel` that captures tab path, title, lock state, locked root path, tab color, and original index.
  - Added `Undo Close Tab` to the File menu, tab context menu, and `Ctrl+Shift+T`, with command enablement tied to whether the stack has entries.
  - Restore now reopens the latest closed tab near its original position, reactivates it, preserves lock/color metadata, and suppresses tracking during session rehydration and shutdown teardown.
  - Added smoke coverage for single-tab restore, reverse-order multi-close restore, and metadata restoration behavior.

- **Regression fix: active-pane search routing race** (New in this session)
  - Fixed a stale async directory-load race that could mutate a pane file list while pane-scoped search results were being shown.
  - `FileListViewModel` now cancels and invalidates in-flight directory loads before starting async or sync searches.
  - Full smoke coverage passes again, including `active pane view search routing`.

- **Spec 020: Bookmark Drop Target Visibility & Precision** (New in this session)
  - Added explicit bookmark drag placement modes so the tree now distinguishes folder child drops from sibling-placement drops.
  - Added hover-expand timing for collapsed bookmark folders during drag operations and kept nested folder rows interactive throughout the drag.
  - Updated bookmark-row visuals and hint text for child-vs-sibling drops, and expanded smoke coverage for nested drop behavior plus wiring checks.

## Completed

- **Spec 018: External Tools Configuration** (New in this session)
  - Added an `External Tools` tab in Preferences with editable name/path/arguments rows plus add, browse, and remove actions.
  - Persisted user-defined tools in `UserSettings` and surfaced them through `MainViewModel` so settings reloads keep the menu catalog current.
  - Added `Tools > External Tools` and pane `Open with... (Tools)` submenus, with launches routed through `IFileSystemService.LaunchExternalTool`.
  - Added smoke coverage for settings round-trip persistence, window loading, argument expansion, launch routing, and XAML/code-behind wiring.
- **Spec 019: Drop Stack (Virtual Collection)** (New in this session)
  - Added a toggleable `Drop Stack` sidebar pane with View-menu visibility control, drag/drop collection, bulk copy/move actions, and clear/remove affordances.
  - Kept the shelf non-destructive during collection so dragging items into the pane only records source paths and delete actions only remove the shelf entry.
  - Routed `Copy all to...` and `Move all to...` through the existing queue-backed filesystem transfer path and refreshed open panes after successful transfers.
  - Added smoke coverage for cross-folder collection persistence, entry removal, copy retention, move clearing, and XAML/code-behind wiring.
- **Roadmap: Queue history error reporting** (New in this session)
  - Added bounded recent-operation history to `FileOperationQueueService` with explicit success, failure, and canceled states plus retained detail text.
  - Exposed the recent queue history through `MainViewModel` and wired the existing status-bar queue-details toggle to a popup showing active progress and recent results.
  - Added smoke coverage for failed queue operations and XAML wiring checks for the queue-details popup/history bindings.
- **Reliability: Headless symbolic-link failure handling** (New in this session)
  - Updated `FileListViewModel.CreateSymbolicLinkWithHistory` so headless callers rethrow symbolic-link failures instead of trying to open a blocking modal dialog.
  - Added smoke coverage with a throwing filesystem test double to verify the original privilege error reaches the caller and no undo history is recorded on failure.
- **Spec 009: Advanced Batch Rename** (New in this session)
  - Added `BatchRenameDialog` with live preview columns for original and computed new names.
  - Added `BatchRenameService` to compute collision-safe preview names and apply grouped two-phase renames safely.
  - Updated `FileListViewModel.Rename` so multi-select rename routes through the batch dialog while single-item rename stays inline.
  - Added smoke coverage for preview generation, command routing, and grouped undo/redo.
- **Spec 010: Breadcrumb Dropdown Navigation** (New in this session)
  - Added per-segment dropdown buttons to the breadcrumb bar for every path segment except the current folder.
  - Populated breadcrumb branch menus asynchronously from `IFileSystemService.GetSubDirectories` with loading and empty-folder placeholder states.
  - Routed dropdown selections through the existing current-pane navigation path so tab history stays intact.
  - Added smoke coverage for dropdown loading, branch navigation, back-history preservation, and XAML/code-behind wiring.
- **Spec 011: Content Search** (New in this session)
  - Added an optional content-search field and `Include Content` toggle to the search bar so folder search can target file contents in addition to names.
  - Extended `FileListViewModel` recursive search to combine filename matching with safe chunked text scanning for eligible file types only.
  - Skipped files larger than 10 MB and non-text extensions so grep-style searches stay responsive and avoid binary scans.
  - Persisted content-search criteria through saved searches and added smoke coverage for content-only search, search limits, saved-search replay, and XAML wiring.
- **Spec 012: Horizontal Bookmarks Bar** (New in this session)
  - Added a toggleable bookmarks bar below the address area bound to the top-level bookmark collection.
  - Added bookmark-bar button navigation, direct rename/delete context actions, and a separate persisted `ShowBookmarksBar` setting.
  - Added drag/drop folder bookmarking onto the bar through the existing bookmark persistence path with duplicate suppression.
  - Added smoke coverage for bookmarks-bar visibility persistence, navigation routing, drop-path persistence, and XAML wiring.
- **Spec 013: Tab Locking and Coloring** (New in this session)
  - Added persisted tab/session state for locked tabs and tab colors while preserving legacy `OpenTabs` compatibility.
  - Locked tabs now allow descendant-folder navigation in place and fork unrelated navigation into a new tab, including back/forward history moves.
  - Added tab context-menu actions for lock toggling and palette-based tab coloring plus header lock/color indicators.
  - Added smoke coverage for locked-tab fork navigation, state persistence across reload, and XAML wiring.
- **Spec 014: File Utilities** (New in this session)
  - Added `Tools` menu commands and standalone dialogs for splitting files, joining numbered chunks, and generating checksums.
  - Extended `IFileSystemService` with queue-backed split/join/checksum operations so long-running file utility work stays inside the service boundary.
  - Added contiguous chunk-sequence validation, partial-output cleanup on failure, and one-pass MD5/SHA1/SHA256 hashing with compare support.
  - Added smoke coverage for bit-perfect split/join round-trips, checksum generation/comparison, and tool-command wiring.
- **Spec 015: Layout Manager** (New in this session)
  - Added a persisted `WindowLayout` model in the existing settings file and exposed saved layouts through `MainViewModel`.
  - Added `View > Layouts` menu wiring for save/apply plus a lightweight manage-layouts dialog for apply/delete workflows.
  - Added layout application for sidebar sections/width, bookmarks bar visibility, preview visibility/width, dual-pane mode, and file-list view mode.
  - Added smoke coverage for layout save/apply/delete, settings round-trip persistence, dialog loading, and XAML wiring.
- **Spec 016: Advanced Attribute/Date Search Filter** (New in this session)
  - Added an expandable advanced-search row with hidden/system/read-only/archive filters plus size and modified-date range inputs.
  - Updated recursive search to validate size/date ranges and combine advanced criteria with existing name and content search behavior.
  - Persisted advanced criteria through saved searches and added smoke coverage for live filtering, replay, and XAML wiring.
- **Spec 017: Group By and Manual Sorting** (New in this session)
  - Added `View > Group By` controls plus WPF group headers so Details and Tiles panes can group by name, type, size, or modified date.
  - Moved file-list sorting into `FileListViewModel`, including a manual-sort mode that supports drag reordering within the active folder.
  - Persisted per-folder manual order in the settings file and added smoke coverage for date-group labels plus manual-order reloads.
- **Spec 007: Bookmark Drag Feedback** (New in this session)
  - Added inline bookmark drag hint text covering folder, sibling, root, and invalid drop states.
  - Highlighted active bookmark drop targets and the bookmark-tree root surface during drag operations.
  - Centralized bookmark drop validation in `MainViewModel` and cleared transient drag state on drop/leave completion.
  - Updated smoke tests and XAML wiring checks to verify the new drag feedback behavior.
- **Roadmap: New-file Templates Support** (New in this session)
  - Added a configurable template-folder preference persisted in `UserSettings` and `SettingsService`.
  - Added template catalog loading in `MainViewModel` and dynamic `New` submenu population in the Edit menu and background pane context menus.
  - Added template-backed file creation through `FileSystemService.CreateFileFromTemplate` with undo/redo parity in `FileListViewModel`.
  - Updated smoke coverage for template catalog loading, template file creation undo/redo, settings round-trip, and XAML wiring.
- **Spec 008: App Icon Refresh (v2)** (New in this session)
  - Updated `CubicAIExplorer.csproj` to stamp the build output with `Resources\appicon-v2.ico`.
  - Updated `MainWindow.xaml` so the title bar and taskbar use the same v2 icon resource.
  - Added smoke coverage that verifies the project wiring and that the ICO contains 16/32/48/256 frames.
- **Spec 009: Empty Recycle Bin** (New in this session)
  - Added a `Tools > Empty Recycle Bin...` action with confirmation handled in `MainWindow`.
  - Added `IFileSystemService.EmptyRecycleBin()` with shell-backed `SHEmptyRecycleBinW` integration in `FileSystemService`.
  - Updated `MainViewModel` to expose the command and surface success/failure status text without embedding modal UI in the command path.
  - Added smoke coverage using the recording filesystem test double.
- **Spec 010: Shell Verb Execution** (New in this session)
  - Added `IFileSystemService.ExecuteShellVerb()` backed by `ShellExecuteEx` so alternate launches stay inside the shell-aware service boundary.
  - Added `Open in New Window` and `Run as Administrator` commands in `MainViewModel` with menu and pane-context-menu wiring in `MainWindow`.
  - Added smoke coverage that verifies the requested shell verb and target path without triggering real elevated prompts.
- **Spec 011: File Watcher Hardening** (New in this session)
  - Replaced the narrow last-write watcher callbacks in `SettingsService` and `BookmarkService` with a shared debounced watcher that listens for create/change/delete/rename events.
  - Added watcher recreation on `FileSystemWatcher.Error` and suppression around service-owned writes to avoid self-trigger loops.
  - Added smoke coverage for external settings delete/recreate and bookmark temp-file replacement flows.
- **Spec 006: Broader Preview Support**
  - Added rich text preview support using `FlowDocument` and `RichTextBox` for Markdown and Code.
  - Implemented a dependency-free Markdown renderer for bold, headers, and lists.
  - Implemented regex-based syntax highlighting for C#, XML, JSON, and Python.
  - Enhanced `UpdatePreview` to detect and route to rich previews for relevant extensions.
  - Updated smoke tests to verify rich preview properties and rendering.
- **Spec 005: Shell Property Exposure**
  - Implemented `ShellPropertyHelper` using `SHGetPropertyStoreFromParsingName` and `IPropertyStore` for robust metadata retrieval.
  - Added "Company", "Version", "Dimensions", and "Duration" columns to the Details view.
  - Updated `MainWindow` and `MainViewModel` to handle these new columns (toggling, sorting, persistence).
  - Enhanced the internal Properties dialog to display these shell properties in a dedicated details section.
  - Updated smoke tests to verify property retrieval and account for new default column set.
- Windows Shell context menu integration:
  - Added `UseShellContextMenu` property to `UserSettings` with a preference toggle in the UI.
  - Implemented `ShellContextMenuHelper` with support for `IContextMenu`, `IContextMenu2`, and `IContextMenu3` correctly via window subclassing.
  - Implemented "background" shell context menu when right-clicking empty space in the file list.
- Unified Reveal and Native Properties:
  - Unified `RevealInExplorer` to use the native `SHOpenFolderAndSelectItems` API.
  - Added `ShowNativeProperties` integration using `ShellExecuteEx` for the official Windows properties dialog.
- Crowded-tab affordances and tab management:
  - Added horizontal scroll, overflow menu, and close-left/right/other actions to tabs.
- Richer filter/search model:
  - Added explicit match modes (Contains, Wildcard, Exact) and saved search persistence.

## Next Steps

- Re-check `IMPLEMENTATION_PLAN.md` and `specs/` before starting any new work; the numbered roadmap specs are complete in this checkout.
- Choose the next task from any newly added spec or from a refreshed planning document rather than continuing the completed numbered sequence.

## Key Files

- `src/CubicAIExplorer/Models/FileOperationQueueHistoryEntry.cs`
- `src/CubicAIExplorer/Models/BatchRenameModels.cs`
- `src/CubicAIExplorer/Services/FileOperationQueueService.cs`
- `src/CubicAIExplorer/Services/BatchRenameService.cs`
- `src/CubicAIExplorer/Services/IFileOperationQueueService.cs`
- `src/CubicAIExplorer/MainWindow.xaml`
- `src/CubicAIExplorer/Services/DebouncedJsonFileWatcher.cs`
- `src/CubicAIExplorer/Models/FileChecksumSet.cs`
- `src/CubicAIExplorer/Models/DropStackItem.cs`
- `src/CubicAIExplorer/ViewModels/MainViewModel.cs`
- `src/CubicAIExplorer/ViewModels/FileListViewModel.cs`
- `src/CubicAIExplorer/Views/BatchRenameDialog.xaml`
- `src/CubicAIExplorer/Views/SplitFileDialog.xaml`
- `src/CubicAIExplorer/Views/JoinFileDialog.xaml`
- `src/CubicAIExplorer/Views/ChecksumDialog.xaml`
- `src/CubicAIExplorer/Models/NewFileTemplateItem.cs`
- `src/CubicAIExplorer/Models/ExternalTool.cs`
- `src/CubicAIExplorer/Models/UserSettings.cs`
- `src/CubicAIExplorer/PreferencesWindow.xaml`
- `src/CubicAIExplorer/MainWindow.xaml`
- `src/CubicAIExplorer/MainWindow.xaml.cs`
- `src/CubicAIExplorer/Models/BreadcrumbSegment.cs`
- `src/CubicAIExplorer/Models/BreadcrumbDropdownItem.cs`
- `src/CubicAIExplorer/Models/SavedSearchItem.cs`
- `tests/CubicAIExplorer.SmokeTests/Program.cs`
- `src/CubicAIExplorer/Services/ShellPropertyHelper.cs`
- `src/CubicAIExplorer/Services/FileSystemService.cs`

## Worktree

Tracked worktree state:

- Specs `021`, `022`, and `023` are complete in this checkout.
- planning/history docs were refreshed to keep roadmap state aligned with the current implementation.

## Verification

Verification run on the updated checkout on 2026-03-15:

- `dotnet build CubicAIExplorer.sln -v minimal`
  - passed
- `dotnet build tests/CubicAIExplorer.SmokeTests/CubicAIExplorer.SmokeTests.csproj -v minimal`
  - passed
- `tests\CubicAIExplorer.SmokeTests\bin\Debug\net8.0-windows\CubicAIExplorer.SmokeTests.exe`
  - passed (all smoke tests pass, including saved-search replay after navigation, hidden-item inclusion semantics, oversized single-instance payload rejection, sibling-prefix zip-slip rejection, external-tool trailing-backslash quoting, bookmark-properties sanitization, undo-close-tab restore coverage, nested bookmark drop-target coverage, dispatcher-level bookmark hit-testing under mouse capture, tab-strip overflow interaction coverage, layout save/apply/delete coverage, split/join round-trips, checksum comparison coverage, drop-stack collection/transfer coverage, and the forced symbolic-link failure regression)

## Gotchas

- **FlowDocument Performance**: For preview purposes, we limit Markdown rendering to the first 500 lines and source code highlighting to the first 64 KB to maintain UI responsiveness.
- **PROPVARIANT Size**: On 64-bit, the `PROPVARIANT` structure must be at least 24 bytes. My implementation uses `IntPtr` and `Marshal.AllocCoTaskMem(24)` for safety.
- **IShellItem2 Vtable**: When defining `IShellItem2`, ensure all methods are in the correct order (including the 3 methods between `GetPropertyStore` and `GetProperty`).
- **Smoke Test App State**: Creating a WPF `App` instance in a smoke test can have side effects on subsequent tests. Move app-dependent tests to the end if possible.
- **Watcher Semantics**: Cross-instance settings/bookmark sync now depends on the shared debounced watcher helper handling create/delete/rename/error events. Keep service-owned saves wrapped in watcher suppression to avoid self-triggered reloads.
- **Queue History Bound**: Recent file-operation history is intentionally capped to a small in-memory list so the status-bar popup stays readable; if you expand it later, keep it bounded and avoid modal failure reporting for queue-level summaries.
- **Headless Symbolic-Link Failures**: Keep symbolic-link privilege failures non-modal when `Application.Current?.MainWindow` is unavailable so Ralph/smoke runs can skip or assert on the exception instead of hanging on `MessageBox`.
- **Content Search Scope**: Content scanning is intentionally limited to a small text-extension allowlist and files at or below 10 MB; widen that list carefully if future specs ask for richer grep behavior.
- **Chunk Join Safety**: Join now requires a contiguous numeric chunk sequence starting from the selected `.001`-style file, so later work should preserve that validation rather than silently skipping gaps.
- **External Tool Arguments**: `%p` is the only placeholder currently expanded for external tools. If future work adds more tokens, keep the selected-file path quoted and continue routing process launch through `IFileSystemService`.
- **Drop Stack Lifetime**: The collected entries are intentionally session-local and not persisted. If future work extends the feature, decide explicitly whether stale-path cleanup or persistence is desirable before adding either.
- **Pane Search vs. Folder Reloads**: Pane-scoped searches must cancel any outstanding async directory load first; otherwise a stale folder-load completion can overwrite or mutate active search results.
