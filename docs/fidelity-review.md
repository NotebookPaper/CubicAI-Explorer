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
| 8 | Menu structure | File / Edit / View / Bookmarks / Sessions / Tools / Help with the original item order; Bookmarks menu lists the bookmarks; Sessions is top-level; View has Toolbars and Panels submenus | Sessions nested under File, Bookmarks menu has only Add/Import/Export, View → Toolbars mixes toolbars and panels, different order and captions | FIXED (Arrange By added in pass 3; Theme/Language/Customizer are WONTFIX #18) |
| 9 | Keyboard shortcuts | Ctrl+1..5 toggle Folders / Bookmarks / Quickview / Filters / Stack; Ctrl+F File Search; Ctrl+Tab / Ctrl+Shift+Tab switch tabs; Ctrl+Shift+N new file; F11 fullscreen; Alt+Left/Right; Alt+D | Ctrl+1..4 *focus* panes; Ctrl+F focuses the filter box; Ctrl+E search; no Ctrl+Tab, no F11, no Ctrl+Shift+N; Ctrl+B adds a bookmark | FIXED |
| 10 | Tabs | Folder icon + title + close button; new-tab button right after the last tab; double-click a tab closes it; middle-click closes; wheel over the tab bar switches tabs; double-click empty tab bar opens a tab | Rounded bordered pills, no icon, `x` text, `+` pinned to the far right, no double-click/wheel behaviour | FIXED (auto-fit sizing, drag-hover switching and drop-on-tab added in pass 3, see #19) |
| 11 | File list | Columns `Name`, `Size`, `Item type`, `Date modified`; size right-aligned; double-click empty space goes up a folder; date in the system short format | `Name`, `Size`, `Type`, `Date Modified`; size left-aligned; ISO date; 2px blue "active pane" border even in single-pane mode | FIXED (default column widths set in pass 3; name-only selection highlight is #27) |
| 12 | Filters panel | Panel listing the extensions in the current folder with counts and checkboxes, plus `Show Folders` / `Show All Files`, a text filter box, strict/exclude toggles, clear | A permanent "Filter:" strip above the file list with match-mode combo, history combo, "Clear on Nav" checkbox, Save button | FIXED (strict/exclude toggles map to the existing match-mode list; no exclude mode; a 'Filtered' cue in the status bar stands in for the funnel watermark) |
| 13 | Startup defaults | Bookmarks bar hidden; Recent and Saved Searches do not exist; address bar in text mode; sidebar about 215–240px | Bookmarks bar, Recent and Saved Searches all shown by default; 250px sidebar | FIXED (existing settings files are migrated once, including the address bar switching to text mode) |
| 14 | Fonts and spacing | System UI font (Segoe UI 9pt on Vista+), 17–18px rows | Tahoma 12 everywhere, bold gradient headers | FIXED by #5 (the old Tahoma window style never applied to the derived window class, so the system UI font was already in use; bold gradient headers are gone) |
| 15 | Window title | `<folder> - CubicExplorer` (PathInTitle) | Fixed `CubicAI Explorer` | FIXED |
| 16 | Quickview panel | Docked panel in the left tab group (also a Quickview tab type) | Preview column on the far right of the file area | FIXED (hidden by default to avoid loading previews nobody is looking at; the saved PreviewWidth setting is now unused) |
| 17 | Folder tree behaviour | Auto-expand on browse, auto-collapse other branches, centre on browse; middle-click opens a folder in a new tab | Expands and scrolls to the current folder; no auto-collapse | FIXED (pass 3; always on, there is no option to turn it off) |
| 17a | Address bar mode | Path shown as editable text by default; breadcrumb view is an option | Breadcrumb by default; the persisted 'edit mode' pulled keyboard focus back into the address bar on every focus change | FIXED |
| 17b | Tree look | Dotted connector lines and +/- boxes in the Bookmarks and Folders trees, ~18px rows | Stock WPF triangles, no lines | FIXED |
| 17c | Panel and bar toolbars | Small icon toolbars (Stack toolbar, drive bar, bookmarks toolbar) | Rows of text buttons ("Copy all to...", "+ Save Current", "Delete"), boxed bookmarks bar | FIXED |
| 19 | Tab sizing and drag | `Tabs.AutoFit`: all tabs the same width, 200px until the strip is full, then they shrink together. Hovering a file drag over a tab for 1s switches to it; dropping on a tab copies/moves into its folder | Tabs as wide as their title; no drag interaction with tabs | FIXED (tabs stop shrinking at 90px and the rewrite's scroll/overflow buttons take over, where the original shrinks without limit) |
| 20 | Tab context menu | Add Tab, Duplicate Tab · Close Tab, Close Other Tabs, Close Tabs on Left, Close Tabs on Right · Undo Tab Close | Different order and captions, no Add Tab | FIXED (rewrite-only Lock Tab / Tab Color follow at the end) |
| 21 | File list keyboard feel | `SelectPreviousFolder`: after Folder Up / Back the folder you came from is selected. `ArrowBrowse`: in Details view Left = Folder Up, Right = open | Nothing selected after going up; arrows only move the caret | FIXED (Right only enters folders — it does not launch files, a deliberate difference) |
| 22 | Bookmarks single click | `BookmarksPanel.SingleClickMode` is on: one click on a folder bookmark browses to it; Alt+click opens a new tab | Double-click to open | FIXED (navigates on mouse-up so drag-reordering still works; file bookmarks still need a double-click, as in the original) |
| 23 | Remaining shortcuts | Ctrl+F4 closes the tab, Ctrl+PgDn / Ctrl+PgUp switch tabs, F4 focuses the address bar, F8 Quickview | Missing; Alt+D was wired to `Key.D`, which WPF never reports while Alt is down | FIXED (F7 still toggles Quickview too; the original's F7 text editor is WONTFIX #18) |
| 24 | Menus: leftovers | View → Arrange By, View → Always On Top, Tools → Map / Disconnect Network Drive | Absent | FIXED (Always On Top is not persisted) |
| 25 | Default column widths | Name 241, Size ~96, Item type 120, Date modified 120 | 350 / 100 / 120 / 160 | FIXED (Date modified is 130 so a 12-hour regional date fits; only applies when no column layout has been saved) |
| 26 | Show Extensions | View → Show Extensions, off by default (names are shown without their extension, as in the screenshots) | Extensions always shown | TODO — needs a decision: hiding extensions by default is faithful but makes `invoice.pdf.exe` look like a PDF. Suggest adding the toggle and leaving it on |
| 27 | File list selection look | `FullRowSelect` off: only the name (icon + label) is highlighted, the other columns stay plain | Stock WPF full-row highlight | TODO — needs a custom `ListViewItem` template that also works for List and Tiles; not something to do blind, wants a Windows session |
| 28 | File list background menu | The shell background menu with CE's own items merged in: View, Arrange By, Group By, Refresh, Paste, Paste Shortcut, Copy Path, Create Symbolic Link | The plain shell background menu (or the rewrite's own menu when shell menus are off) | TODO (means inserting items into the native `HMENU` in `ShellContextMenuHelper`) |
| 29 | New tab location | New tabs open at My Computer (`NewTabType` 2) | New tabs open at the startup folder or the user profile | WONTFIX for now (the rewrite has no virtual-folder view) |
| 30 | Menu and popup colours | Chrome skin: popup body `#F2F7FD` with a `#B2B2B2` border, hot item `#A9C9F9`, menu-bar hot item `#F2F6FB` / `#CFD6DE` | Stock WPF menu look | TODO — needs full `MenuItem` templates (four roles); not something to write blind |
| 31 | Tiles icon size | 48px shell icons | The shell's 32px icon centred in a 48px box | TODO (needs `SHGetImageList` / `SHIL_EXTRALARGE` in `ShellIconService`) |
| 32 | Tree selection extent | Only the label is highlighted, the icon stays plain | Icon + label highlighted | TODO (goes with #27) |
| 33 | Header alignment | The Size caption is right-aligned like its cells | All captions left-aligned | FIXED (pass 5) |
| 34 | Back / Forward history drop-downs, drive bar grip | Small arrow beside Back and Forward opens the history list; the drive bar has a grip | Absent | FIXED (pass 5; the arrows are always enabled and do nothing when there is no history) |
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
- **Panel toolbars (#17c)**: Stack and Searches panels have icon toolbars with tooltips; drive buttons and the bookmarks toolbar (View → Toolbars → Bookmarks) are flat with the white hover (pass 4); dragging a bookmark along the bookmarks toolbar still shows the insertion mark.
- **Pass 2 fixes (code review)**: navigate through several folders by double-clicking in text mode — the address suggestion list must never open by itself, and the first click after a navigation must land where it was aimed; typing in the box still offers suggestions; type half a path, Alt+Tab away and back — the text is still there and the box still has focus; clicking elsewhere in the window still resets it to the current folder. Add a bookmark with Ctrl+B while the Stack or Filters tab is in front — the Bookmarks tab comes forward and the new bookmark is selected. Add a bookmark / create a folder so it becomes the last sibling — the previous last item's connector line now continues down to it; delete the last sibling — the new last item's line stops at it.
- **Folder tree (#17, pass 3)**: expand a couple of unrelated branches with the + boxes, then browse somewhere else (double-click in the file list, address bar, a bookmark) — every branch not leading to the new folder closes and the new folder sits in the vertical middle of the tree; a deep folder whose name runs off the right edge is pulled to the left edge. Clicking a node in the tree does the same without the tree jumping under the mouse in a confusing way. Right-clicking a node must not collapse anything. Middle-click a node opens it in a new tab. Switching tabs re-syncs (and collapses) the tree.
- **Select previous folder / arrow browse (#21)**: enter a folder, press Backspace — the folder you left is selected, scrolled into view, and Down/Up continue from it (this is the part most likely to need a tweak: the handler focuses the row only if the list had keyboard focus or nothing had it). Same after Alt+Left and after double-clicking empty space. In Details view Left goes up and Right enters the selected folder; in List/Tiles the arrows move normally; arrows inside the inline-rename box and the address bar are unaffected.
- **Tabs (#19, #20)**: one tab is 200px wide; add tabs until the strip is full — they narrow together, titles trim with an ellipsis, the close X stays at the right edge; below 90px the scroll and overflow buttons appear; resizing the window re-fits; no flicker when a tab is added. Drag a file from the list over another tab and hold for a second — that tab comes forward; drop on a tab — the file is copied/moved into that tab's folder (Ctrl = copy, Shift = move). Right-click a tab: Add Tab, Duplicate Tab, Close Tab, Close Other Tabs, Close Tabs on Left / Right, Undo Tab Close (does nothing when no tab was closed), then Lock Tab and Tab Color.
- **Bookmarks single click (#22)**: one click on a folder bookmark browses to it; Alt+click opens it in a new tab; clicking the +/- box of a category only expands it; dragging a bookmark to reorder does not navigate; a file bookmark still opens on double-click only.
- **Shortcuts (#23)**: Ctrl+F4 closes the tab; Ctrl+PgDn / Ctrl+PgUp switch tabs; F4 and Alt+D put the caret in the address bar; F8 toggles Quickview.
- **Menus (#24)**: View → Arrange By shows the current sort column checked and re-sorts ascending when another is picked (column header arrows follow); View → Always On Top keeps the window above others; Tools → Map Network Drive / Disconnect Network Drive open the Windows dialogs and the drive bar updates afterwards.
- **Column widths (#25)**: with no saved column layout (delete `DetailsColumns` from `settings.json`), Details opens with Name 241 / Size 96 / Item type 120 / Date modified 130 and the date is not cut off.
- **Smoke tests**: `./scripts/run-tier1-smoke-tests.ps1` has not been run since the layout change (it needs WPF). The interaction tests drive the real bookmark tree and tab strip, both of which were re-templated, so run it before merging. Pass 3 adds two things they may notice: a plain click on a bookmark now navigates, and tabs have a fitted width (the overflow test's 13 tabs in a 720px window still overflow at the 90px minimum).
- **Crash fixes (2026-12-16)**: the two reported crashes (right-click menu, copying folders across a network) have exact repro steps in "Crash fixes (2026-12-16)" below. Walk those first.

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

## Pass 3

Worked through the remaining gap-list items and re-read `Main.dfm`, `dCE_Actions.dfm`, `fCE_BookmarkPanel.dfm`,
the shipped `settings.xml` and the tab / tree / file-view units for defaults the first pass missed. Rows #17 and
#19–#25 above were fixed; #26–#28 are the open items, each with the reason it was not done blind.

Checked and already matching: the main menu order (File / Edit / View / Sessions / Tools), the bookmark panel
context menu, Backspace = Folder Up, double-click empty space = Folder Up, closing the last tab opens a new one
(`ExitOnLastTabClose` off), new and opened tabs are selected, hidden files off by default.

Not carried over on purpose: Help → Home Page / Forum / Donate / Check For Updates (dead links), Transparency,
Text Editor (F7), Workspace panel (Ctrl+6, Ctrl+E), Archiver panel, Info Bar, Checkbox Selection, Filmstrip /
Thumbnails / Large / Small icon view styles.

Found on the way, not fixed: the drive bar and tree roots are only read at startup, so a USB drive plugged in
later does not appear (Map / Disconnect Network Drive now reload them; nothing else does).

## Pass 4 — visual polish

Two sources, both exact rather than eyeballed:

- **Colours**: the original's default skin is `Chrome` (`settings.xml` → `<Skin>Chrome</Skin>`), defined in
  `Source/Components/SpSkins/SpTBXChromeSkin.pas`. Delphi colours are `$BBGGRR`, so `$f8eadf` is `#DFEAF8`.
- **Metrics**: pixel scans of `screenshots/overview.png`, `filters.png`, `tiles.png` (940x652, 100% DPI, client
  area starts at x=8, y=30). `Main.dfm` only carries design-time sizes (`TopToolDock` 59px, which the scan
  confirms); the first-run window size comes from the shipped `settings.xml` (916x669).

| Element | Original | Rewrite before | Now |
|---------|----------|----------------|-----|
| Toolbar button hover | white → `#ECF3FB`, border `#D3DAED` | gold `#FDEEB3` / `#E5C365` | as original |
| Toolbar button pressed | `#F3F7FD` → `#E3ECF8`, border `#B2B2B2` | gold `#FBDB8C` | as original |
| Current view style button | blue `#ACCCFC` → `#98BCE7`, border `#A8A8B0`; darker when hovered | gold; lost its latch colour on hover | as original (latched via `Tag="Checked"`) |
| Separators, grips | `#B2B2B2`, inset 5px top and bottom | blue-grey, inset 3px | as original |
| Tab strip | 25px, gradient `#98BCE7` → `#8CADD5`, `#708298` line above and below, tabs start 2px in | 26px flat `#91B3DD`, line below only | as original |
| Inactive tab | border `#95ADCB`, hot `#C6D6EA`, same top edge as the selected tab | border `#708298`, 1px lower | as original |
| Tab close glyph | grey `#6D6D6D` | black | as original |
| Gap under the tab strip | 3px of chrome | none | 3px |
| Panel caption | 18px, text 2px in | 20px, text 4px in | as original |
| Panel-group tabs | selected: chrome-coloured box with `#708298` sides and bottom; others: plain text and a 9px `#B2B2B2` divider | selected: white box; no dividers | as original |
| In-page toolbars (Edit, drive bar, panel toolbars) | lighter along the top edge; drive bar 26px | flat; drive bar 22px | as original |
| Tree | 24px per level, +/- box centred 12px in, 17px rows | 19px per level, 18px (Bookmarks) / 20px (Folders) rows | as original |
| Details header | flat `#F2F7FD`, `#E0E0E0` rules, captions left, 23px | stock WPF header, captions centred | as original (hover uses the skin's white lift) |
| File rows | 17px apart, icon 4px in, name 4px after it | about 20px, icon 11px in | 17px (Details and List) |
| Tiles | 218x58 tiles, name / size / type in the list font | bold name over small grey type, 16px icon scaled to 32 | original layout, native 32px icon (#31) |
| Status bar | 25px, `#B2B2B2` dividers, size grip | about 22px, theme dividers, no grip | as original |
| Menu row | 25px | about 19px | padded to about 25px |
| First-run window | 916x669, left column 241px | 1100x700, 230px | as original (only without a saved window position) |

Checked and already right: chrome `#DFEAF8`, menu/caption/status gradients (`#F2F7FD` → `#DFEAF8`, two were a
shade off and now use the skin's values), 5px splitters in the chrome colour, address box border `#8CADD5` and
22px height, toolbar button pitch (31px large / 23px small), 200px tabs, dotted tree lines `#A0A0A0`, toolbar
contents (the `.dfm` Navigation toolbar is Back / Forward / Folder Up / Refresh · Add Tab / Close Tab · Text
Editor / File Search — the screenshots show a later, customised set).

Self-review of the pass 4 commits found one thing worth changing: the status bar divider style was based on the
theme's separator style and assumed its template honours `Background`; it now has its own template.

Needs a Windows test (pass 4) — all of it is XAML that only the build has seen:

- **Hover colours**: toolbar buttons, panel caption X and tab X lift to white with a pale border; pressing darkens
  slightly; the current view-style button is blue and stays blue (a little darker) under the mouse.
- **Tab strip**: 25px high with a dark line above and below; the selected tab is open at the bottom and all tabs
  share one top edge; the close X is grey; tab titles are not clipped vertically.
- **Panel group tabs**: the selected tab is a pale-blue box hanging from the line, the others are bare captions
  with a short grey divider after each; no doubled line between the selected tab and its left neighbour.
- **Captions and gap**: captions are 18px and the X is not clipped; there is a 3px pale band between the tab strip
  and the panels and no white showing anywhere the window background used to show through (the root panel is
  now chrome-coloured — look at the search bar row and the area behind the panels).
- **Trees**: 24px indent; connector lines meet the +/- boxes and reach the icons; rows are 17px and text is not
  clipped; bookmark drag markers still line up; browsing still centres the folder (the scroll code's expander
  width constant changed with the indent).
- **File list**: header captions are left-aligned on a flat pale header; dragging a column edge resizes it and
  double-clicking the edge auto-sizes (the header template was replaced, so the gripper is new); clicking a
  header still sorts and shows the arrow; dragging a header to reorder still works; rows are 17px with a fill-only
  selection (no outline); inline rename (F2) still lands on the name; List rows are 17px; Tiles show a crisp
  32px icon with name / size / type and folders show two lines.
- **Status bar**: 25px, grey dividers visible, resize grip in the corner and nothing drawn underneath it; the
  grip disappears when maximized / fullscreen.
- **First run**: with no `settings.json` the window opens at 916x669 with a 241px left column.
- **Big folder on a network share (speed pass, 2026-12-14 — see "Network big-folder speed" below)**: the point
  of the pass, and none of it could be timed here. With a build from before `229d9e0` and one from after, open a
  share folder holding ~1000 sub-folders (UNC path and mapped letter) and compare, in each of **Details, List and
  Tiles**: time until the list shows, scrolling top to bottom, clicking a column header to re-sort, typing in the
  Filters box, F5. Then the tree: click the folder's + box in the Folders panel (children should appear at once;
  on a slow link some expanders disappear a moment later as the folders without sub-folders are found) and browse
  into the folder so the tree expands it by itself.
- **Nothing should look different (speed pass)**: the Item type column reads the same as before for folders, files
  with and without extension, `.exe`, `.lnk`, `.zip`; folder icons are unchanged, including folders with their own
  icon (Documents, Downloads, a OneDrive folder, any folder with a `desktop.ini` icon — those are read-only or
  system folders and still looked up one by one) in the file list *and* the tree; sort order and folders-first are
  unchanged; sorting or filtering still drops the selection as before; Backspace still selects the folder just left.
- **Tiles (speed pass) — the riskiest change, a hand-written virtualizing panel that has never been run**: tiles
  fill rows left to right and the list scrolls **vertically** (see the note below — the old panel may have shown
  one endless row); resizing the window re-flows the columns; mouse wheel, scrollbar drag, PgUp/PgDn, Home/End and
  the arrow keys all move sensibly and the focused tile stays visible; Ctrl+A and Shift+click
  select across tiles that were never scrolled into view; Backspace out of a sub-folder scrolls to and selects
  the folder just left; F2 rename on a tile still works;
  View → Group By in Tiles still shows grouped tiles (old panel) and switching back to None works. If Tiles
  misbehaves, the one-line way back is `<WrapPanel Orientation="Horizontal" />` in `TileItemsPanelTemplate`
  (`App.xaml`).
- **Smoke tests (speed pass)**: six new ones, names starting `big folder:` / `folder tree shows children`; they
  build a 5000-folder + 2002-file temp folder once (a few seconds) and print `TIMING` lines — worth pasting back.
  They compare every cached type name and the shared folder icon against the old per-item lookup, so a mismatch
  there is a real "it looks different" finding, not a test bug.
- **Review fixes (2026-12-14, `086af6c`..`bd9e9b1`; built only, the tree part also run on Linux against a fake slow
  share)** — one check per fix:
  - *Tiles scroll bar* (`086af6c`): scroll halfway down a big folder in Tiles, then click the current sort again
    (Arrange By) or press F5 — the list jumps to the top **and the scroll bar thumb goes to the top with it**.
  - *Tiles keyboard* (`17c4d91`): End, Home, Shift+End, Shift+Home, PgDn held down, and typing the first letters of a
    name far down the list — the target tile is scrolled into view, focused and selected (Shift: the whole range).
    Enter a sub-folder far down a big folder and press Backspace — the folder just left is selected and visible
    even though the list was only just refilled. `BringIndexIntoView` now forces a layout (`UpdateLayout`) before
    and after scrolling; if holding an arrow key in Tiles feels slower than in Details, that is where to look.
  - *Junctions / mount points* (`801e363`): a junction (`mklink /J`), a folder symlink, a volume mounted in a folder
    and a OneDrive folder show their real icon (shortcut overlay, drive icon) and type again, in the file list
    and the tree; they are looked up one by one, as read-only / system folders are.
  - *Tree, Show Hidden mid-check* (`761c55b`, `bd9e9b1`): expand the big share folder in the tree and, while expanders
    are still disappearing, toggle Show Hidden Files — afterwards only folders with sub-folders have a + box
    (before: the ones not reached yet kept a + for good). Toggling it when nothing is running should cause no
    burst of network traffic for the folders already shown.
  - *Tree, browse away mid-check* (`3d2e448`): expand the big share folder, then at once browse to another drive (the
    branch collapses) — the checks stop after the batch in flight (at most 32 folders; watch the network in
    Resource Monitor). Expand the folder again: the remaining + boxes sort themselves out. Same after Tools →
    Map / Disconnect Network Drive, which rebuilds the tree.
  - *Move* (`260bacb`): nothing to see — no code moves items in the list today.
  - Three smoke tests were added or extended (`folder tree: a reload during ...`, `folder tree: collapsing
    stops ...`, plain-folder attributes in `big folder: one icon lookup ...`); not run under Windows yet. The
    two tree tests use 5 ms-per-check fake delays and fixed waits, so a failure on a very slow or very busy
    machine may be timing — rerun before believing it.

## Pass 5 — second code review

`master..fable-fidelity` was read again from scratch (view models, services, code-behind, both XAML files in
full), without relying on the pass 2 notes. Fixed:

| Finding | Fix |
|---------|-----|
| `6a3a7fb` rewrote `FileListViewModel.cs` with LF line endings (it is the one CRLF file in the repo), so the branch showed 4293 changed lines there for a 211-line change — unreviewable and a guaranteed merge conflict. | CRLF restored; the diff against `master` is 211 added lines again. |
| A bookmark click was acted on twice: the tree's `Selected` handler (from `master`) navigates on mouse-down and the pass 3 single-click handler navigates on mouse-up. Harmless for a plain click, but Alt+click browsed the current tab *and* opened a new one, and pressing the mouse to drag-reorder a bookmark navigated to it. | `BookmarkItem_Selected` no longer navigates while the left button is down; the mouse-up handler is the only path for clicks. Keyboard selection still navigates. Ctrl/Shift+click now only select. |
| Dropping files on the tab of the folder they are already in made `name (2)` copies (or a no-op move), and the tab offered itself as a target. | Such a tab is not a drop target (`GetFileDropTab`). |
| The first draft of the history arrow style put a `Path` element in a style setter; two buttons sharing one element throws at load. | Caught on re-read before commit; the arrow is a `ContentTemplate`. |

Then the open rows that could be done without seeing the screen: #33 (Size caption right-aligned) and #34
(Back / Forward history drop-downs, drive bar grip). `NavigationService.GoBack` / `GoForward` take a step count
and raise `Navigated` once, so a jump of five entries loads one folder, not five. A locked tab opens the picked
folder in a new tab, as plain Back does.

Checked and left alone:

- Every `Resources/Toolbar/...png` named in XAML exists (a missing one would throw when the window loads).
- Status sizes switch to KB above 1024 bytes, not at 1024 — that is `CE_StatusBar.pas` (`i > 1024`).
- Navigating to the folder already shown is a no-op in `NavigationService`, so the remaining double triggers
  (a double-click on a bookmark) do not add history entries.
- `CollapseOutsidePath` meets the tree's "Loading..." placeholder nodes; they have no children and are never
  expanded, so nothing happens to them.
- The wheel / double-click / drop handlers on the tab strip sit on the strip only; the `TabControl`'s content is
  empty, so they cannot fire over the file list.
- Backspace / Delete / Ctrl+C window key bindings do not fire while typing: `TextBox` handles those keys first.

Still open after this pass: #26 (Show Extensions — needs David's decision on the default), #27 / #32 (label-only
selection), #28 (items in the native shell background menu), #30 (menu skin), #31 (48px Tiles icons via
`SHGetImageList`; a wrong COM declaration there crashes the process rather than throwing, so not blind).
Cosmetic leftover: View → Columns and Group By still say `Type` / `Date Modified` where the headers say
`Item type` / `Date modified`.

Needs a Windows test (pass 5):

- **Bookmarks click**: click an unselected folder bookmark — it browses once, on release. Alt+click an
  *unselected* bookmark — a new tab opens and the current tab stays where it was. Press on a bookmark and drag
  it to reorder — no navigation. Up/Down in the tree still browse. Ctrl+B / the smoke tests' programmatic
  selection still navigate. This is the change most worth checking: if a click on a bookmark now does nothing,
  the mouse-up handler is not seeing the item and the `Mouse.LeftButton` test in `BookmarkItem_Selected` is why.
- **Drop on tab**: drag a file over its own tab — "no drop" cursor, the tab does not come forward, dropping does
  nothing; other tabs still accept it.
- **History drop-downs**: browse four or five folders; the small arrow right of Back lists them nearest first
  with folder icons, a drive root shows as `C:\`; picking the third entry goes there in one step and Forward
  then holds three entries; the Forward arrow mirrors it; with no history the arrow does nothing. The arrow
  buttons are as tall as Back / Forward and share their hover look; the toolbar is about 20px wider than before.
- **Size header**: the `Size` caption sits at the right edge of its column, sort arrow included; the other
  captions stay left; resizing and reordering the Size column still work.
- **Drive bar**: a dotted grip at the left end, drive buttons scroll beside it when the panel is narrow.

## Network big-folder speed (2026-12-14)

Report: a folder on a network drive holding ~1000 sub-folders opens very slowly; small folders are fine. There is
no item limit; the cost was per item, and on a share every per-item disk access is one or more network round
trips. Not a fidelity change — nothing is meant to look different — but it is on this branch, so it is recorded
here. What was found, per suspect:

| Where | What it cost per item | Fix | Commit |
|-------|----------------------|-----|--------|
| `FileSystemService.CreateItem` → `ShellFileInfoHelper.TryGetTypeName` (file list **and** every tree child, autocomplete, breadcrumb drop-down) | `File.Exists` + `Directory.Exists` + `SHGetFileInfo` on the real path, just for the Item type text | `GetListingTypeName`: the shell is asked once per extension, and once for "plain folder", with `SHGFI_USEFILEATTRIBUTES` (no disk access); cached for the session | `229d9e0` |
| `GetDirectoryContents` | the folder was enumerated twice (folders, then files) | one `EnumerateFileSystemInfos` pass, folders still first | `229d9e0` |
| `ShellIconService` folder icons — file list rows, every tile, **every tree node** | `Directory.Exists` + `SHGetFileInfo` on the folder, **on the UI thread**, cached per path (so never shared) | ordinary folders share one generic-folder cache entry and are not touched; the listing's attributes say which ones are ordinary | `2d8ccf8` |
| `FolderTreeNodeViewModel.LoadChildEntries` | `HasSubDirectories` (an existence check plus a directory enumeration) for every child before any child was shown | 200 ms budget up front, the rest in the background four at a time after the children are shown; the existence check is gone | `8b86c1a` (+ `229d9e0`) |
| `FileListViewModel.ApplyFilter` / `ApplySearchResults` | `Items.Clear()` then one `Add` — one `CollectionChanged` — per item, on every load, sort, refresh and filter keystroke | `RangeObservableCollection.ReplaceAll`: one Reset for the emptied list, one for the new content | `c6fec22` |
| Tiles `ItemsPanel` | a plain `WrapPanel`: a container, template and 32px icon for every item | `Controls/VirtualizingWrapPanel` (own code, no package) builds the rows in view plus one above and below | `27d7de9` |

How "nothing looks different" is kept:

- **Type text**: a file's shell type name depends only on its extension, a folder's is the same for every plain
  folder. Folders the shell may treat specially — it only reads `desktop.ini` in folders marked read-only or
  system — and drives still go through the old per-path lookup. The smoke test compares all 7002 items.
- **Icons**: file icons were already per extension (so `.exe` / `.lnk` / `.ico` files all showed the generic icon
  of their type before, and still do — no per-file lookups were added). The same read-only/system rule decides
  which folders keep the per-path lookup. A `FileSystemItem` / tree node whose attributes are unknown (0) goes the
  old way. The smoke test compares the shared icon's pixels with the per-folder one.
- **Selection**: a single Reset would have made WPF *keep* the selection across a sort or filter
  (`Selector.LocateSelectedItems`); before, `Clear()` dropped it. `ReplaceAll` therefore raises a Reset for the
  emptied list first. Keeping the selection across a sort is what the original does and would be a one-line
  change (drop that first Reset) — left for David to decide.
- **Tree expanders**: unchecked children start with an expander (Explorer does the same for network folders) and
  lose it once found to have no sub-folders; the end state is the old one. On a local disk all children are
  checked within the 200 ms, so nothing changes there.

Things noticed and **not** changed:

- **Tiles may have been a single row.** A `WrapPanel` inside the `ListView`'s `ScrollViewer` (horizontal bar
  `Auto`) is measured with unlimited width, so it never wraps: the old Tiles view was very likely one long row
  scrolled sideways. The new panel wraps at the viewport width and scrolls vertically, like the original's
  `tiles.png`. Grouped Tiles still use the `WrapPanel` and will still show one row per group; setting
  `ScrollViewer.HorizontalScrollBarVisibility="Disabled"` for Tiles would fix that too (not done blind).
- **A grouped list is not virtualized** (WPF turns virtualization off under a `GroupStyle`): View → Group By on
  a big folder builds every row. `VirtualizingPanel.IsVirtualizingWhenGrouping="True"` would fix it but changes
  how grouped lists scroll, so it wants a look on Windows.
- **The folder tree is not virtualized**: 1000 children are 1000 `TreeViewItem`s. Their data is cheap now, the
  containers are not free. Turning virtualization on would break the centre-on-browse code, which walks realized
  containers (`FindTreeViewItemByData`).
- **Tree sync stops one level short after a jump**: `ExpandToPathAsync` sets `IsExpanded` (which starts the
  load) and then awaits `LoadChildrenAsync`, which returns at once because a load is already running — so the
  child is looked for among children that have not arrived. Browsing down one folder at a time hides it (the
  parent is loaded by then); jumping to a deep path by address bar or bookmark leaves the tree expanded only
  down to the first folder that was not loaded yet. Old behaviour, not touched; the fix is for
  `LoadChildrenAsync` to hand back the running load's task.
- Per navigation (not per item), still on the UI thread: `DirectoryExists` in `PrepareDirectoryLoad`,
  `GetDisplayName` for the tab title (two existence checks + a shell call) and the address-bar icon
  (`Directory.Exists` + a shell call). On a dead share each can block for the network timeout.
- There is no folder change watcher (`FileSystemWatcher` is only used for the settings / bookmarks JSON), so no
  reload storms.
- The type-name and icon caches live for the session: a file association changed while the app runs shows the
  old text / icon until restart (icons already behaved this way).
- Invert Selection is O(n²) (`selected.Contains` per item, then one `SelectedItems.Add` each) — slow on
  thousands of items, unrelated to opening a folder.

Verified here: `dotnet build CubicAIExplorer.sln -p:EnableWindowsTargeting=true` after every commit, 0 warnings /
0 errors. `RangeObservableCollection` and the new tree loading were also run on Linux in a scratch project against
a fake file system (1000 children at 3 ms per check: shown after 0.2 s instead of 3 s, expanders settled after
1 s, same final state). The WPF behaviour the panel and the Reset handling rely on was read in the dotnet/wpf
8.0 sources (`VirtualizingPanel.OnItemsChangedInternal`, `Panel.ResetChildren`, `Selector.OnItemsChanged`,
`ItemsControl.OnBringItemIntoView`, `ItemsPresenter` → `HookupScrollingComponents`). **Nothing was run under
WPF, and no smoke test was run** — the Windows items are in "Needs a Windows test" above.

## Crash fixes (2026-12-16)

Two reports from daily use on Windows, no stack trace: (1) right-clicking folders / items, for example to create a
new folder, closes the program; (2) copying folders across a network closes the program. Found by reading the code
on Linux; nothing here has been run under WPF.

### What was wrong

| # | Commit | Defect | Status |
|---|--------|--------|--------|
| 0 | `155d507` | No `DispatcherUnhandledException` / `AppDomain.UnhandledException` / `UnobservedTaskException` handler anywhere: any unhandled exception closed the window silently. Now logged to `%LOCALAPPDATA%\CubicAIExplorer\crash.log`; a UI-thread exception shows a message box with the log path and the app keeps running. | groundwork |
| 1 | `40c779e`, `a5fc2cc` | Shell context menu (`ShellContextMenuHelper`, on by default): `IContextMenu2` / `IContextMenu3` were declared without repeating their base interface's methods, so `HandleMenuMsg` / `HandleMenuMsg2` called vtable slot 3 = `QueryContextMenu`. The window hook sent **every** window message there while the menu was open. Also: PIDLs freed twice when a multi-selection item failed to parse; a leaked `IContextMenu` reference on the background menu; the list did not reload after a shell command; a selection spanning folders could resolve to a same-named file in the wrong folder. | defect CONFIRMED from code |
| 2 | `0eff736` | Dropping onto the folder tree blocked the UI thread on the copy, and the copy reports progress with `Dispatcher.Invoke`: a guaranteed deadlock (window stops responding) on every tree drop. | defect CONFIRMED from code |
| 3 | `1423cb1` | Copying / moving a folder into itself or a subfolder recursed without end (stack overflow with short names = process gone with no error). A folder copy that failed half-way did not say a partial folder was left. | defect CONFIRMED from code |
| 4 | `832cf2f` | The app's own pane menu (shown when the shell menu is off or cannot be built): "New" had no submenu and did nothing. | defect CONFIRMED from code |

Crash 1's cause is confirmed as a defect; that it is the exact failure David saw is not proven without his stack
trace, but it sits on the path of every right-click. Crash 2 is **suspected** only: the managed copy path already
turned I/O errors into failed results, so the candidates are the tree-drop deadlock (#2), Copy / Paste done through
the broken right-click menu (#1), and the missing handler (#0). If it still happens, `crash.log` now says why.

A native crash inside a shell extension cannot be caught by the handler and leaves no `crash.log` entry. In that case:
Event Viewer → Windows Logs → Application → the "Application Error" / ".NET Runtime" entries at the time of the
crash (faulting module name and exception code are what matters).

### Needs a Windows test — crash 1 (right-click)

Preferences → "Use shell context menu" is on (the default) unless a step says otherwise.

1. Open a local folder. Right-click the **empty area** of the file list. The Windows menu appears. Hover **New**: the
   submenu fills (Folder, Shortcut, Text Document, ...). Pick **Folder**: the folder is created and appears in the
   list without pressing F5. (Before: this is where it closed.)
2. Right-click a **folder** in the list: menu appears; hover **Send to** and **Open with** (on a file): both submenus
   fill, icons draw. Pick **Properties**: the properties sheet opens.
3. Right-click a file → **Copy**; right-click the empty area → **Paste**: the copy appears after the list reloads
   (a long paste finishes after the reload: press F5).
4. Right-click a file → **Delete**, confirm: the file leaves the list.
5. Select **three or more** items, right-click one: the menu applies to all of them.
6. Run a search across sub-folders (Ctrl+F), select results from **different** folders, right-click: the app's own
   menu appears instead of the shell menu (the shell needs one parent folder) and nothing crashes. (Before: this
   freed memory twice, or acted on a same-named file in the first item's folder.)
7. Right-click a folder in the **folder tree**, and a **drive** in the tree: no crash (a drive root falls back to no
   shell menu; that gap is old).
8. Repeat step 1 in a **network folder** and in the **right pane** of dual-pane mode.
9. Open and dismiss the menu (Esc, click elsewhere) twenty times in a row, moving the mouse over the submenus:
   the window keeps repainting and reacting.
10. Preferences → switch "Use shell context menu" **off**. Right-click the empty area → **New** → **Folder**: the
    New-folder dialog opens, the folder is created and listed. Switch the setting back on.

### Needs a Windows test — crash 2 (network folder copy)

Use a share you can write to, and a test folder of a few hundred MB with sub-folders.

1. **Copy / paste**: select the folder, Ctrl+C, browse to the share, Ctrl+V. The status bar shows the operation, the
   window stays responsive, the folder appears, the status reads `Copied 1 item(s)`.
2. **Other direction**: copy a folder from the share to a local folder the same way.
3. **Right-click route**: right-click the folder → Copy, browse to the share, right-click the empty area → Paste
   (this is Windows' own copy with its progress window).
4. **Drag onto the folder tree**: drag the folder from the file list onto a folder of the mapped network drive in
   the tree, holding **Ctrl** (without Ctrl a tree drop moves). (Before: the window froze here, every time.)
5. **Drag onto the file list / a tab** showing the share, and between the two panes in dual-pane mode.
6. **Failure half-way**: start a large folder copy to the share and disconnect the network (or open one of the
   source files exclusively, or make one unreadable). Expected: no crash; a message "Completed with 1 failure(s) ...
   First failure: <folder>: Copy stopped part-way, the destination folder is incomplete. <reason and file>"; status
   `Failed 1`. Other items of the same paste are still copied.
7. **Access denied**: paste a folder into a share folder you may not write to: a failure message, no crash.
8. **Into itself**: copy a folder, open it, paste: "The destination folder is the source folder or one of its
   subfolders." and nothing is created.
9. **Cancel**: only stops between top-level items; a single large folder cannot be cancelled mid-way (old limit).
10. If anything closes or shows "An unexpected error occurred": send `%LOCALAPPDATA%\CubicAIExplorer\crash.log`.

### Noticed, not changed

- `FileListViewModel.ImportDroppedFiles` / `DeletePaths` (the blocking wrappers) are still public and still deadlock
  if called on the UI thread; only the smoke tests call them now.
- A tree drop **moves** unless Ctrl is held, also onto another drive; the file list copies an outside drag by default.
- The pane menu's "Open with... (Tools)" has the same never-filled submenu "New" had.
- Folder copies report progress and honour Cancel per top-level item only.
- A drive root gets no shell menu (`ShowContextMenu` parses a child name relative to a parent, and a root has none).
- `PathSecurityHelper.SanitizePath` turns `\\?\UNC\server\share` into a non-rooted path and rejects it.
- Smoke tests added (not run; they need Windows): crash log, context-menu interface layout, folder copy failing
  part-way, copy / move into itself, new folder listed and selectable. The smoke-test project is **not** in the
  solution: build it with `dotnet build tests/CubicAIExplorer.SmokeTests/CubicAIExplorer.SmokeTests.csproj`.

## Folder tree refresh (2026-12-16)

Report (0.2.161): "When I create a new folder, it does not show up in the FOLDER window where the directory tree is
shown. I want to take the new folder I created and add it to the bookmarks, but I don't see it." Found by reading the
code on Linux; nothing here has been run under WPF.

### What was wrong

Every file-list operation (New folder, rename, delete, paste, drop, undo / redo) ends by re-listing the file list's
own folder, and nothing ever told the folder tree. A tree node read its folder once, when it was first expanded; the
only later re-read in the whole app was for the Show Hidden setting. So a folder created, renamed, moved or deleted
stayed wrong in the tree until the app was restarted.

### What changed

- **Same folder, no extra disk access.** `FileListViewModel` raises `DirectoryListed` (path + the sub-folders of the
  listing it just made) after every load. `MainViewModel` hands those to the tree node of that folder
  (`FolderTreeNodeViewModel.SyncChildren`): missing nodes are removed, new ones inserted in name order, the rest are
  left untouched (they keep their loaded children, expansion and selection). A node that was never expanded only gains
  or loses its `+`. This covers New folder, rename, delete, paste, the shell menu's New, undo / redo — and **F5 and
  browsing**, so changes made outside the app show up when the folder is re-listed. A new node starts with a `+` and
  loses it after one background sub-folder check (the existing `CheckExpandersAsync`); that check is the only network
  access the tree adds.
- **Other folders an operation touched** (the folder a move came from, the folder dropped onto in the list or the
  tree, the folders of an undo / redo, Drop Stack transfers): `OtherFoldersChanged` -> `RefreshAsync` on that
  folder's node, *if the tree has it*: one listing when the node is loaded, one sub-folder check when it is not
  (that is how a drop target gains its `+`). Folders the tree has not loaded cost nothing.
- `ReloadChildrenAsync` (Show Hidden toggle, and now `RefreshAsync`) merges instead of clearing and refilling the
  child list. A clear removes the selected node's container, and the TreeView then selects its parent — which this
  window treats as "browse there".
- **No `FileSystemWatcher`.** Changes made outside the app appear on F5 or on browsing to the folder, not live.
  A watcher on a share is unreliable (dropped notifications, buffer overflows) and keeps a handle open per folder.

### Needs a Windows test

1. Expand a folder in the tree, open it. File -> New -> Folder (also: right-click -> New -> Folder from the shell
   menu). Expected: the folder appears in the tree at once, in name order, the tree does not scroll or collapse, the
   current folder stays selected. For a moment the new node may show a `+`, then lose it.
2. Right-click the new node in the tree -> **Add to Bookmarks**: a bookmark for it appears. Open the new folder,
   **Ctrl+B**: a bookmark for it appears too.
3. Create a folder inside a folder that had no `+` in the tree (open the empty folder, create one): its node now
   shows the new child / a `+`.
4. Rename a folder in the list (F2): the tree node is renamed and re-sorted. Ctrl+Z: named back.
5. Delete a folder (Del, and Shift+Del): the node goes. Ctrl+Z after Shift+Del: it comes back.
6. Copy a folder, paste it into the same folder and into another one; cut / paste a folder to another folder: the
   tree shows the copy, and a moved folder leaves its old parent if that parent is expanded in the tree.
7. Drag a folder from the list onto a folder in the list, and onto a tree node: the target gains a `+` (or the
   child, if it was expanded). **Watch here**: the tree must not jump to another folder and the file list must not
   browse away while the tree updates.
8. Outside the app (Explorer): create and delete a folder in the folder being shown. Nothing changes until **F5**;
   then the tree matches. Browsing away and back does the same.
9. Tools -> toggle Show Hidden with a deep folder open: hidden folders come and go in the tree and the current
   folder **stays selected** (the reload used to rebuild the list).
10. On the 1000-folder share: open it, create a folder. The tree must add the one node without re-reading or
   flickering; F5 there must not restart a visible wave of `+` signs (only new folders are checked).
11. Dual pane: create a folder in the right pane; the tree node of that folder (if loaded) gets it too.

### Noticed, not changed

- Other **tabs** (and the other pane) showing the same folder are not re-listed after an operation; only the Drop
  Stack and split / join refresh them (`RefreshOpenPanesForDirectories`).
- A folder kept by a refresh is not re-checked for sub-folders: if a folder gets its first sub-folder *outside* the
  app, its `+` appears only when it is browsed to. Checking would be one network hit per child on every F5.
- If a listing fails (share dropped) the file list shows an empty folder, and the tree node now loses its children
  with it; the next successful listing brings them back.
- Creating a folder in the instant its tree node is still doing its first listing can be missed (the sync is skipped
  while the node loads); F5 fixes it.
- The blocking history actions (undo / redo run file moves on the UI thread) are as before.
- Smoke tests added (not run; they need Windows): `folder tree: a folder created / renamed / deleted ...`,
  `... a move updates both folders' nodes, undo puts them back`, `... F5 picks up folders changed outside the app`,
  `... a reload keeps the node objects that stay`, `bookmarks: a freshly created folder can be bookmarked`.

## Drag-drop from Explorer, zips in Explorer, address-bar Ctrl+C (2026-12-16)

Three reports from the portable build at `40c779e`. Found by reading the code (and, for the keyboard part, WPF's own
source) on Linux; nothing here has been run under WPF. Commits `81ab594`..`bbc16b7`.

### 1. "I can't drag and drop to copy files from an Explorer window into Cubic"

**Cause: suspected, not proven.** For a plain drag from Explorer onto the *file list*, the old code answered Copy
while dragging and started the copy on drop - reading it, nothing by itself refuses that drop. What was wrong around it
(each confirmed from code):

- **Folder tree drop in the tested build** (`40c779e` is older than `0eff736`): the drop blocked the UI thread on the
  copy, which reports progress through the same thread - Cubic froze, and Explorer with it, because Windows keeps the
  source program waiting until the drop handler returns. The tree also *moved* unless Ctrl was held, onto another
  drive too.
- **Every drop handler was `async`** and returned to Windows at its first `await` without setting the effect, so the
  source was told "Copy, Move and Link" - everything it had offered. What Explorer does with that answer was not
  verified.
- The tree and the tabs chose Move without looking at what the source allows; a source that only offers Copy then
  gets the no-drop cursor. `DragEnter` was left unhandled (WPF then substitutes Move).

What changed:

- `Services/DropEffectChooser.cs`: one rule for file list, right pane, folder tree and tabs, and for drags from
  Explorer and from Cubic alike - same volume moves, another volume or share copies, Ctrl copies, Shift moves, and the
  answer is always one of the effects the source allows. Moving something into the folder it is already in, or a
  folder onto itself, is refused. The original did not have rules of its own: it handed the drop to the shell folder's
  `IDropTarget` (`MPShellUtilities.pas` `TNamespace.DragOver` / `Drop`), i.e. Explorer's behaviour.
- Drop handlers are synchronous: they set the effect, queue the copy (`Dispatcher.BeginInvoke` -> the file operation
  queue, which runs it on a worker thread with the progress bar) and return. A move is carried out by Cubic and
  answered as "nothing left to do", so the source never deletes anything itself.
- A file drag out of Cubic only starts from a press on an item (not the scroll bar or a column header) and offers
  Copy, Move and Link.
- A drag from another program that is refused writes one entry to `%LOCALAPPDATA%\CubicAIExplorer\dragdrop.log`
  (offered effects, keys, first file, target, data formats).

**Elevation:** the app has no manifest asking for administrator rights, so it normally runs like Explorer does. If
it is started "as administrator" (or from an elevated program), Windows blocks every drag from a normal Explorer
window: no-drop cursor everywhere, and nothing reaches the app - `dragdrop.log` stays empty.

Not supported at the time: drags that carry no real files (`FileGroupDescriptor` / `FileContents` only - an Outlook
attachment, a browser link); accepted since 2026-12-17, see "Nine known issues", item 2. Alt (make a shortcut) is not implemented; Alt behaves like
no key.

#### Needs a Windows test

1. Explorer window on `C:`, Cubic on another folder of `C:`: drag a file onto the empty part of the file list.
   Cursor says Move; the file moves; Explorer's window loses it. Ctrl held: `+` cursor, a copy.
2. Same, Explorer on a **network drive**, Cubic on `C:` (and the other way round): cursor says Copy with no key held;
   Shift moves. Progress shows in the status bar and both windows stay usable during a large copy.
3. Drop onto a **folder** in the list, onto a **folder tree** node, onto another **tab**, and in the right pane
   (F6): same rules, target is that folder. Tiles and List view too, not only Details.
4. Explorer showing the *same* folder as Cubic: no-drop cursor without a key, a `name (2)` copy with Ctrl.
5. Drag from Cubic into an Explorer window and onto the desktop: copy / move by Explorer's rules. (Cubic's list is not
   re-read afterwards - F5.)
6. Select several files in Cubic and drag one of them: check that **all** selected files go. Not verified - a plain
   WPF list reduces the selection to the pressed item on mouse-down; if that happens here it needs its own fix.
7. With part 2: open a zip (it opens in Explorer), drag a file from Explorer's zip view into Cubic. Expected: a copy.
8. If a drop is still refused: send `%LOCALAPPDATA%\CubicAIExplorer\dragdrop.log`. An empty or missing log while the
   cursor is no-drop over the whole window means Windows is blocking the drag (run Cubic not as administrator).

### 2. Zip files open in Windows Explorer

Opening a `.zip` (double-click, Enter, the app menu's Open) used to show `ArchiveBrowserDialog`. Now it starts
`explorer.exe "<full path>"` (`FileSystemService.OpenZipInExplorer`); **Open in Explorer** on a single selected zip
does the same instead of selecting the zip in its folder. Browse Archive (the dialog), Extract Archive and the other
archive types (`.7z`, `.rar`, ...) are unchanged.

#### Needs a Windows test

1. Double-click a zip on `C:`, one with spaces in its path, and one on a network drive / `\\server\share` path:
   Explorer opens showing the zip's contents.
2. Select a zip -> Open in Explorer: same window, not the parent folder. With two items selected, or a `.7z`: the
   parent folder with the items selected, as before.
3. Right-click a zip -> Browse Archive still opens the dialog; Extract Archive still extracts.
4. If another archiver owns `.zip` on that machine and Explorer hands the zip to it instead of showing the
   compressed-folder view, say so - that case was assumed, not tried. The Windows shell menu's own "Open" (right-click
   with the shell menu on) follows the `.zip` association and was not changed.

### 3. Alt+D then Ctrl+C in the address bar does not copy the path

**Cause: not found.** The suspicion was that the window's Ctrl+C binding (copy files) swallows the key. WPF's source
says otherwise (`CommandManager.TranslateInput`, `TextEditorCopyPaste.OnQueryStatusCopy`): the text box is asked first
and claims Ctrl+C / X / V / Z / Y / A, Delete, Backspace and the caret keys even when it can do nothing with them, so
those never reached the file commands while a text box had the focus. Alt+D already focuses the box and selects all
(`ShowAddressTextBox`), and WPF does not enter menu mode after a handled Alt+D. So by the code Alt+D, Ctrl+C copies
the path - which does not match the report; it has to be tried again on Windows (steps below).

What *was* wrong, confirmed: keys a text box does not claim fell through to the file commands. **F2** in the address
bar started renaming the selected file, **Ctrl+D** duplicated the selected files.

What changed: `RootPanel_KeyDown` on the window's root panel sits between the focused control and the window's key
bindings. While a text box has the keyboard focus it stops the keys listed in `Services/TextBoxKeys.cs`: Ctrl+C / X / V
/ A / Z / Y / D (with or without Shift), Delete, Backspace, Insert, Home / End, the arrows, F2. Alt combinations and
the global shortcuts (Ctrl+T / W / L / F, F4, F5, F6, F11, Enter, Esc) are untouched. This covers the address bars,
filter, search boxes and the rename box; dialogs are separate windows without file shortcuts.

#### Needs a Windows test

1. Select a file. Alt+D: the whole path is selected. Ctrl+C, paste into Notepad: the path, not the file.
   If it fails, note exactly: is the path still highlighted after releasing Alt? does a second Ctrl+C work? does
   F4 or Ctrl+L followed by Ctrl+C work? breadcrumb mode or text mode?
2. In the address bar: Ctrl+A, Ctrl+X, Ctrl+V, Ctrl+Z, Delete, Backspace, Home / End, arrows edit the text; F2 and
   Ctrl+D do nothing; the selected file is untouched throughout. With files on the clipboard, Ctrl+V in the address
   bar pastes nothing.
3. Same in the Filters box (Ctrl+4), the search box (Ctrl+F), the right pane's address box and the rename box (F2 on
   a file, then Ctrl+C / Delete / Home inside the box).
4. With the focus back in the file list, Ctrl+C / Ctrl+V / Delete / F2 / Backspace work on files as before.

### Noticed, not changed

- After files are dragged out of Cubic and moved by Explorer, Cubic's list is stale until F5.
- Dragging a multi-selection may carry only the pressed item (test step 1.6).
- Bookmarks that point at a zip still open it through the `.zip` association (`OpenFile`).
- Smoke tests added (built, not run - they need Windows): `drop effect: Explorer's rules ...`,
  `zip: opening it or Open in Explorer starts Explorer on the zip`, `zip: Explorer is started with the quoted path`,
  `text boxes: editing keys stay with the text ...`. The first one, as committed in `81ab594`, wrote its share paths
  with one leading backslash and would have failed; fixed in `d62b61f`.

## Nine known issues (2026-12-17)

The nine items collected in the "Noticed, not changed" lists above and in the review notes of the 2026-12-16 passes.
Commits `e74af1b`..`45c0c65`. Found and fixed by reading the code on Linux; **nothing has been run under WPF**. What
could be run on Linux was: the file service, the file-list view model and the new parser / tracker classes were
compiled into a throw-away console project with stand-ins for the WPF types and exercised against temp folders (copy
progress and cancel, undo / redo through the queue, listing failure, descriptor parsing and staging, drag session).
The window, the main view model and the COM code are unrun.

Each item says **CONFIRMED** (the cause is in the code as described) or **SUSPECTED**.

### 1. Dragging a multi-selection carried only the pressed item

**CONFIRMED.** The lists had no handling for a press on an already-selected item, so WPF's `ListViewItem` reduced the
selection to that item on mouse-down; `TryInitiateDrag` then read `SelectedItems` - one item.

Changed (`ff1f695`, which also holds item 4's test - see "Noticed"): `KeepSelectionForDrag` takes the press
(`PreviewMouseLeftButtonDown`, both panes) when it is on one of several selected items with no Ctrl / Shift and no
double-click (`Services/DragSelection.cs`); the item still gets the focus. If no drag follows, mouse-up selects just
that item, as Explorer does.

Windows test:
1. Select 4 files (Ctrl+click or Shift+click). Press on one of them and drag to another folder in the list, to a
   tree node, to an Explorer window: all 4 go.
2. Select 4 files, click one of them without moving: on release only that one is selected.
3. Select 4 files, double-click one: it opens. Ctrl+click one: it is deselected. Shift+click: range as before.
4. Rubber-band / keyboard selection, right-click on a selection (menu for all of them), F2 inline rename and clicking
   into the rename box: unchanged. Check List and Tiles view and the right pane (F6) too.

### 2. Drops of virtual files were refused; the per-drag cache

**CONFIRMED.** Only `CF_HDROP` counted. A drag that carries `FileGroupDescriptorW` + `FileContents` (an item of a zip
folder shown in Explorer, an Outlook attachment, a file from a browser) got the no-drop cursor.

Changed (`dab7692`):
- `Services/VirtualFileDrop.cs` reads the descriptor (Unicode, or the ANSI one older programs send): several items,
  paths with sub-folders, folder entries, sizes over 4 GB, write times. The names come from the other program and are
  joined to the drop target, so a name that is rooted (`C:\x`, `\\server\x`, `\x`), climbs (`..`), or contains `:`
  `<>"|?*` or control characters is left out, and the staged path is checked once more against the staging folder.
- `Services/VirtualFileDropReader.cs` asks the drag's COM data object for each `FileContents` by index (WPF's own
  `GetData` cannot pass the index) and accepts `IStream` and `HGLOBAL`.
- The contents are written to `%TEMP%\CubicAIExplorer\DropStaging\<id>` **while the drop is being answered, on the UI
  thread** - the only time and thread the other program's object can be used. Cubic and the source program wait for
  that (wait cursor). From there the files are **moved** to the drop target by the normal drop path
  (`ImportStagedDropAsync` -> `ImportDroppedFilesAsync`): operation queue, progress, Cancel, `name (2)` on a name
  conflict, undo, refresh of panes and tree. Items that could not be read are named in one message.
- The effect is Copy (`DropEffectChooser.ChooseForVirtualFiles`); Move only when that is all the source allows.
- `CF_HDROP` drops go the way they did.

**Cache (dnd_zip_verified.md):** SUSPECTED as described there - whether WPF hands out a new `IDataObject` wrapper per
`DragOver` could not be checked here. `GetFirstDraggedPath` / `LogRefusedDrag` are replaced by
`Services/DragSessionTracker.cs`: an event belongs to the running drag if the data object is the same **or** it
follows the previous drag event within a second (Windows keeps calling DragOver while a drag rests on a window). The
dragged list is read once per drag and a refusal is logged once per drag, not per folder passed over. A drop ends the
drag and always reads the data afresh.

Windows test:
1. Double-click a zip (opens in Explorer). Drag one file from the zip window into Cubic's file list: `+` cursor, the
   file appears. Drag several files and a folder with sub-folders: all arrive with their structure.
2. Drop a zip item whose name already exists in the target: it arrives as `name (2)`, nothing is overwritten.
   Ctrl+Z removes the dropped files again.
3. Drop zip items onto a folder in the list, onto a folder-tree node, and into the right pane.
4. Outlook (classic): drag one and then several attachments from a mail into Cubic. Dragging a whole mail is **not**
   supported (see "Noticed") - a message names the item.
5. Browser: drag a downloaded file from the browser's download list or an image from a page. Either it arrives or a
   log entry is written; send `dragdrop.log` if it is refused.
6. A large zip item (several hundred MB): Cubic shows the wait cursor until the content is extracted, then the status
   bar shows the move. Note how long the wait is - if it is too long, say so.
7. Drag a plain file from Explorer around over Cubic for 20 seconds without dropping, then drop it on its own folder
   (refused): `%LOCALAPPDATA%\CubicAIExplorer\dragdrop.log` has gained **one** line, not hundreds.
8. Normal drags from Explorer (local, network, onto tabs) behave as before.

### 3. Undo / redo ran on the UI thread

**CONFIRMED.** `FileListViewModel.Undo` / `Redo` called the undo action directly; for a move that is
`_fileSystemService.MoveFiles`, on the thread that pressed Ctrl+Z.

Changed (`69e72db`): both are async commands that enqueue the action on the file operation queue - worker thread,
progress in the status bar, Cancel. The undo of a move is one batch per target folder (progress counts 1..n) instead
of one call per file. While one runs neither Undo nor Redo is offered. If it is cancelled or fails part-way the entry
is dropped from the history and the status bar says so (a half-undone step can be neither undone nor redone as one).
Something new done while an undo is still running clears redo as always. There is no `.Wait()` / `.Result` /
`GetResult()` on this path; the two blocking wrappers left in the class (`ImportDroppedFiles`, `DeletePaths`) are
only called by the smoke tests.

Windows test:
1. Move ~200 files (or a few large ones) to a network share, then Ctrl+Z: the window stays usable, the status bar
   shows "Undo Move (n/200)", the files return. Ctrl+Y moves them again.
2. During a long undo press the Cancel button of the operation: it stops; the status bar says the undo was cancelled
   part-way; Undo is greyed for that step.
3. Undo / redo of rename, new folder, new file, copy, permanent delete, batch rename: same results as before.
4. Undo in one pane while the other pane shows the same folder: both update (item 6).

### 4. A drop onto a folder-tree node moved by default, also across drives

**CONFIRMED as already fixed** by `81ab594` (2026-12-16): `FolderTree_DragOver` / `FolderTree_Drop` take the effect from
`DropEffectChooser` like the file lists; the item was carried over from an older list. No code change; `ff1f695` adds
a test with tree-style targets (drive roots, mapped drives, share nodes) and a check that the tree handlers do not
pick Move or Copy themselves.

Windows test: drag a file from `C:` onto a tree node of another drive and of a network share: `+` cursor, a copy.
Onto a node of the same drive: move. Ctrl / Shift override both ways.

### 5. Drives plugged in or mapped after startup did not appear

**CONFIRMED.** `LoadDrives` ran once in the constructor (and after the Tools > Map / Disconnect dialogs, where it
rebuilt the whole tree).

Changed (`8a5023a`): the main window hooks `WM_DEVICECHANGE` and reacts to `DBT_DEVICEARRIVAL` /
`DBT_DEVICEREMOVECOMPLETE` of a volume, 750 ms after the last such message. Mapping done outside the app is not
always announced, so on every window activation the drive letters in use are compared with the ones last seen
(`GetLogicalDrives` - no drive is asked anything); only a difference triggers a refresh. The refresh reads the drives
on a worker thread and **merges**: drives that stay keep their tree nodes with everything expanded and selected below
them, nothing is re-listed.

Windows test:
1. Plug in a USB stick: within about a second it is in the drive bar and the tree, in letter order; the tree keeps
   its expanded folders and selection. Eject it: it disappears.
2. In Explorer (or `net use X: \\server\share`) map a network drive, switch back to Cubic: it is there. Disconnect
   it (`net use X: /delete`), switch back: gone.
3. Tools > Map Network Drive / Disconnect: the tree no longer collapses and rebuilds.
4. Insert / remove a card in a card reader whose letter already exists.
5. Alt+Tab in and out of Cubic many times with nothing changed: no delay (no drive is touched).
6. Unplug a drive while a tab shows a folder on it: the drive goes; the tab keeps its path and F5 shows the "Could
   not read this folder" bar (item 7).

### 6. Other tabs / the other pane were not re-listed

**CONFIRMED.** Each operation ended in `Refresh()` of the acting list only.

Changed (`8d9c126`): every operation of a file list ends in `RefreshAfterOperation`, which raises `FoldersChanged`
with all folders touched. `MainViewModel` re-lists every other pane on one of them: panes on screen at once (one
listing each), background tabs and a hidden right pane when they are next shown (`_stalePanes`). A pane showing search
results is left alone. The Windows shell menu's commands do the same. **Dragged out:** after a drag from Cubic ends
outside it, the first dragged item is looked for 0.3 s, 1.8 s and 6.8 s later (off the UI thread); when it is gone, or
when the target reported Move, the panes and tree nodes on its folder refresh.

Windows test:
1. F6 (dual pane), both panes on the same folder. In the left: new folder, rename, delete, paste, Ctrl+Z - the right
   pane follows each time.
2. Left pane on A, right pane on B: move a file from A to B by drag, by cut / paste, and by dropping on a tree node -
   both panes are right afterwards.
3. Two tabs on the same folder: change something in one, switch to the other - it is up to date (it re-lists when
   you switch to it).
4. A tab on a folder nothing touched: switching to it does not re-list (no flicker, scroll position kept).
5. Drag a file from Cubic into an Explorer window on the same drive (a move): the file disappears from Cubic's list
   within a second or two. With a large file it may take until the 6.8 s check; after that F5 is needed.
6. Right-click > shell New > Folder in one pane: the other pane on the same folder shows it.

### 7. A failed or partial listing emptied the tree node

**CONFIRMED** (tree_verified.md issue 2). `GetDirectoryContents` swallowed `IOException` /
`UnauthorizedAccessException` and returned what it had; the list showed it and `SyncChildren` removed every tree child
not in it.

Changed (`e4cb9e5`): `IFileSystemService.ListDirectory` returns the items **and** an error;
`TryGetSubDirectories` returns null for "could not read" (not the same as "none"). The file list shows what was read
plus a red bar at its lower edge - "Could not read this folder: <Windows' message> Press F5 to try again."
(`ListingError`) - and does not announce the listing, so the tree is not synced from it. The tree's own refresh keeps
its children when the folder cannot be read. F5 on a folder that is gone keeps the list and shows the bar instead of
doing nothing.

Windows test:
1. Open a share folder with sub-folders, expand it in the tree. Disconnect the network (or disable the adapter),
   press F5: the red bar appears, the tree keeps the node's children. Reconnect, F5: bar gone, list complete.
2. Browse to a folder without read permission (e.g. `C:\System Volume Information`): the bar shows "Access ... is
   denied" instead of an empty list.
3. Delete the folder a tab shows from Explorer, then F5 in Cubic: the bar says the folder does not exist; the list is
   not emptied.

### 8. Folder copies: progress and Cancel only per top-level item

**CONFIRMED.** `CopyFiles` checked the token and reported once per source path; `CopyDirectoryRecursive` knew
neither.

Changed (`375c3b6`): a copy with progress first counts the files (one listing pass over the source), then reports
per file - at most one UI update every 100 ms, plus the first and last. Cancel is checked before every file and
folder. A cancelled copy / move **returns its results** instead of throwing them away: finished items stay successes
(and get their undo), the folder it stopped in is `Canceled` with "Canceled after N file(s); the destination folder is
incomplete: <path>" shown in a message, the rest are `Canceled` untouched; the status bar reads e.g. "Copied 3 item(s)
| Canceled, 2 item(s) not done". No file is left half-written: `File.Copy` finishes a file or removes it, and the
cancel happens between files. A cancelled *Replace* removes its staging copy and leaves the existing item. A folder
moved to another volume is copied first and deleted only after the whole copy, so cancelling leaves the source whole.

Windows test:
1. Copy one folder with a few thousand files to a share: the status bar counts files (n/total) and names them; the
   window stays responsive.
2. Press Cancel half-way: it stops within a file; a message names the incomplete destination folder and how many
   files it has; the status bar says cancelled; the source is untouched.
3. Copy 5 folders, cancel during the third: the first two are complete and Ctrl+Z removes exactly those; the third is
   reported incomplete; the last two do not exist.
4. Move a folder from `C:` to a share and cancel: the source folder is still complete.
5. Copy with "Replace" onto an existing folder and cancel: the existing folder is unchanged, no `*.tmp_*` folder is
   left beside it.

### 9. File shortcuts fired while a text box had the focus

**CONFIRMED.** `TextBoxKeys.BelongsToTextBox` held back a fixed list of keys; Ctrl+R (copy path), Ctrl+N /
Ctrl+Shift+N (new folder / file), Ctrl+B (bookmark), Ctrl+Shift+A (invert selection) and Ctrl+Shift+Z (redo) were not
on it.

Changed (`a657435`): the rule is turned round. With a `TextBoxBase` / `PasswordBox` focused, **every Ctrl shortcut
stays with the text box** unless it is on the list below, so a file shortcut added later is held back by default.
Reaches the window while typing:

| Keys | Does | Explorer's address bar |
|---|---|---|
| Alt+D, F4, Ctrl+L (Ctrl+Shift+L: right pane) | address bar | Alt+D, F4, Ctrl+L: the same |
| Esc, Enter, Tab | the text box's own handling | the same |
| F5, Shift+F5 | refresh | F5 refreshes |
| Ctrl+Tab, Ctrl+Shift+Tab, Ctrl+PgDn / PgUp | next / previous tab | Ctrl+Tab switches tabs |
| Ctrl+T, Ctrl+Shift+T, Ctrl+W, Ctrl+F4 | new / reopen / close tab | Ctrl+T, Ctrl+W: the same |
| Ctrl+F, Ctrl+E | search | Ctrl+E / Ctrl+F go to the search box |
| Alt+Left / Right, browser Back / Forward keys | back / forward | the same |
| Alt+Enter | properties of the selection (shows a dialog, changes nothing) | not checked |
| Ctrl+1..5, F6, F7, F8, F11 | panels, dual pane, preview, fullscreen | F6 / F11 work; the rest is Cubic's own |
| any other Alt combination, AltGr characters | menu access keys, typing | the same |

Stays with the text box (does nothing to files): Ctrl+C / X / V / A / Z / Y, Ctrl+Insert, Shift+Insert, Delete,
Shift+Delete, Backspace, Home / End / arrows, F2, Ctrl+D, Ctrl+R, Ctrl+N, Ctrl+Shift+N, Ctrl+B, Ctrl+Shift+A,
Ctrl+Shift+Z and every Ctrl shortcut not in the table. Explorer's column was written from memory of Windows 11, not
checked on a machine.

Windows test:
1. Select a file, Alt+D, then press Ctrl+R, Ctrl+N, Ctrl+Shift+N, Ctrl+B, Ctrl+D, F2, Delete: no folder or file is
   created, nothing is renamed, deleted or bookmarked, the clipboard is not replaced by a path.
2. Same in the filter box (Ctrl+4), the search box (Ctrl+F) and during an inline rename (F2 on a file).
3. In the address bar: Ctrl+T opens a tab, Ctrl+W closes one, Ctrl+Tab switches, F5 refreshes, Esc leaves the box,
   Ctrl+A / C / V / Z edit the text.
4. On a German / other AltGr keyboard: `@`, `\`, `{` can be typed in the address bar.
5. With the file list focused every shortcut works as before.

### Line endings

`FileListViewModel.cs` is the one file in the repository with CRLF endings; `b41197f` had converted it to LF.
`e74af1b` restores them (the only file ever converted - every tracked file was compared at `master`, `d05922a` and
`0218c1a`). From `e74af1b` on, `git diff --stat` and `git diff --ignore-cr-at-eol --stat` agree for every commit.

### Smoke tests added (not run - they need Windows)

`folder copy: progress per file, Cancel ...`, `failed listing: ...`, `undo / redo: off the calling thread ...`,
`other tabs / the other pane ...`, `drop effect: the folder tree ...`, `virtual file drop: ...`, `drag session: ...`,
`drives: ...`, `drag: pressing one of several selected files ...`, and the reworked `text box key routing`, which now
classifies every `KeyBinding` in `MainWindow.xaml`. The existing undo / redo tests wait for the now asynchronous
commands through `RunHistory`. Three of the new tests were wrong as first written and were corrected after checking
them against the code (a count, a mouse event that does not route, a source-text pattern) - a reminder that the rest
are unrun too.

### Noticed, not changed

- **Whole Outlook messages** (dragging a mail, not an attachment) come as an OLE storage (`TYMED_ISTORAGE`), which is
  not read; the drop names the item as unreadable.
- **Virtual drops block the window** while the source program hands over the contents (see item 2). Doing that on a
  worker thread needs the shell's asynchronous drag interface (`IDataObjectAsyncCapability`); not attempted blind.
- Virtual files cannot be dropped on a **tab** (the tab strip still wants real files), and the tab strip still reads
  the drag's file list on every DragOver.
- `%TEMP%\CubicAIExplorer\DropStaging` folders are kept (undoing a virtual drop moves the files back there, so redo
  works) and never cleaned up. The same is true of the older `UndoStaging` folder that holds permanently deleted
  files for undo.
- When Cubic is the **drag source** and the target answers Move without having moved the files itself, the source is
  supposed to delete them. Cubic does not; such a "move" ends as a copy. Explorer does the move itself.
- A copy counts the files first: one extra listing pass over the source tree before the first byte is copied.
- A single huge file cannot be cancelled in the middle (`File.Copy`); Cancel takes effect after it.
- Delete still reports progress per top-level item, unthrottled.
- Re-listing a pane (the acting one or another) does not keep its selection or scroll position.
- A tree node whose folder cannot be read on its **first** expand shows as empty, and a failed sub-folder check
  removes the expander of a node that was never expanded, until that folder is next listed.
- tree_verified.md issue 3 (a tree sync skipped while the node is loading) is still open.
- Extracting an archive re-lists no pane.
- Symlink / junction loops in a folder copy (neon review, finding 2) are still not detected.
- `ff1f695` carries the code of item 1 together with item 4's test under item 4's message (a staging slip while
  splitting the two); history was not rewritten to fix it.

## Notes for whoever resumes this

- Build check used throughout: `dotnet build CubicAIExplorer.sln -p:EnableWindowsTargeting=true`.
- The smoke tests assert on literal strings in `MainWindow.xaml`; when a fix renames or moves something
  the matching assertion in `tests/CubicAIExplorer.SmokeTests/Program.cs` is updated in the same commit.
- Rewrite-only features (dual pane, saved searches, recent folders, drop-stack batch buttons, tab
  colours/locking, layouts) are kept, but moved out of the default view where the original had nothing.
