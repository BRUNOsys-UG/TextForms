# TextForms

```text
░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░
░░░░╭│≡│          HelloForms           │▁│□│×│╮░░░░░░
░░░░│                                         │░░░░░░
░░░░│  Hello World                            │░░░░░░
░░░░│                                         │░░░░░░
░░░░│  ┌───────────────────────────────────┐  │░░░░░░
░░░░│  │Hello World                        │  │░░░░░░
░░░░│  └───────────────────────────────────┘  │░░░░░░
░░░░│                                         │░░░░░░
░░░░│  ┏━━━━━━━━━━━━━━━┓                      │░░░░░░
░░░░│  ┃     Apply     ┃                      │░░░░░░
░░░░│  ┗━━━━━━━━━━━━━━━┛                      │░░░░░░
░░░░│                                         │░░░░░░
░░░░╰─────────────────────────────────────────╯░░░░░░
░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░
```

TextForms runs Windows Forms applications either as a native Windows GUI or as a text-based interface in the terminal. Forms, `.Designer.cs` files, data models, and event handlers are shared; the mode is selected at startup using the same build.

## Try it out and integrate it

For existing third-party applications, there is the [TextForms Runner](src/TextForms.Runner/README.md). It launches modern WinForms EXEs/DLLs and classic .NET Framework EXEs without modifying their binaries. Classic applications run in compatibility mode on modern .NET; the Runner is not yet a CLR 4 backend.

The WinForms runtime requires Windows. The libraries target .NET 8; tests target .NET 8 and .NET 10. The corresponding SDK/runtime versions must be installed to run the complete test suite.

```powershell
dotnet run --project samples/HelloForms -- --gui
dotnet run --project samples/HelloForms -- --tui
dotnet run --project samples/RetroForms -- --tui
dotnet run --project samples/RetroForms -- controls --tui
```

[RetroForms](samples/RetroForms/README.md) includes a Program Manager with Calculator, Notepad, Cardfile, Calendar, Clock, File Manager, Character Map, Minesweeper, and Klondike Solitaire. The `controls` sample demonstrates standard controls:

| Shortcut | Tab | Examples |
|---|---|---|
| Ctrl+1 | Values | NumericUpDown, DateTimePicker, MonthCalendar, TrackBar |
| Ctrl+2 | Grid | data-bound DataGridView, image column, taller rows, cell editing |
| Ctrl+3 | Nested | UserControl, Panel, editable TextBox, HScrollBar/VScrollBar |
| Ctrl+4 | Images | PictureBox, custom image files, proportional rendering |
| Ctrl+5 | Fonts | fixed block fonts spanning 2, 3, and 4 lines; large button |

Applications can consume TextForms either from NuGet or as a direct project reference.

#### NuGet package

```powershell
dotnet add package TextForms
```

The package supports .NET 8.0 and later Windows applications. It provides dedicated assets for `net8.0-windows` and `net10.0-windows`; .NET 9.0 and later compatible Windows runtimes use the nearest compatible asset. The terminal backend depends on the platform-neutral `TextForms.Terminal` package. Its entry point is changed to use TextForms:

```csharp
using TextForms;

ApplicationConfiguration.Initialize();
TextFormsApplication.Run(new MainForm()); // instead of Application.Run(new MainForm())
```

#### Direct project reference

For source checkouts or local development, reference the main project directly:

```xml
<ProjectReference Include="..\TextForms\src\TextForms\TextForms.csproj" />
```

Adjust the relative path to point from the application project to `src/TextForms/TextForms.csproj`. The referenced project brings `TextForms.Terminal` and `Lib.Harmony` transitively. Use either NuGet or direct project references for the application; do not add both forms of the same `TextForms` assembly.

To use the same build for both GUI and terminal modes, build the application as a console executable:

```xml
<OutputType>Exe</OutputType>
<DisableWinExeOutputInference>true</DisableWinExeOutputInference>
```

### Mode selection

The first applicable explicit setting takes precedence:

| Source | Terminal | Native GUI |
|---|---|---|
| `TextFormsOptions.Mode` | `Terminal` | `Native` |
| Command line | `--tui` | `--gui` |
| `TEXTFORMS_MODE` | `tui` | `gui` |
| Automatic | SSH environment or no interactive desktop | otherwise |

Native startup uses `Application.Run` and does not itself install runtime hooks. Automatic detection does not imply that every detected remote or server environment has already been tested.

## Supported functionality

| Control / area | Current TUI functionality |
|---|---|
| Form | Show/Hide, modeless Show, modal ShowDialog, activation, Closing/Closed, minimize/maximize/restore |
| Label, Button | text, colors, alignment, mnemonics, button activation; large text using fixed block glyphs |
| TextBox | single-/multiline input, cursor, ReadOnly/password, keyboard and mouse selection, word selection, scrolling |
| CheckBox, RadioButton | state and regular events, grouped radio selection |
| Panel, GroupBox, UserControl | nested child controls, clipping, focus; UserControl.Load |
| FlowLayoutPanel, TableLayoutPanel, SplitContainer | reuse of managed layout/container logic; supported children are rendered recursively |
| ListBox, CheckedListBox, ComboBox | selection, popup, keyboard interaction, and vertical scrolling |
| TreeView | actual nodes, Before/AfterSelect, cancelable Expand/Collapse, navigation, and scrolling |
| ListView | details/list views, columns/SubItems, selection, activation, and scrolling; VirtualMode with indexed retrieval and search events |
| DataGridView | actual cells and data binding, text/checkbox editing, validation, sorting, variable row heights, bitmap cells, navigation, and scrolling |
| NumericUpDown | input, validation, value range, increment, decimal/hexadecimal display, spin buttons, and mouse wheel |
| DateTimePicker | date/time components, text input, checkbox, anchored calendar dropdown with Apply/Cancel |
| MonthCalendar | single-month view, ranges, navigation, Min/Max, first day of week, week numbers, and highlighted dates |
| ProgressBar, TrackBar | progress; slider with keyboard, mouse wheel, ticks, clicks, and dragging |
| HScrollBar, VScrollBar | standalone scrollbars, proportional thumbs, arrows, page clicks, dragging, Scroll/ValueChanged |
| MenuStrip, ToolStrip, StatusStrip | menus, text buttons, CheckOnClick, dropdown/split buttons, labels, and separators |
| ContextMenuStrip | right-click, Shift+F10/Apps, Show/Hide/Close, SourceControl, submenus, and cancelable opening/closing events |
| PictureBox | half-block bitmaps with Zoom/Stretch/Center/Normal/AutoSize, transparency, padding, borders, and caching |
| CommonDialog / MessageBox | OpenFileDialog, SaveFileDialog, FolderBrowserDialog, and MessageBox as TUI dialogs |
| Custom controls | custom host presenters or simple text rendering via ITextFormsContent |

Unsupported types receive a placeholder. This does not remove the need to check whether their own logic requires native handles or additional Windows features. Detailed operation and sample limitations are documented in [RetroForms/README.md](samples/RetroForms/README.md).

### Text, lists, and images

TextBox selection supports Shift+arrow keys, Ctrl+Shift+Left/Right, Shift+Home/End, Ctrl+Shift+Home/End, Ctrl+A, mouse dragging, and double-click word selection. `SelectionStart`, `SelectionLength`, `SelectedText`, and `HideSelection` remain reflected in the actual control. `TextBoxViewport.ScrollTo` scrolls the viewport of a multiline editor without replacing text or selection. Clipboard support, undo, and automatic word wrapping are still pending.

A virtual ListView is accessed through `Items[index]` and `RetrieveVirtualItem`. Selection and focus remain tied to indices even when items are recreated. Application code uses `SelectedIndices` rather than `SelectedItems`; searches use `SearchForVirtualItem` without retrieving all virtual rows.

Bitmaps are scaled to a grid containing one column and two vertically stacked image pixels per terminal cell. The `▀` character displays the upper color as foreground and the lower color as background. Zoom accounts for the physical proportions of terminal cells; transparency is composited against the background. This applies to PictureBox and image values in DataGridView. Taller grid rows provide space for image previews. Descriptive text formatting supplied by the host is preserved.

Large Label/Button text uses dedicated, sharp-edged glyph sets spanning 2, 3, or 4 terminal rows. Fonts are not scaled as bitmaps. Size selection follows the rounded font line height relative to the form font at 96 DPI, independently of layout density. Block fonts use uppercase letterforms; ASCII, German umlauts, ß, degree signs, and euro signs are included. Unsupported Unicode characters are replaced with a question mark. Other controls, such as TextBox, retain normal terminal text.

## Appearance and options

Window rendering is inspired by VBDOS: desktop, title bars, system menus, window buttons, and shadows. Focused buttons retain their background color; focus is indicated through the label. Compact buttons use `[ ]`.

| Option | Description |
|---|---|
| `Theme`, `Theme.Glyphs` | colors, focus rendering, and customizable characters; Modern or Classic |
| `Density` | Compact: one grid row per design-time text line; Roomy: two; Auto selects based on available space for each form |
| `CellScale` | additional scaling for pixel-to-cell mapping |
| `MinimumScreenSize` | virtual minimum screen, default 100 × 30; smaller terminals show a centered viewport |
| `ColorDepth` | Auto (default): terminal profile; alternatively TrueColor, 256/16/8 colors, or monochrome |
| `ImageCellAspectRatio` | physical cell width/height; otherwise reported CellPixelSize or 1:2 |
| `UseBlockFonts` | large Label/Button text; false uses normal text everywhere |
| `ShowImagePlaceholders` | labels for empty PictureBoxes; loaded images are rendered regardless |
| `Presenters` | per-session registration of custom presenter factories |

`ITerminal.Capabilities` and `TerminalSession.Capabilities` describe known client capabilities. `ConsoleTerminal` initially evaluates `TERM` and `COLORTERM`. Local Windows consoles without `TERM` default to 16 colors, or TrueColor when `WT_SESSION` is present. SSH does not inherit these local Windows indicators. Under screen/tmux, the color depth advertised by the multiplexer is used. `Evidence` identifies the source; unknown values remain `null`. Without a known color depth, the renderer uses 16 colors. `TERM=dumb` is rejected because the full-screen interface requires VT cursor positioning. A custom transport can provide a profile negotiated with its client; `ScriptedTerminal` allows arbitrary profiles for testing.

`session.RequestBell()` sends BEL to the terminal client unless its profile explicitly disallows it. The return value only confirms transmission: the client determines whether an audible tone, visual alert, or mute behavior occurs. In particular, no beep is triggered on the remote server. Bell and mouse support remain unknown during environment detection.

At startup, `ConsoleTerminal` individually queries `Co`, `RGB`, and `bel` using [XTGETTCAP](https://invisible-island.net/xterm/ctlseqs/ctlseqs.html). Positive responses override environment-derived hints; missing, invalid, or negative responses leave the fallback in place. `CapabilityQueryTimeout` limits startup waiting to 200 ms by default (maximum two seconds); setting it to zero milliseconds disables queries. Fragmented responses are collected and separated from user input. Complete late responses are also processed; a changed color depth triggers a full redraw. Incomplete response sequences expire after one second and are limited to 4,096 characters. A positive BEL response confirms the sequence, not that it will be audible; mouse support is not detected by these queries. Parser and rendering tests do not replace real-world testing with an actual SSH client.

Layout cell dimensions and physical cell proportions used for images serve different purposes. Resizing a terminal changes the screen and viewport; maximized windows adjust their client area and therefore the managed Dock/Anchor layout. Programmatic form resizing is also reflected in the grid. Free resizing by dragging window borders is not yet implemented.

Bitmap conversion is cached. After changing pixels of the same image object, `pictureBox.Invalidate()` or `grid.Invalidate()` refreshes the display. Windows Terminal and SSH default to an image cell aspect ratio of 1:2 because reliable reported font metrics are unavailable; this can be overridden in the options.

## Custom host presenters

The public API enables application-specific rendering without introducing dependencies on host types into TextForms:

```csharp
using TextForms;
using TextForms.Presenters;
using TextForms.Terminal;

var options = new TextFormsOptions();
options.Presenters.Register<MyControl>(() => new MyPresenter());
// In the STA entry point, after ApplicationConfiguration.Initialize():
TextFormsApplication.Run(new MainForm(), options);

sealed class MyControl : Control { }

sealed class MyPresenter : ControlPresenter
{
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var style = context.StyleOf(control);
        canvas.Fill(' ', style);
        canvas.DrawText(0, 0, control.Text.AsSpan(), style);
    }
}
```

In this example, the host supplies `terminal`, `mainForm`, and `MyControl`. The session takes a snapshot of the registrations. The closest registered base class takes precedence over built-in presenters and `ITextFormsContent`. A factory creates one presenter per registered type used within a session; matching controls share it, and it is disposed of at session end. Per-control state remains separate. `TryRegister<T>` adds a default without overwriting an existing registration.

`PaintContext` provides the theme, cell dimensions, focus, canvas, and child rendering. `DrawImage` uses the bitmap renderer for host images; after pixel changes, its `revision` must be incremented. `GetInvalidationVersion` enables caches that respond to Invalidate without an HWND. Images and other host resources remain the host's responsibility.

Presenters can handle keyboard input, characters, clicks, dragging, and scrolling. `UseNativeMouseEvents=false` suppresses additional pixel-based mouse handlers on the control. `ITextFormsContent.TerminalText` provides a simpler alternative for readable content from custom controls. Host presenters and this text interface do not automatically execute GDI/OnPaint code.

## Controls and keyboard shortcuts

| Input | Action |
|---|---|
| Tab / Shift+Tab | next / previous control, including within nested containers |
| Enter / Esc | AcceptButton / CancelButton; editor and popup behavior depends on the control |
| Space | activate Button, CheckBox, or RadioButton |
| Alt+letter | mnemonic, e.g. &Save |
| F10 | activate menu |
| Shift+F10 / Apps / right-click | context menu, when assigned |
| Alt+Minus / Alt+Space | system menu |
| Ctrl+F4 / Alt+F4 | close window |
| Ctrl+F6 | next window |
| Ctrl+F9 / Ctrl+F10 / Ctrl+F5 | minimize / maximize / restore |

Left-click sets focus and executes the control action. Double-clicking, right-clicking, mouse wheel input, and dragging are supported depending on the control. Windows can be moved by dragging their title bars; minimized windows appear as icons in the bottom row. Calendar dropdowns open below their field, or above it if space is insufficient. Esc or clicking outside closes them without applying the selection.

## Architecture

| Project / component | Purpose |
|---|---|
| [TextForms.Terminal](src/TextForms.Terminal/) | platform-neutral cells, Canvas, ScreenBuffer, ANSI/VT differential renderer, Viewport, ITerminal, ConsoleTerminal, and ScriptedTerminal |
| [TextForms](src/TextForms/) | Windows/WinForms runtime, mode selection, TerminalSession, windows, input, presenters, and runtime hooks |
| [HelloForms](samples/HelloForms/) | small example using the same form and designer for GUI/TUI |
| [RetroForms](samples/RetroForms/) | interactive applications and control demos |
| [Tests](tests/TextForms.Tests/) | scripted inputs, control states, events, rendering, and host integration |

The control tree and application state belong to the actual WinForms objects. TextForms additionally maintains the session, windows, focus synchronization, scroll positions, and rendering caches. [RuntimeHooks](src/TextForms/Interop/RuntimeHooks.cs) use Harmony to prevent native window creation for application controls. Presenters provide rendering and the aspects of behavior otherwise performed by native controls. Protected On/Process methods and selected internal accesses connect the two. This does not require forking the WinForms runtime or faking HWNDs.

Each session belongs to one UI thread. A dedicated SynchronizationContext and queue support Invoke/BeginInvoke/EndInvoke, await, and BackgroundWorker. The event loop also dispatches Windows messages so that, for example, WinForms timers continue to work. `TextFormsApplication.HasSession(control)` can signal to a host that dispatch through a terminal session is possible even without a handle.

## Validation and limitations

```powershell
dotnet build TextForms.slnx
dotnet test tests/TextForms.Tests/TextForms.Tests.csproj
```

Tests target .NET 8 and .NET 10. The existing CI workflow runs .NET 8 in Release mode on a self-hosted Windows runner. To run only this test target:

```powershell
dotnet test tests/TextForms.Tests/TextForms.Tests.csproj -p:TextFormsTestFrameworks=net8.0-windows -f net8.0-windows
```

During local testing on November 13, 2026, all 231 tests passed for each target (.NET 8 and .NET 10). Tests cover unmodified form/designer fixtures without native handles, dialogs, focus, validation, threading, virtual ListViews with 100,000 rows, image rendering, block fonts, and host presenters. GUI and TUI samples were also tested locally. Earlier HelloForms console tests confirmed real keyboard/mouse input and a process without native WinForms application windows; this is not a substitute for remote testing.

Key limitations:

- **Windows dependency:** The WinForms backend still requires Windows, user32, and GDI+. Hidden runtime helper/message-only windows may be created. Only TextForms.Terminal is independent of WinForms.
- **Runtime internals:** Harmony hooks, reflection, and UnsafeAccessor depend on specific WinForms versions, for example for state, selection, focus, and grid editing. New runtime versions must be checked. Native AOT and trimming are not supported with this approach; hooks are installed process-wide.
- **Native window semantics:** Application controls do not receive HWNDs; HandleCreated, native WndProc overrides, and handle-dependent functions are not generally available. OnPaint, OwnerDraw, ActiveX, and WebViews are not automatically supported. Custom controls require suitable presenters.
- **Input:** KeyUp immediately follows KeyDown. Terminal key mappings limit the keys available. Mouse movement drives individual presenters, for example for dragging; a complete native MouseMove/MouseEnter/MouseLeave pipeline is missing. ButtonBase is activated without the native MouseDown/MouseUp paths.
- **Text:** No WordWrap, clipboard, or undo yet. Double-width characters, combining characters, and full grapheme editing are not generally supported. Block fonts are currently limited to Label/Button.
- **Control coverage:** TreeView/ListView images and ListView groups, full multi-selection/drag-and-drop, toolbar overflow and all ToolStrip host controls, complex grid cell types, and icon values are not fully implemented. MonthCalendar displays one month; DateTimePicker supports basic navigation even with CustomFormat.
- **Scrolling and windows:** Standalone ScrollBars are interactive; implicit Panel.AutoScroll bars, hold-to-repeat, and dragging internal List/Tree scrollbar thumbs are missing. MDI, free resizing by dragging window borders, and moving windows via keyboard are still pending.
- **Layout:** Cell rounding can cause overlaps. AutoSize block text may need more width than native text. Oversized forms and content are clipped; automatic viewport panning is missing.
- **Operation:** Server Core, actual SSH connections, and additional terminal hosts—including their mouse/font combinations—still require separate testing. Simultaneous native windows and a TUI within the same process are not supported. A session replaces Application.Run, but not the entire Application API or its error/idle semantics.
