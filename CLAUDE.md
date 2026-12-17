# CubicAI Explorer

> This file is the single source of truth for AI assistants working on this project.
> Both `CLAUDE.md` (Claude Code) and `AGENTS.md` (OpenAI Codex) point here.
> **If you update project instructions, update this file.**

## Ralph Wiggum

- Ralph Wiggum loop configuration lives in `.specify/memory/constitution.md`
- If you are running from `scripts/ralph-loop*.sh`, read that constitution after this file
- `CLAUDE.md` remains the source of truth for project-specific engineering constraints; the constitution adds Ralph workflow and autonomy settings

## Project Overview

- **Name:** CubicAI Explorer — a modern Windows file manager
- C#/WPF rewrite of CubicExplorer (abandoned Delphi file manager)
- The "AI" in the name is a nod to AI-assisted development, not AI features in the app
- **License:** MPL 1.1 (inherited from original)

## Build & Run

```bash
# Build (from repo root)
dotnet build CubicAIExplorer.sln

# Run
dotnet run --project src/CubicAIExplorer/CubicAIExplorer.csproj

# Build release
dotnet publish src/CubicAIExplorer/CubicAIExplorer.csproj -c Release
```

There are no tests yet. When tests are added, they will use `dotnet test`.

Smoke tests are available and can be run with:

```bash
dotnet run --project tests/CubicAIExplorer.SmokeTests/CubicAIExplorer.SmokeTests.csproj
# or
./scripts/run-tier1-smoke-tests.ps1
```

## Tech Stack

- **.NET 8 LTS** (not .NET 9) — `net8.0-windows`
- **WPF** with XAML
- **CommunityToolkit.Mvvm** 8.2.2 for MVVM (ObservableObject, RelayCommand, etc.)
- No other NuGet dependencies — keep it minimal
- Windows-only (WPF, shell P/Invoke, named pipes)

## Project Structure

```
CubicAIExplorer.sln
src/CubicAIExplorer/
  App.xaml(.cs)              # Application entry, service wiring
  MainWindow.xaml(.cs)       # Main UI (single window)
  Models/
    FileSystemItem.cs        # File/folder data model
    TabItem.cs               # Browser tab model
    BookmarkItem.cs          # Bookmark model
  Services/
    IFileSystemService.cs    # File system abstraction (interface)
    FileSystemService.cs     # Implementation with path sanitization
    NavigationService.cs     # Back/forward navigation history
    SingleInstanceService.cs # Named-pipe single instance enforcement
  ViewModels/
    MainViewModel.cs         # Top-level VM, owns tabs
    TabViewModel.cs          # Per-tab VM, owns tree + file list
    FileListViewModel.cs     # File listing, sorting, commands
    FolderTreeNodeViewModel.cs # Folder tree node (lazy-loading)
    RangeObservableCollection.cs # ObservableCollection with a one-Reset ReplaceAll (file list)
  Controls/
    VirtualizingWrapPanel.cs   # Tiles items panel: only builds the rows in view
  Converters/
    FileSizeConverter.cs     # Bytes to human-readable
    ShellIconConverter.cs    # Real shell icons via SHGetFileInfo
    TreeLineConverter.cs     # Last-sibling test for classic tree connector lines
  Resources/Toolbar/         # Original CubicExplorer toolbar icons (16px and 24px PNGs)
```

## Architecture & Patterns

### MVVM
- ViewModels inherit from `ObservableObject` (CommunityToolkit.Mvvm)
- Commands use `[RelayCommand]` attribute or `RelayCommand` / `AsyncRelayCommand`
- No code-behind logic except minimal UI wiring (selection sync, dialog hosting)
- Services are injected via constructor (manual DI in App.xaml.cs, no DI container)

### Service Injection Flow
```
App.xaml.cs creates services
  -> MainViewModel(services...)
    -> TabViewModel(services...)
      -> FileListViewModel(services...)
```

### Security
- **Path sanitization:** All file paths go through `SanitizePath()` in `FileSystemService` to prevent path traversal
- **IPC:** Uses named pipes for single-instance communication (not WM_COPYDATA)
- **No shell execution:** Don't use `Process.Start("cmd", ...)` for file operations
- Follow OWASP principles — no command injection, validate all external input

### Conventions
- Use `async/await` for I/O operations
- Use `ObservableCollection<T>` for UI-bound lists
- Prefer `BitmapSource.Freeze()` for any images used cross-thread
- Name collisions in file operations use numeric suffix: `file (2).txt`
- Delete operations use Recycle Bin by default (`Microsoft.VisualBasic.FileIO.FileSystem`)
- A file-list operation ends in `RefreshAfterOperation(otherFolders)`, not a bare `Refresh()`: that is what tells the
  folder tree and the other tabs / pane showing those folders
- Read a folder for display with `ListDirectory` (items + error) and sub-folders with `TryGetSubDirectories`; an empty
  list from a failed read must never be shown or synced as "the folder is empty"
- Undo / redo actions run on a worker thread through the operation queue: they may only touch the disk
- A new `KeyBinding` in `MainWindow.xaml` has to be classified in `Services/TextBoxKeys.cs` and the `text box key
  routing` smoke test (may it fire while a text box has the focus?)
- `ViewModels/FileListViewModel.cs` has CRLF line endings, every other file LF: keep each file's endings

### Big folders / network shares
- A listing must not touch the disk per item: on a share every access is a network round trip. Type names come
  from `ShellFileInfoHelper.GetListingTypeName` (cached per extension), ordinary folders share one icon
  (`GetIcon(..., plainFolder:)`, decided from the attributes the listing already returned)
- Fill `FileListViewModel.Items` with `ReplaceAll` (one Reset), never `Add` in a loop
- Background and the list of what is still per-item: `docs/fidelity-review.md`, "Network big-folder speed"

## Current State

The app has a working UI with:
- Tabbed browsing (create/close tabs)
- Folder tree with lazy-loading
- File list with sorting by name/size/date/type
- Back/forward/up navigation
- Address bar navigation
- Breadcrumb-style address bar
- File operations (copy, move, delete, permanent delete, rename, new folder)
- Clipboard interop with Windows Explorer (`CF_HDROP` + `Preferred DropEffect`)
- Context menu and keyboard shortcuts
- Real shell icons in folder tree and file list
- Multi-select support with selection count in status bar
- Inline rename in file list (F2)
- Drag/drop copy/move in file list
- Bookmarks with persistence (`%AppData%\\CubicAIExplorer\\bookmarks.json`), distinguishing folder categories from bookmark items, persisting expanded state, and ghosting bookmarks whose target is missing
- Explorer-style natural sorting (StrCmpLogicalW) in folder tree and file list name sort; folder tree honors the hidden-files setting and only shows expanders for folders that have subfolders
- Undo/redo history for rename/copy/move/new-folder/permanent-delete
- Classic Cubic/XP-inspired theme pass
- Full toolbar with Cut/Copy/Paste/Delete/Undo/Redo/Refresh buttons
- View mode switching (Details/List/Tiles) via View menu
- New-file templates sourced from a configurable templates folder
- Search/filter bar (Ctrl+F) to filter files by name
- File properties dialog (Alt+Enter or context menu)
- Drag/drop files to folder tree nodes
- Sort indicator arrows on column headers
- Tab context menu (Duplicate, Close, Close Others)
- Status bar shows total size of selected files
- Open in Explorer from context menu
- Enter key opens selected item
- Window size/position persisted across sessions
- Quick access recent folders
- Recursive search within folders
- Address bar autocomplete with drive-root completion and debounced async suggestions
- Dual-pane mode with right-pane autocomplete
- Preview panel with async loading, folder preview, and file metadata fallback

## UI Layout (mirrors the original CubicExplorer)

The main window is deliberately shaped like the original's default layout. Keep it that way; see
`docs/fidelity-review.md` for the gap list, what was fixed, and what still needs a Windows check.

- Menu bar: File / Edit / View / Bookmarks / Sessions / Tools / Help, original item order, 16px icons
- Top toolbars: Navigation (24px icons) + View style buttons; flat `ToolbarButtonStyle` buttons, no WPF `ToolBar`
- Tab strip across the window; add-tab button follows the last tab
- Left column: tabbed panel group (Bookmarks, Quickview, Filters, Stack, plus opt-in Recent / Searches; tabs
  along the bottom, caption on top) above the Folders panel with the drive bar. Panels are toggled by
  `Is*Visible` flags on `MainViewModel`; the flag-to-tab table is `SidePanels` in `MainWindow.xaml.cs`
- Page (right of the splitter): Edit toolbar + address bar (text mode by default), then the file list
- Status bar: `x/y Selected`, `selected size / folder size`, focused item info on the right
- Shortcuts follow the original: Ctrl+1..5 toggle Folders / Bookmarks / Quickview / Filters / Stack,
  Ctrl+F File Search, Ctrl+Tab or Ctrl+PgDn/PgUp tab switching, Ctrl+W or Ctrl+F4 close tab, F4 address bar,
  F8 Quickview, F11 fullscreen
- Behaviour defaults follow the original's shipped `settings.xml`: the folder tree collapses other branches and
  centres on browse, Folder Up / Back select the folder just left, Left/Right browse in Details view, one click
  opens a folder bookmark, tabs share one fitted width (200px max)
- Toolbar icons are the original CubicExplorer PNGs in `Resources/Toolbar/` (MPL 1.1, see the NOTICE there)
- Palette is defined once at the top of `App.xaml` (flat `#DFEAF8` chrome, white borderless panels); the colours are
  the original's default "Chrome" skin (`Source/Components/SpSkins/SpTBXChromeSkin.pas`, BGR hex), and the pixel
  metrics (25px strips, 18px captions, 17px rows, 24px tree indent) are tabulated in `docs/fidelity-review.md`

## Reference Material

- Original Delphi source: `cubicexplorer-src/` (read-only reference, do not modify); a copy also lives outside the repo in `../original/` together with the original's shipped `layout.xml` / `settings.xml` and screenshots
- Security analysis of original: see `.claude/projects/` memory files
- Original was Delphi 2006, ~205 .pas files

## Guidelines for AI Assistants

1. **Read before editing** — always read a file before modifying it
2. **Build after changes** — run `dotnet build CubicAIExplorer.sln` to verify
3. **Keep it simple** — no unnecessary abstractions, no over-engineering
4. **No new NuGet packages** unless explicitly discussed and approved
5. **Windows-only is fine** — this is a WPF app, don't add cross-platform abstractions
6. **Don't modify `cubicexplorer-src/`** — it's read-only reference material
7. **Follow existing patterns** — match the style of surrounding code
8. **Security first** — all paths through `SanitizePath()`, no `Process.Start` for file ops
9. **Keep docs current** — if implementation state changes materially, update `CONTINUE.md` and related planning docs
