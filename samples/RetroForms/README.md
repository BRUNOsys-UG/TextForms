# RetroForms

A small Windows 3.1 accessories collection demonstrating the same WinForms controls
in native GUI and TextForms terminal mode. No additional UI packages required.

Start the Program Manager:

```powershell
dotnet run --project samples/RetroForms -- --tui
dotnet run --project samples/RetroForms -- --gui
```

Or launch an accessory directly:

```powershell
dotnet run --project samples/RetroForms -- calculator --tui
dotnet run --project samples/RetroForms -- minesweeper --gui
```

| Argument | Features |
| --- | --- |
| `calculator` | Decimal arithmetic, chained operations, sign, clear and backspace; keyboard input |
| `notepad` | Menu-driven multiline editor, OpenFileDialog, SaveFileDialog, Ctrl+S, discard confirmation |
| `cardfile` | Add/edit/delete cards, save and load a JSON card collection |
| `calendar` | Month navigation, today, per-day notes, JSON persistence; `*` marks notes |
| `clock` | Local/UTC clock and start/stop/reset stopwatch |
| `filemanager` | Drive selection, expandable directory tree, file details, sorting, FolderBrowserDialog, separate bounded text preview |
| `charmap` | ASCII/Latin-1 groups, 32 characters per page, arrow navigation, Unicode preview, text collection |
| `minesweeper` | 9x9 board, 10 mines, safe first click, flood reveal, flags, win/loss, restart |
| `solitaire` | Draw-one Klondike, seven columns, four foundations, recycling stock, undo, win detection |
| `controls` | Real NumericUpDown, TrackBar, DateTimePicker, MonthCalendar, ToolStrip, ContextMenuStrip, a data-bound DataGridView and nested UserControl/Panel with HScrollBar/VScrollBar |

The `controls` sample has Values, Table, Nested, Images and Font tabs (Ctrl+1 / Ctrl+2 / Ctrl+3 / Ctrl+4 / Ctrl+5). Numeric fields
accept typed input with Enter, spin with Up/Down and clamp to their native bounds.
Date fields use Left/Right to choose day/month/year (hour/minute/second in Time
format), Up/Down to change it, and F4 or Alt+Down to open a calendar. The focused
field identifies the active part with Tag/Mon/Jahr or Std/Min/Sek. Enter commits
typed dates; Escape abandons draft input. Calendars support arrows, Home/End,
PageUp/PageDown (Ctrl for years), Shift for selection ranges and mouse day selection.
The picker opens a borderless 30-column, 11-row calendar directly below its field,
or above when there is insufficient room below; horizontal placement stays on screen.
Enter or a day click commits. Escape, F4, Alt+Up/Down or an outside click cancels;
outside clicks are consumed and focus returns to the picker.
Calendar days have at least four terminal columns each, with a separate week-number
column. The TrackBar displays its current value in the summary; use arrow keys for
small changes, PageUp/PageDown for large changes, Home/End for endpoints, the mouse
wheel, track clicks or drag its thumb. Both orientations and right-to-left layout
are supported in terminal mode.

The Nested tab contains a reusable `UserControl` with a `Panel`, an editable
single-line field, a full multiline `TextBox` document, and docked
`HScrollBar`/`VScrollBar` controls. Their ValueChanged handlers call
`TextBoxViewport.ScrollTo(editor, firstLine, firstColumn)` to scroll the viewport
without replacing text or moving the selection. Edits survive scrolling away and
back in both GUI and TUI. The native backend uses
[EM_LINESCROLL](https://learn.microsoft.com/en-us/windows/win32/controls/em-linescroll).
Layout, clipping, focus and
input follow the child control hierarchy. Custom GDI+ drawing in OnPaint still
requires a terminal presenter; composite UserControls made of supported controls
use their children's presenters directly.

The Images tab uses a real `PictureBox`. It starts with a gradient, a circle, a
square and transparent patches; load PNG/JPEG/BMP/GIF files with **Bild laden...**.
The mode selector switches Zoom, StretchImage, CenterImage and Normal. Source
images are owned by the demo, disposed on replacement/close and copied on load
so the file does not stay locked. Animated images are shown as a static frame.

In TUI, each `▀` encodes two vertical pixels using independent foreground and
background RGB colors. A W-column, H-row area gives a W-by-2H pixel raster.
Zoom fits the image proportionally using physical cell width/height, then resizes
it into that raster. Transparent pixels are composited against the themed
PictureBox background. Normal/AutoSize use the design pixel-to-column scale;
CenterImage centers that natural-size image; StretchImage deliberately fills
the area. Borders, padding and ancestor clipping are respected.

`TextFormsOptions.ImageCellAspectRatio` overrides physical cell width divided by
height (for example `0.5f` for 8-by-16 cells). Otherwise `ITerminal.CellPixelSize`
is used when available, falling back to 1:2. This is independent of layout density
and CellScale. ConsoleTerminal queries legacy local console font metrics; Windows
Terminal and SSH use the fallback because legacy metrics need not represent the
displayed terminal font. Other terminal backends can report their cell size.
See Microsoft's [console font API limitations](https://learn.microsoft.com/en-us/windows/console/getcurrentconsolefont#remarks).

Converted cells are cached until image, area, SizeMode, background, pixel scale
or cell aspect changes. After drawing into the same Bitmap instance, call
`pictureBox.Invalidate()` to refresh it. The existing renderer handles RGB to
256/16-color conversion and sends only changed cells. `ShowImagePlaceholders=false`
hides the label for empty PictureBoxes; loaded images are still displayed.

The Font tab demonstrates hand-authored block glyphs in two, three and four
terminal rows, including umlauts, sharp S and a working large button (Alt+L).
No bitmap conversion, interpolation or antialiasing is used. The corresponding
glyph masks have four, six and eight vertical points, paired into `▀`, `▄` and `█`.
Each size has its own patterns rather than scaled copies of another size.

For Label and Button, the font's line height at 96 DPI is divided by the owning
form font's line height at 96 DPI. Rounding to the nearest whole number (halves up)
and clamping to 1–4 chooses the terminal height. A one-row result retains ordinary
terminal text; larger results use the block alphabet. This rule is independent of
LayoutDensity and monitor DPI. The font family is represented by the fixed block
alphabet; lowercase Latin uses uppercase letterforms. Printable ASCII, Ä/Ö/Ü/ß,
degree and euro signs are supported; other Unicode runes use one question mark.

Label AutoSize measures the block text; fixed bounds clip it. TextAlign, foreground
and background colors and mnemonic highlighting are retained. Multiline block text
has one blank row between lines. Auto-sized buttons provide space for the caption
and frame, while fixed-size buttons clip to their allocated bounds. Mouse, focus,
Enter/Space and Alt mnemonics retain their native control behavior. Use
`TextFormsOptions.UseBlockFonts = false` for ordinary text at every font size.
TextBox editors and other control classes still use ordinary terminal text.

Text selection works with Shift+arrows, Shift+Home/End, Ctrl+Shift+Left/Right for
words, Ctrl+Shift+Home/End for document boundaries, and Ctrl+A. Drag the mouse to
select across lines or double-click a word. Typing replaces an editable selection;
read-only text still permits selection. SelectionStart, SelectionLength and
SelectedText expose the actual WinForms selection. HideSelection=false keeps its
highlight visible when focus leaves. Clipboard operations and undo are still absent
in terminal mode.

Standalone scrollbars support proportional thumbs, arrow and page clicks, dragging
with mouse capture, arrow/PageUp/PageDown/Home/End keys and accumulated wheel steps.
Set TabStop to true to include one in keyboard tab navigation. User interaction
uses the upper bound `Maximum - LargeChange + 1` (at least Minimum); Scroll handlers
can change NewValue before ValueChanged runs, following the
[WinForms ScrollBar event flow](https://github.com/dotnet/winforms/blob/main/src/System.Windows.Forms/System/Windows/Forms/Scrolling/ScrollBar.cs).
These are explicit child controls: implicit scrollbars from Panel.AutoScroll,
automatic repeat while holding an arrow, and dragging the existing list/tree
scrollbars are not part of this implementation.

The toolbar provides Add Row, Copy, Read Only and a View dropdown. Its buttons
use their actual WinForms click/check events; Alt mnemonics and arrow/Enter navigation
work in terminal mode. Right-click or Shift+F10 on the grid opens its real context
menu. Opening and Closing can be cancelled, and SourceControl identifies the owner.

The sample grid is bound to an in-memory DataTable with string, integer and boolean
columns, plus a real unbound DataGridViewImageColumn with a bitmap preview and
larger rows. F2 begins native cell editing; Ctrl+A replaces the existing text, Enter
commits and Escape cancels, including after rejected CellValidating. Typed integer
values are parsed by WinForms and committed to the DataTable. Checkbox cells can
be toggled with Space or a click; clickable sortable headers sort the real model.
Arrow, Home/End and PageUp/PageDown navigation and vertical scrolling work without
creating native handles. Bitmap values in image cells use the same half-block
renderer and cell aspect as PictureBox. ImageLayout supports Zoom, Stretch and
Normal (centered natural size). Set RowTemplate.Height or individual row.Height
to provide enough image space; different row heights, clicks, paging, scrolling,
selection backgrounds, padding and text editing follow the resulting geometry.
Raw Image values in text columns are also rendered when default formatting only
returns their type name; explicit descriptive text from CellFormatting is kept.
After changing an existing bitmap's pixels in place, call grid.Invalidate().
These are initial TUI implementations: advanced custom
grid cells, icon-valued cells/owner drawing, multi-month calendars, toolbar overflow and full
control-host editing are not yet emulated. All native GUI behavior uses WinForms.

Use Tab/Shift+Tab to move focus, Space to press buttons, and the displayed Alt
mnemonics for actions. The character grid and minefield each have one Tab stop:
use arrow keys within them, Tab to leave, Enter/Space to insert/reveal.
Character Map shows the selected character before insertion; clicking a character
selects it, and the Insert button appends it to the text field. Switch groups
with the combo box and pages with `<` and `>`.

Minesweeper uses `F` or right-click to toggle flags, with no persistent flag mode.
Column letters, row numbers and a selection description identify the active cell.
`?` means hidden (blue), `F` flagged (gold), `.` empty (light), numbers count adjacent
mines (colored), and `*` marks a mine after losing (red). Button focus underlines the caption.
The board and its legend fit a 100x30 terminal in compact density.
Both grids enclose the selected cell in brackets, so selection also remains clear
without color.

File Manager uses real WinForms `TreeView` and `ListView` controls in a docked
`SplitContainer`. The tree has actual `TreeNode`s loaded through `BeforeExpand`;
files have `ListViewItem`s and separate name, size and date subitems. These exact
controls run natively in GUI mode and through dedicated presenters in TUI mode.
The layout uses a directory tree on the left, files
on the right, with drive selection and an editable path above and status below.
Selecting a directory updates the file pane. Right/Left expands/collapses the
selected tree branch; Backspace or Alt+Up opens the parent. Tab switches panes.
Enter or F3 on a file opens a separate text preview, which Escape closes.
Double-clicking a file also opens the preview; files are not launched externally.
Use View to switch between details and names and to sort by name, size or date.
F5 refreshes the directory; Ctrl+O opens the folder chooser. This sample browses
files without copying, moving or deleting them.
Resizing/maximizing grows both panes vertically, the file pane and path field
horizontally, and keeps the status bar at the bottom. The native splitter lets users
resize the panes; ordinary window resizing retains the directory pane's width.
List scrollbars support arrow and page clicks without selecting or opening entries;
dropdown scroll arrows also work without committing a selection.
Character Map collects characters in its text field; clipboard integration is
left to the host terminal.

Solitaire uses a shuffled 52-card deck and standard draw-one Klondike rules:
tableau sequences descend in alternating colors; only kings fill empty columns.
The four suit foundations start with aces and ascend to kings. Moving the last
open card automatically reveals the covered card beneath it. The empty stock
recycles the waste in the original order. All successful moves, reveals, draws
and recycling can be undone with Ctrl+Z. F2 starts a new deal; F5 draws/recycles.

Click an open card (or the first card of a valid sequence), then its destination.
Click a foundation or press F to move the selected single card to its suit's
foundation. Escape cancels selection. The selected source is marked with brackets
and a pale background. Keys 1-7 focus a tableau column when no source is selected,
or move the selected source to that column. Arrows navigate open cards; Enter/Space
selects the focused card. Tab reaches stock, waste, foundations and column tops.
Covered cards show `##`; red and black suits remain distinct. Cards are standard
WinForms buttons with explicit playing-card state colors, not bitmap-only UI.
There is no drag-and-drop or automatic solver. The same rules and undo stack are
used in both modes.

The suite uses a teal desktop, blue title bars, white input areas and gold menu focus
in terminal mode. Explicit control colors also work in the native GUI. The library's
default theme is unchanged; the sample configures its own `TextFormsOptions.Theme`.
Ordinary action buttons share the neutral gray window background and black text;
button focus underlines the caption without recoloring the surface. Character and
minefield cells retain their state colors.

Button construction and rendering are separate. All sample buttons are ordinary
WinForms `Button` controls, constructed centrally in `SampleButtons.cs`:
`Create` supplies the shared system colors, style and 28 px command height;
`CreateCell` shares that base style but permits grid/card dimensions. `SetCell`
in `ButtonGrid.cs` and `StyleCard` in `SolitaireForm.cs` assign explicit state colors. `SampleForm.AddButton`
adds a centrally created button and its action to a form.

The library creates its own standard WinForms buttons in its message/file dialogs.
Every button, whether created by a sample, a dialog or application code, is rendered
through the same `ButtonPresenter` in TUI mode. Form density determines whether
single-line buttons receive one compact row or three framed rows. Focus underlines
the caption; the default button gets a stronger border. In GUI mode WinForms renders
the controls and draws its standard focus rectangle.

Every accessory has a standard WinForms menu bar, presented as terminal popups
in TUI mode. F10 opens the first menu; Alt plus its underlined letter opens a
specific menu. Arrows navigate menus/submenus, Enter executes and Escape closes.
The menus invoke the same actions as the visible controls. Notepad has File and
Edit (Ctrl+N/O/S, Ctrl+Shift+S, Ctrl+A); Cardfile has card actions; Calendar has
month navigation; Clock has UTC and stopwatch commands; Character Map has insert,
clear and paging commands; Minesweeper has New Game (F2). Program Manager also
launches accessories from its Programs menu.

Sample coordinates are authored at 96 DPI. Their shared form setup scales the
completed control tree once for the initial display DPI, then enables WinForms
DPI scaling for monitor changes. File Manager uses layout containers rather than
fixed text columns; its native GUI was inspected at 200% display scaling.

Notepad's Open and Save As menu commands use ordinary `OpenFileDialog` / `SaveFileDialog`;
File Manager's File > Change Folder command uses `FolderBrowserDialog`. These are native dialogs
in GUI mode and filesystem browser forms in terminal mode. The terminal dialogs
support typed paths, parent folders, drives, file filters, multiselect, default
extensions, existence checks, overwrite/create prompts, cancellable `FileOk`,
and cancellation. Folder Browser can create folders when `ShowNewFolderButton`
is enabled. The dialogs leave the process working directory unchanged.

The terminal browser displays filesystem locations; shell-only items (libraries,
virtual folders), shell custom places, previews, help events and native dialog
customization are not emulated. `RootFolder` supplies the initial filesystem
location when `SelectedPath` is empty; it does not restrict navigation.

Notepad has no action buttons or path field: the menu operates on the editor,
and the window title shows the current filename and modification marker. New
documents start unnamed; the first Save asks for a filename. The editor fills the
area between the menu and status bar and follows window resizing.
Cards and calendar notes live in `%LOCALAPPDATA%\TextForms\RetroForms`.
Changes are saved explicitly. Closing an
editor with unsaved changes asks before discarding. Cardfile and Calendar load
their saved data on startup. File Manager only reads files and folders.

An external TextForms executable starts its own process-local `TerminalSession`
and desktop. External programs are not launched by this File Manager yet. Starting
one as a separate process does not embed its windows in Program Manager. Parallel
TUI processes need separate terminals; sharing a terminal would mix input and
output. Embedding external processes would require an additional host protocol.
Forms created in the same process can share the current session through `Show()`;
the accessory launcher uses modeless `Show(this)` so multiple accessories can stay
open on the same desktop. These forms have no handler-local `using` block:
`Show` returns immediately, and normal modeless forms dispose when closed.

The samples target .NET 8 on Windows and run with `--gui` or `--tui`. A terminal
of at least 110 columns and 40 rows is recommended for the larger accessories.
