# Fidelity review: CubicAI Explorer vs. the original CubicExplorer

Why the rewrite "never felt like the original", and what has been done about it.

**Reference used** (kept outside the repo in `../original/`):

- `ce-googlecode/` — the original Delphi source (Google Code export, v0.95/0.96 era):
  `Source/Main.dfm` (menus, toolbars), `Source/dCE_Actions.dfm` (action captions, shortcuts),
  `BuildCE/Snapshot_configs/layout.xml` + `settings.xml` (the layout and settings the app shipped with),
  `Graphics/Toolbar_Icons/` (the toolbar icons).
- `ce-0.96-snapshot/` — a 0.96 binary snapshot with its `layout.xml`, `settings.xml`, `bookmarks.xml`.
- `screenshots/` — `overview.png`, `filters.png`, `tiles.png` from the archived cubicreality.com product page.

Status key: **FIXED** (done on branch `fable-fidelity`), **TODO**, **WONTFIX** (deliberate difference).
Gaps are ranked by how much they change the feel, biggest first.

## The short answer

The rewrite had the original's *features* but not its *shape*. The original is a white, quiet window
built from three things: a big-icon navigation toolbar, a tab bar, and a left column made of a tabbed
panel group (Bookmarks / Quickview / Filters / Stack) sitting above a Folders panel. The rewrite put a
single small toolbar with the address bar inside it at the top, stacked five separately-headed sections
down the left with thick blue splitters and rows of text buttons, and tinted everything blue.
Menus, shortcuts and the status bar were also organised differently, so muscle memory did not carry over.

## Gap list

| # | Area | Original | Rewrite (before this pass) | Status |
|---|------|----------|----------------------------|--------|
| 1 | Left column layout | Tabbed panel group on top (Bookmarks, Quickview, Filters, Stack; tabs along the bottom, caption bar on top), Folders panel below with the drive bar on its top edge | Five stacked sections (Recent, Bookmarks, Saved Searches, Drop Stack, Folders), each with a bold gradient header and a 6px blue splitter | FIXED (Quickview tab tracked as #16) |
| 2 | Toolbars | Row under the menu: Navigation toolbar with 24px icons (Back, Forward, Folder Up, Refresh, Add Tab, Close Tab, File Search) and View toolbar (view-style buttons). Edit toolbar (Copy, Cut, Paste, Delete, filter, New, New Folder) sits *inside the page*, left of the address bar | One toolbar of 16px hand-drawn vector icons with the address bar squeezed into it | FIXED |
| 3 | Toolbar icons | The CubicExplorer icon set | Flat hand-drawn vector shapes | FIXED (original PNG icons imported under MPL 1.1, see `Resources/Toolbar/NOTICE.txt`) |
| 4 | Address bar position | Inside the tab page, above the file list, to the right of the Edit toolbar | In the top toolbar, above the tab bar | FIXED |
| 5 | Colours and chrome | White panels, light toolbar background, thin neutral splitters, plain panel captions | Blue gradients on everything, blue pane borders, tinted pane backgrounds, 4–6px saturated blue splitters | FIXED |
| 6 | Bookmarks panel | Just the tree; everything else is on the context menu | Tree plus a row of "+ Bookmark / + Folder / - Remove" buttons | FIXED |
| 7 | Status bar | `0/14 Selected` · `0 Bytes / 913 KB` on the left, selected item's type/date/size on the right | `Left pane: <text>` · full path | FIXED |
| 8 | Menu structure | File / Edit / View / Bookmarks / Sessions / Tools / Help with the original item order; Bookmarks menu lists the bookmarks; Sessions is top-level; View has Toolbars and Panels submenus | Sessions nested under File, Bookmarks menu has only Add/Import/Export, View → Toolbars mixes toolbars and panels, different order and captions | FIXED (no Arrange By submenu — sorting is still by column header; Theme/Language/Customizer are WONTFIX #18) |
| 9 | Keyboard shortcuts | Ctrl+1..5 toggle Folders / Bookmarks / Quickview / Filters / Stack; Ctrl+F File Search; Ctrl+Tab / Ctrl+Shift+Tab switch tabs; Ctrl+Shift+N new file; F11 fullscreen; Alt+Left/Right; Alt+D | Ctrl+1..4 *focus* panes; Ctrl+F focuses the filter box; Ctrl+E search; no Ctrl+Tab, no F11, no Ctrl+Shift+N; Ctrl+B adds a bookmark | FIXED |
| 10 | Tabs | Folder icon + title + close button; new-tab button right after the last tab; double-click a tab closes it; middle-click closes; wheel over the tab bar switches tabs; double-click empty tab bar opens a tab | Rounded bordered pills, no icon, `x` text, `+` pinned to the far right, no double-click/wheel behaviour | FIXED (tab auto-fit sizing not done) |
| 11 | File list | Columns `Name`, `Size`, `Item type`, `Date modified`; size right-aligned; double-click empty space goes up a folder; date in the system short format | `Name`, `Size`, `Type`, `Date Modified`; size left-aligned; ISO date; 2px blue "active pane" border even in single-pane mode | FIXED (default column widths unchanged) |
| 12 | Filters panel | Panel listing the extensions in the current folder with counts and checkboxes, plus `Show Folders` / `Show All Files`, a text filter box, strict/exclude toggles, clear | A permanent "Filter:" strip above the file list with match-mode combo, history combo, "Clear on Nav" checkbox, Save button | FIXED (strict/exclude toggles map to the existing match-mode list; no exclude mode; a 'Filtered' cue in the status bar stands in for the funnel watermark) |
| 13 | Startup defaults | Bookmarks bar hidden; Recent and Saved Searches do not exist; address bar in text mode; sidebar about 215–240px | Bookmarks bar, Recent and Saved Searches all shown by default; 250px sidebar | FIXED (existing settings files are migrated once, including the address bar switching to text mode) |
| 14 | Fonts and spacing | System UI font (Segoe UI 9pt on Vista+), 17–18px rows | Tahoma 12 everywhere, bold gradient headers | FIXED by #5 (the old Tahoma window style never applied to the derived window class, so the system UI font was already in use; bold gradient headers are gone) |
| 15 | Window title | `<folder> - CubicExplorer` (PathInTitle) | Fixed `CubicAI Explorer` | FIXED |
| 16 | Quickview panel | Docked panel in the left tab group (also a Quickview tab type) | Preview column on the far right of the file area | FIXED (hidden by default to avoid loading previews nobody is looking at; the saved PreviewWidth setting is now unused) |
| 17 | Folder tree behaviour | Auto-expand on browse, auto-collapse other branches, centre on browse | Expands and scrolls to the current folder; no auto-collapse | TODO |
| 17a | Address bar mode | Path shown as editable text by default; breadcrumb view is an option | Breadcrumb by default; the persisted 'edit mode' pulled keyboard focus back into the address bar on every focus change | FIXED |
| 17b | Tree look | Dotted connector lines and +/- boxes in the Bookmarks and Folders trees, ~18px rows | Stock WPF triangles, no lines | FIXED |
| 17c | Panel and bar toolbars | Small icon toolbars (Stack toolbar, drive bar, bookmarks toolbar) | Rows of text buttons ("Copy all to...", "+ Save Current", "Delete"), boxed bookmarks bar | FIXED |
| 18 | Dockable/floating panels, toolbar customizer, skins, languages, text editor tab, plugins | Present | Absent | WONTFIX (out of scope for a look-and-feel pass) |

## Needs a Windows test

Nothing in this pass could be run (the work was done on Linux; only `dotnet build` was available).
Everything marked FIXED compiles with 0 warnings / 0 errors, but please eyeball these on Windows:

- **Left column (#1, #6)**: panel tabs along the bottom switch panels; the caption shows the active panel name; the caption X hides the panel (re-show from View); closing every panel collapses the column; dragging the splitter between the group and Folders resizes both; right-click empty space in Bookmarks shows Add Category / Add Bookmark / Refresh; right-click a bookmark shows the bookmark menu (not the shell menu).
- **Toolbars (#2–#4)**: top row shows Back / Forward / Folder Up / Refresh · Add Tab / Close Tab · Quickview / File Search, then List / Details / Tiles with the current view highlighted; all icons render (they are PNG resources loaded by pack URI — a blank button means a bad URI); disabled buttons look dimmed; Copy/Cut/Paste/Delete/Undo/Redo/New Folder sit left of the address bar above the file list; address bar breadcrumb/edit switching and autocomplete still work in the new position.
- **Colours (#5)**: chrome is flat pale blue (#DFEAF8), panels are white with no borders, splitters are 5px and the same colour as the chrome; the file list has no frame in single-pane mode and gets the blue active-pane frame only in dual-pane mode.
- **Status bar (#7)**: left shows `2/14 Selected` and `46 KB / 913 KB`; right shows the focused item's type, date and size (or `N Selected | Total Size: …` for multi-select); transfer results and command feedback still appear in the middle slot.
- **Tabs (#10)**: tabs are joined square-shouldered tabs with folder icon, title and close X; the selected tab merges with the page below; the add-tab button follows the last tab; double-click a tab closes it, middle-click closes it, double-click the empty strip opens a tab, mouse wheel over the strip switches tabs; overflow scroll buttons still appear with many tabs.
- **Shortcuts (#9)**: Ctrl+1 / Ctrl+2 / Ctrl+5 toggle Folders / Bookmarks / Stack, Ctrl+3 toggles Quickview, Ctrl+F opens File Search, Ctrl+Tab and Ctrl+Shift+Tab cycle tabs, Ctrl+Shift+N creates a file, Alt+Left / Alt+Right and the mouse back/forward buttons walk history, Ctrl+Insert / Shift+Insert copy / paste, F11 toggles fullscreen and restores the previous window state (check the taskbar is covered and that leaving fullscreen from a previously maximized window returns to maximized).
- **Menus (#8)**: File / Edit / View / Bookmarks / Sessions / Tools / Help in the original order with 16px icons; View → View Style shows the current style checked; View → Panels and View → Toolbars toggles work; the Bookmarks menu lists the bookmark tree (categories as submenus with Open All in Tabs) and clicking an entry opens it; Sessions is a top-level menu and its Load/Delete/Startup submenus still populate; Quickview and Dual Pane show a check mark when on.
- **Startup defaults (#13)**: with an existing `settings.json` from an older build, the first start shows Bookmarks + Stack tabs over Folders, no bookmarks toolbar, no Recent/Searches tabs; turning any of them back on from the View menu survives a restart (the migration must run only once).
- **Title (#15)**: the title bar reads `<current folder path> - CubicAI Explorer` and follows navigation and tab switches; Help → About shows the real build version.
- **File list (#11)**: headers read Name / Size / Item type / Date modified and clicking them still sorts (sorting maps on the header text); Size is right-aligned; dates use the regional short format; double-click on empty space goes up one folder; double-clicking a column divider or scroll bar no longer opens the selected item.
- **Filters panel (#12)**: the Filters tab lists `Show Folders (n)`, `Show All Files (n)` and one checkbox per extension with counts; ticking extensions narrows the list and bolds the row; Show All Files clears the ticks; the text box filters by name as before; the broom button clears everything; filters reset when changing folder; Ctrl+4 shows/hides the panel and focuses the text box; the status bar shows 'Filtered' while a filter is active; there is no longer a Filter strip above the file list.
- **Quickview (#16)**: the toolbar Quickview button, Ctrl+3, F7 and View → Panels → Quickview add a Quickview tab to the left panel group and select it; image / text / markdown previews render inside the narrower panel; closing it from the caption X or the same shortcuts removes the tab.
- **Address bar (#17a)**: starts in text mode showing the full path with folder icon; typing + Enter navigates and focus moves to the file list; Esc restores the path; clicking elsewhere leaves the box without focus jumping back; the breadcrumb button switches to breadcrumbs and the text button switches back, and the choice survives a restart; in breadcrumb mode clicking the empty part or Alt+D gives a temporary text box that reverts on Enter/Esc/focus loss; the Go button navigates to what was typed.
- **Trees (#17b)**: both trees draw dotted connector lines and +/- boxes; expanding/collapsing by clicking the box works; selection highlight covers icon + text; lazy-loaded folders still expand; bookmark drag-and-drop before/into/after markers still line up. Known limitation: a connector line is not redrawn after a pure reorder until the branch is collapsed and re-expanded (adding and removing siblings is handled, see pass 2).
- **Panel toolbars (#17c)**: Stack and Searches panels have icon toolbars with tooltips; drive buttons and the bookmarks toolbar (View → Toolbars → Bookmarks) are flat with the warm hover; dragging a bookmark along the bookmarks toolbar still shows the insertion mark.
- **Pass 2 fixes (code review)**: navigate through several folders by double-clicking in text mode — the address suggestion list must never open by itself, and the first click after a navigation must land where it was aimed; typing in the box still offers suggestions; type half a path, Alt+Tab away and back — the text is still there and the box still has focus; clicking elsewhere in the window still resets it to the current folder. Add a bookmark with Ctrl+B while the Stack or Filters tab is in front — the Bookmarks tab comes forward and the new bookmark is selected. Add a bookmark / create a folder so it becomes the last sibling — the previous last item's connector line now continues down to it; delete the last sibling — the new last item's line stops at it.
- **Smoke tests**: `./scripts/run-tier1-smoke-tests.ps1` has not been run since the layout change (it needs WPF). The interaction tests drive the real bookmark tree and tab strip, both of which were re-templated, so run it before merging.

## Code review (pass 2)

Every commit in `master..fable-fidelity` was read against the current tree. Fixed:

| Finding | Fix |
|---------|-----|
| With the address bar in text mode (now the default) every navigation changed the box text, which re-ran the suggestion lookup and opened the popup using the previous lookup's `IsAddressSuggestionsOpen`. The popup is `StaysOpen=False`, so it would also swallow the next click. On `master` the same code ran against a collapsed, zero-width box, so it was not visible there. | `AddressBar_TextChanged` only looks up suggestions while the box has keyboard focus and holds something other than the current path. |
| Leaving the application (Alt+Tab) counted as leaving the address box and threw away a half-typed path. | `AddressBar_LostFocus` ignores focus changes with no new focus target. |
| "Scroll to the new bookmark" did nothing unless the Bookmarks tab happened to be in front: a `TabControl` only keeps the selected tab's content in the visual tree, so the tree had no item containers. | The request selects the Bookmarks tab first (when the panel is shown). |
| Tree connector lines were computed once per item (the limitation noted under #17b). | The last-sibling trigger also binds the parent's `Items.Count`. Still not recomputed for a pure reorder (`Move`), which does not change the count. |

Checked and left alone (behaviour matches the original source, or is unchanged from `master`):

- Multi-select status text shows the *folder* total after `Total Size:` — that is what `CE_StatusBar.pas` does.
- Mouse wheel up over the tab strip selects the *next* tab — same as `CE_SpTabBar.pas`.
- The settings migration keys on the literal `"LayoutVersion"`; the serializer uses default (Pascal-case) names, so it runs once. Preferences and `SaveSettings` mutate the loaded settings object and keep the new `ShowFolders` / `ShowFilters` / `LayoutVersion` values.
- Enter on a path that does not resolve: focus moves to the file list and the lost-focus handler resets the box, so no stale text is left behind.
- Saved window layouts do not record Folders / Filters / Stack visibility (Stack was not recorded on `master` either).

Could not confirm without running WPF — worth a look on Windows:

- The bookmark item context menu binds its commands with `RelativeSource AncestorType=Window` from inside a `ContextMenu` (unchanged from `master`). If Open / Rename / Delete there do nothing, that binding is why.
- Suggestions while typing appear one keystroke late: the popup is opened from `IsAddressSuggestionsOpen` at the moment of the keystroke, but the lookup that sets it finishes 100 ms later (unchanged from `master`).
- The Recent-filters combo is bound two-way to `FilterText`; switching tabs swaps its item list and may write an empty filter into the newly active tab (unchanged from `master`, it only moved into the Filters panel).
- Closing the window while fullscreen saves it as maximized, even if it was a normal window before F11.
- The file list's XAML-declared date column formats with WPF's default `en-US` culture; it is replaced by the code-built column (which uses the regional format) as soon as the view model is bound, so it should never be seen.

## Notes for whoever resumes this

- Build check used throughout: `dotnet build CubicAIExplorer.sln -p:EnableWindowsTargeting=true`.
- The smoke tests assert on literal strings in `MainWindow.xaml`; when a fix renames or moves something
  the matching assertion in `tests/CubicAIExplorer.SmokeTests/Program.cs` is updated in the same commit.
- Rewrite-only features (dual pane, saved searches, recent folders, drop-stack batch buttons, tab
  colours/locking, layouts) are kept, but moved out of the default view where the original had nothing.
