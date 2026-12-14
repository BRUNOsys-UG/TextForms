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


TextForms führt Windows-Forms-Anwendungen wahlweise als native Windows-GUI oder
als Textoberfläche im Terminal aus. Formulare, `.Designer.cs`-Dateien, Datenmodelle
und Eventhandler werden gemeinsam verwendet; die Moduswahl erfolgt beim Start
desselben Builds.

## Ausprobieren und einbinden

Für vorhandene Fremdanwendungen gibt es den [TextForms Runner](src/TextForms.Runner/README.md).
Er startet moderne WinForms-EXEs/DLLs und klassische .NET-Framework-EXEs ohne
Änderung ihrer Binärdateien. Klassische Anwendungen laufen dabei im
Kompatibilitätsmodus unter modernem .NET; der Runner ist noch kein CLR-4-Backend.

Die WinForms-Laufzeit benötigt Windows. Die Bibliotheken zielen auf .NET 8;
die Tests haben Ziele für .NET 8 und .NET 10. Für den vollständigen Testlauf
müssen die passenden SDK-/Runtime-Versionen verfügbar sein.

```powershell
dotnet run --project samples/HelloForms -- --gui
dotnet run --project samples/HelloForms -- --tui
dotnet run --project samples/RetroForms -- --tui
dotnet run --project samples/RetroForms -- controls --tui
```

[RetroForms](samples/RetroForms/README.md) enthält einen Program Manager mit
Taschenrechner, Notepad, Cardfile, Kalender, Uhr, File Manager, Character Map,
Minesweeper und Klondike-Solitär. Das Sample `controls` zeigt die Standard-Controls:

| Kürzel | Reiter | Beispiele |
|---|---|---|
| Strg+1 | Werte | NumericUpDown, DateTimePicker, MonthCalendar, TrackBar |
| Strg+2 | Tabelle | gebundenes DataGridView, Bildspalte, höhere Zeilen, Zellbearbeitung |
| Strg+3 | Verschachtelt | UserControl, Panel, bearbeitbare TextBox, HScrollBar/VScrollBar |
| Strg+4 | Bilder | PictureBox, eigene Bilddateien, proportionale Darstellung |
| Strg+5 | Schrift | feste Blockschrift in 2, 3 und 4 Zeilen, großer Button |

Eine Anwendung kann TextForms entweder aus NuGet oder direkt über eine Projektverknüpfung verwenden.

#### NuGet-Paket

```powershell
dotnet add package TextForms
```

Das Paket unterstützt Windows-Anwendungen ab .NET 8.0. Es enthält dedizierte Assets für `net8.0-windows` und `net10.0-windows`; kompatible Windows-Runtimes ab .NET 9.0 verwenden das nächstpassende Asset. Das Terminal-Backend verwendet zusätzlich das plattformneutrale Paket `TextForms.Terminal`. Der Einstieg wird auf TextForms umgestellt:

```csharp
using TextForms;

ApplicationConfiguration.Initialize();
TextFormsApplication.Run(new MainForm()); // statt Application.Run(new MainForm())
```

#### Direkte Projektverknüpfung

Für lokale Checkouts oder die Entwicklung aus dem Quellbaum kann das Hauptprojekt direkt eingebunden werden:

```xml
<ProjectReference Include="..\TextForms\src\TextForms\TextForms.csproj" />
```

Der relative Pfad muss vom Anwendungsprojekt auf `src/TextForms/TextForms.csproj` zeigen. Das eingebundene Projekt bringt `TextForms.Terminal` und `Lib.Harmony` transitiv mit. Verwenden Sie entweder NuGet oder eine direkte Projektverknüpfung für die Anwendung; nicht beide Varianten für dieselbe `TextForms`-Assembly.

Für denselben Build in GUI und Terminal wird die Anwendung als Konsolenprogramm gebaut:

```xml
<OutputType>Exe</OutputType>
<DisableWinExeOutputInference>true</DisableWinExeOutputInference>
```

### Moduswahl

Die erste zutreffende explizite Einstellung gewinnt:

| Quelle | Terminal | Native GUI |
|---|---|---|
| `TextFormsOptions.Mode` | `Terminal` | `Native` |
| Kommandozeile | `--tui` | `--gui` |
| `TEXTFORMS_MODE` | `tui` | `gui` |
| automatisch | SSH-Umgebung oder kein interaktiver Desktop | sonst |

Der native Start verwendet `Application.Run` und installiert selbst keine
Runtime-Hooks. Die automatische Auswahl ist keine Zusage, dass jede erkannte
Remote- oder Serverumgebung bereits getestet wurde.

## Unterstützter Umfang

| Control / Bereich | Aktuelle TUI-Funktion |
|---|---|
| Form | Show/Hide, modeloses Show, modales ShowDialog, Aktivierung, Closing/Closed, minimieren/maximieren/wiederherstellen |
| Label, Button | Text, Farben, Ausrichtung, Mnemonics, Button-Aktivierung; große Schrift als feste Blockglyphen |
| TextBox | ein-/mehrzeilige Eingabe, Cursor, ReadOnly/Passwort, Auswahl per Tastatur und Maus, Wortauswahl, Scrollen |
| CheckBox, RadioButton | Zustand und reguläre Events, gruppierte Radio-Auswahl |
| Panel, GroupBox, UserControl | verschachtelte Kind-Controls, Clipping, Fokus; UserControl.Load |
| FlowLayoutPanel, TableLayoutPanel, SplitContainer | Wiederverwendung der verwalteten Layout-/Containerlogik; unterstützte Kinder werden rekursiv dargestellt |
| ListBox, CheckedListBox, ComboBox | Auswahl, Popup, Tastatur und vertikales Scrollen |
| TreeView | echte Nodes, Before/AfterSelect, abbrechbares Expand/Collapse, Navigation und Scrollen |
| ListView | Details-/Listenansicht, Spalten/SubItems, Auswahl, Aktivierung und Scrollen; VirtualMode mit indiziertem Abruf und Suchereignis |
| DataGridView | echte Zellen und Datenbindung, Text-/Checkbox-Bearbeitung, Validierung, Sortieren, variable Zeilenhöhen, Bitmap-Zellen, Navigation und Scrollen |
| NumericUpDown | Eingabe, Validierung, Wertebereich, Increment, Dezimal-/Hexdarstellung, Spin und Mausrad |
| DateTimePicker | Datums-/Zeitbestandteile, Texteingabe, Checkbox, verankerter Kalender-Dropdown mit Übernehmen/Abbrechen |
| MonthCalendar | Einmonatsansicht, Bereiche, Navigation, Min/Max, Wochenbeginn, Wochennummern und hervorgehobene Tage |
| ProgressBar, TrackBar | Fortschritt; Regler mit Tastatur, Mausrad, Ticks, Klicks und Ziehen |
| HScrollBar, VScrollBar | eigenständige Scrollleisten, proportionale Schieber, Pfeile, Seitenklicks, Ziehen, Scroll/ValueChanged |
| MenuStrip, ToolStrip, StatusStrip | Menüs, Textbuttons, CheckOnClick, Dropdown-/Split-Buttons, Labels und Separatoren |
| ContextMenuStrip | Rechtsklick, Shift+F10/Apps, Show/Hide/Close, SourceControl, Untermenüs und abbrechbare Öffnen-/Schließen-Events |
| PictureBox | Halbblock-Bitmaps mit Zoom/Stretch/Center/Normal/AutoSize, Transparenz, Padding, Rahmen und Cache |
| CommonDialog / MessageBox | OpenFileDialog, SaveFileDialog, FolderBrowserDialog und MessageBox als TUI-Dialoge |
| Custom-Controls | eigene Host-Presenter oder einfache Textdarstellung über ITextFormsContent |

Ein nicht unterstützter Typ erhält einen Platzhalter. Das ersetzt keine Prüfung,
ob seine eigene Logik native Handles oder zusätzliche Windows-Funktionen benötigt.
Die detaillierte Bedienung und Sample-Grenzen stehen in
[RetroForms/README.md](samples/RetroForms/README.md).

### Text, Listen und Bilder

TextBox-Auswahl funktioniert mit Shift+Pfeilen, Ctrl+Shift+Links/Rechts,
Shift+Home/End, Ctrl+Shift+Home/End, Ctrl+A, Mausziehen und Wort-Doppelklick.
`SelectionStart`, `SelectionLength`, `SelectedText` und `HideSelection` bleiben
am tatsächlichen Control sichtbar. `TextBoxViewport.ScrollTo` verschiebt den
Ausschnitt eines mehrzeiligen Editors, ohne Text oder Auswahl zu ersetzen.
Zwischenablage, Undo und automatischer Zeilenumbruch sind noch offen.

Eine virtuelle ListView wird über `Items[index]` und `RetrieveVirtualItem` gelesen.
Auswahl und Fokus bleiben auch bei neu erzeugten Items am Index erhalten.
Anwendungscode verwendet `SelectedIndices` statt `SelectedItems`; die Suche läuft
über `SearchForVirtualItem`, ohne alle virtuellen Zeilen abzurufen.

Bitmaps werden auf ein Raster aus einer Spalte und zwei vertikalen Bildpunkten je
Terminalzelle skaliert. `▀` trägt die obere Farbe als Vordergrund und die untere
als Hintergrund. Zoom berücksichtigt die physischen Zellproportionen;
Transparenz wird mit dem Hintergrund verrechnet. Das gilt für PictureBox und
Bildwerte im DataGridView. Größere Grid-Zeilen schaffen Platz für Vorschaubilder.
Eine beschreibende Textformatierung des Hosts bleibt erhalten.

Große Label-/Button-Schrift verwendet eigene, scharfkantige Glyphensätze für
2, 3 oder 4 Terminalzeilen. Es findet keine Bitmap-Skalierung der Schrift statt.
Die Größenwahl folgt der gerundeten Font-Zeilenhöhe relativ zur Formularschrift
bei 96 DPI, unabhängig von der Layoutdichte. Die Blockschrift verwendet
Großbuchstabenformen; ASCII, Umlaute, ß, Grad- und Eurozeichen sind enthalten.
Unbekannte Unicode-Zeichen erhalten ein Fragezeichen. Andere Controls, etwa
TextBoxen, bleiben bei normaler Terminalschrift.

## Darstellung und Optionen

Die Fensterdarstellung orientiert sich an VBDOS: Desktop, Titelbalken, Systemmenü,
Fensterknöpfe und Schatten. Fokussierte Buttons behalten ihre Hintergrundfarbe;
der Fokus wird über die Beschriftung angezeigt. Kompakte Buttons verwenden `[ ]`.

| Option | Bedeutung |
|---|---|
| `Theme`, `Theme.Glyphs` | Farben, Fokusdarstellung und anpassbare Zeichen; Modern oder Classic |
| `Density` | Compact: eine Rasterzeile je Entwurfs-Textzeile; Roomy: zwei; Auto wählt pro Formular nach Platz |
| `CellScale` | zusätzliche Skalierung der Pixel-zu-Zellen-Abbildung |
| `MinimumScreenSize` | virtueller Mindestbildschirm, standardmäßig 100 × 30; kleinere Terminals zeigen einen zentrierten Ausschnitt |
| `ColorDepth` | Auto (Standard): Terminalprofil; alternativ TrueColor, 256/16/8 Farben oder monochrom |
| `ImageCellAspectRatio` | physische Zellbreite/Zellhöhe; sonst gemeldete CellPixelSize oder 1:2 |
| `UseBlockFonts` | große Label-/Button-Schrift; mit false überall normale Schrift |
| `ShowImagePlaceholders` | Beschriftung leerer PictureBoxes; geladene Bilder werden unabhängig davon dargestellt |
| `Presenters` | sitzungsbezogene Registrierung eigener Presenter-Fabriken |

`ITerminal.Capabilities` und `TerminalSession.Capabilities` beschreiben die
bekannten Client-Fähigkeiten. `ConsoleTerminal` wertet zunächst `TERM` und
`COLORTERM` aus. Bei lokalen Windows-Konsolen ohne `TERM` dienen 16 Farben als
Basis, mit `WT_SESSION` TrueColor. SSH übernimmt diese lokalen Windows-Hinweise
nicht. Bei screen/tmux wird die vom Multiplexer angekündigte Farbtiefe verwendet.
`Evidence` nennt die Herkunft; unbekannte Werte bleiben `null`. Ohne bekannte
Farbtiefe verwendet der Renderer 16 Farben. `TERM=dumb` wird abgewiesen, weil die
Vollbildoberfläche VT-Cursorpositionierung benötigt. Ein eigener Transport kann
ein mit seinem Client ausgehandeltes Profil liefern; `ScriptedTerminal` erlaubt
ein frei gesetztes Profil für Tests.

`session.RequestBell()` sendet BEL an den Terminalclient, sofern dessen Profil
Bell nicht ausdrücklich ausschließt. Der Rückgabewert bestätigt nur das Senden:
Ton, visuelles Signal oder Stummschaltung bestimmt der Client. Insbesondere wird
kein Beep auf dem Remote-Server ausgelöst. Bell und Maus bleiben bei der
Umgebungserkennung unbekannt.

Beim Eintritt fragt `ConsoleTerminal` mit
[XTGETTCAP](https://invisible-island.net/xterm/ctlseqs/ctlseqs.html) einzeln `Co`,
`RGB` und `bel` ab. Positive Antworten überschreiben die Umgebungshinweise;
fehlende, ungültige oder negative Antworten lassen den Fallback bestehen.
`CapabilityQueryTimeout` begrenzt die Startwartezeit auf standardmäßig 200 ms
(maximal zwei Sekunden); null Millisekunden deaktivieren die Abfragen.
Fragmentierte Antworten werden gesammelt und von Benutzereingaben getrennt.
Verspätete vollständige Antworten werden ebenfalls verarbeitet; eine neue
Farbtiefe löst ein vollständiges Neuzeichnen aus. Unvollständige Antwortsequenzen
verfallen nach einer Sekunde und sind auf 4096 Zeichen begrenzt.
Eine positive BEL-Antwort bestätigt die Sequenz, nicht deren Hörbarkeit;
die Mausfähigkeit wird durch diese Abfragen nicht ermittelt. Die Parser- und
Renderingtests ersetzen noch keinen praktischen Test mit einem echten SSH-Client.

Layout-Zellmaße und physische Zellproportionen für Bilder haben unterschiedliche
Aufgaben. Ein Terminal-Resize ändert Bildschirm und Viewport; maximierte Fenster
passen ihre Clientfläche und damit das verwaltete Dock-/Anchor-Layout an.
Eigene Größenänderungen am Formular werden ebenfalls ins Raster übernommen.
Freies Größenändern am Fensterrand ist noch nicht implementiert.

Die Bitmap-Umrechnung wird zwischengespeichert. Nach Änderungen an den Pixeln
desselben Bildobjekts aktualisiert `pictureBox.Invalidate()` beziehungsweise
`grid.Invalidate()` die Darstellung. Windows Terminal und SSH verwenden mangels
verlässlicher gemeldeter Schriftmaße standardmäßig das Bild-Zellverhältnis 1:2;
es kann in den Optionen überschrieben werden.

## Eigene Presenter des Hosts

Die öffentliche API erlaubt anwendungsspezifische Darstellung ohne Abhängigkeit
von Host-Typen in TextForms:

```csharp
using TextForms;
using TextForms.Presenters;
using TextForms.Terminal;

var options = new TextFormsOptions();
options.Presenters.Register<MyControl>(() => new MyPresenter());
// Im STA-Einstieg nach ApplicationConfiguration.Initialize():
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

`terminal`, `mainForm` und `MyControl` stellt in diesem Beispiel der Host bereit.
Die Sitzung übernimmt einen Snapshot der Registrierungen. Die nächstgelegene
registrierte Basisklasse hat Vorrang vor eingebauten Presentern und
`ITextFormsContent`. Eine Fabrik erzeugt einen Presenter je verwendetem
registrierten Typ und Sitzung; er wird von passenden Controls geteilt und am
Sitzungsende über Dispose freigegeben. Per-Control-Zustand bleibt getrennt.
`TryRegister<T>` ergänzt einen Standard ohne Überschreiben.

`PaintContext` liefert Theme, Zellmaße, Fokus, Zeichenfläche und Kinddarstellung.
`DrawImage` nutzt den Bitmap-Renderer für Host-Bilder; nach Pixeländerungen muss
dessen `revision` erhöht werden. `GetInvalidationVersion` ermöglicht Caches,
die ohne HWND auf Invalidate reagieren. Bilder und weitere Host-Ressourcen
bleiben in der Verantwortung des Hosts.

Presenter können Tastatur, Zeichen, Klicks, Ziehen und Scrollen behandeln.
`UseNativeMouseEvents=false` unterdrückt zusätzliche pixelbasierte Mouse-Handler
des Controls. `ITextFormsContent.TerminalText` bietet eine einfachere Alternative
für lesbaren Inhalt eigener Controls. Host-Presenter und diese Textschnittstelle
ersetzen keine automatische Ausführung von GDI-/OnPaint-Code.

## Bedienung

| Eingabe | Wirkung |
|---|---|
| Tab / Shift+Tab | nächstes / vorheriges Control, auch in verschachtelten Containern |
| Enter / Esc | AcceptButton / CancelButton; Editor- und Popup-Verhalten abhängig vom Control |
| Leertaste | Button, CheckBox, RadioButton auslösen |
| Alt+Buchstabe | Mnemonic, etwa &Speichern |
| F10 | Menü aktivieren |
| Shift+F10 / Apps / Rechtsklick | Kontextmenü, sofern zugeordnet |
| Alt+Minus / Alt+Leertaste | Systemmenü |
| Strg+F4 / Alt+F4 | Fenster schließen |
| Strg+F6 | nächstes Fenster |
| Strg+F9 / Strg+F10 / Strg+F5 | minimieren / maximieren / wiederherstellen |

Linksklick setzt den Fokus und führt die Control-Aktion aus. Doppelklick,
Rechtsklick, Mausrad und Ziehen werden controlabhängig unterstützt. Am Titelbalken
lassen sich Fenster verschieben; minimierte Fenster erscheinen als Symbole in der
untersten Zeile. Kalender-Dropdowns öffnen unter ihrem Feld, bei Platzmangel darüber.
Esc oder ein Außenklick schließt sie ohne Übernahme.

## Architektur

| Projekt / Baustein | Aufgabe |
|---|---|
| [TextForms.Terminal](src/TextForms.Terminal/) | plattformneutrale Zellen, Canvas, ScreenBuffer, ANSI/VT-Differenzrenderer, Viewport, ITerminal, ConsoleTerminal und ScriptedTerminal |
| [TextForms](src/TextForms/) | Windows-/WinForms-Laufzeit, Moduswahl, TerminalSession, Fenster, Eingaben, Presenter und Runtime-Hooks |
| [HelloForms](samples/HelloForms/) | kleines Beispiel mit gemeinsamem Formular und Designer für GUI/TUI |
| [RetroForms](samples/RetroForms/) | interaktive Anwendungen und Control-Demos |
| [Tests](tests/TextForms.Tests/) | skriptgesteuerte Eingaben, Control-Zustände, Events, Rendering und Host-Integration |

Der Control-Baum und die fachlichen Zustände gehören den echten WinForms-Objekten.
TextForms hält ergänzend Sitzung, Fenster, Fokusabgleich, Scrollpositionen und
Render-Caches. [RuntimeHooks](src/TextForms/Interop/RuntimeHooks.cs) verhindern die
native Fenstererzeugung der Anwendungs-Controls über Harmony. Presenter liefern
Darstellung und die Teile des Verhaltens, die sonst native Controls ausführen.
Geschützte On-/Process-Methoden und ausgewählte interne Zugriffe verbinden beides.
Ein Fork der WinForms-Runtime oder vorgetäuschte HWNDs sind dafür nicht nötig.

Jede Sitzung gehört einem UI-Thread. Ein eigener SynchronizationContext und eine
Warteschlange unterstützen Invoke/BeginInvoke/EndInvoke, await und BackgroundWorker.
Die Schleife verteilt zusätzlich Windows-Nachrichten, damit etwa WinForms-Timer
arbeiten. `TextFormsApplication.HasSession(control)` kann einem Host auch ohne
Handle signalisieren, dass Dispatch über eine Terminal-Sitzung möglich ist.

## Validierung und Grenzen

```powershell
dotnet build TextForms.slnx
dotnet test tests/TextForms.Tests/TextForms.Tests.csproj
```

Die Tests haben Ziele für .NET 8 und .NET 10. Der bestehende CI-Workflow führt
.NET 8 in Release auf einem selbst gehosteten Windows-Runner aus. Für einen Lauf
mit nur diesem Testziel:

```powershell
dotnet test tests/TextForms.Tests/TextForms.Tests.csproj -p:TextFormsTestFrameworks=net8.0-windows -f net8.0-windows
```

Beim lokalen Lauf am 13. November 2026 bestanden alle 231 Tests je Ziel
(.NET 8 und .NET 10). Geprüft werden unveränderte Formular-/Designer-Fixtures
ohne native Handles, Dialoge, Fokus, Validierung, Threading, virtuelle ListViews
mit 100.000 Zeilen, Bilddarstellung, Blockschrift und Host-Presenter.
GUI- und TUI-Samples wurden außerdem lokal geprüft. Frühere
HelloForms-Konsolenprüfungen haben echte Tastatur-/Mauseingaben und einen Prozess
ohne native WinForms-Anwendungsfenster bestätigt; das ersetzt keinen Remote-Test.

Wesentliche Grenzen:

- **Windows-Abhängigkeit:** Das WinForms-Backend benötigt weiterhin Windows,
  user32 und GDI+. Versteckte Hilfs-/Message-only-Fenster der Runtime können
  entstehen. Nur TextForms.Terminal ist unabhängig von WinForms.
- **Runtime-Interna:** Harmony-Hooks, Reflection und UnsafeAccessor hängen an
  konkreten WinForms-Versionen, etwa für Zustand, Auswahl, Fokus und Grid-Editing.
  Neue Runtime-Versionen müssen überprüft werden. Native AOT und Trimming sind
  mit diesem Ansatz nicht unterstützt; Hooks werden prozessweit installiert.
- **Native Fenstersemantik:** Anwendungs-Controls erhalten kein HWND;
  HandleCreated, native WndProc-Overrides und handlegebundene Funktionen stehen
  nicht allgemein zur Verfügung. OnPaint, OwnerDraw, ActiveX und WebViews werden
  nicht automatisch umgesetzt. Eigene Controls benötigen passende Presenter.
- **Eingaben:** KeyUp folgt unmittelbar auf KeyDown. Die Terminalbelegung begrenzt
  verfügbare Tasten. Mausbewegungen treiben einzelne Presenter, etwa zum Ziehen;
  eine vollständige native MouseMove-/MouseEnter-/MouseLeave-Pipeline fehlt.
  ButtonBase erhält seine Aktivierung ohne die nativen MouseDown/MouseUp-Pfade.
- **Text:** Noch kein WordWrap, keine Zwischenablage und kein Undo. Zeichen mit
  doppelter Breite, kombinierende Zeichen und vollständiges Graphem-Editing sind
  nicht allgemein abgedeckt. Blockschrift ist zunächst auf Label/Button begrenzt.
- **Control-Tiefe:** TreeView-/ListView-Bilder und ListView-Gruppen, vollständige
  Mehrfachauswahl/Drag-and-drop, Toolbar-Überlauf und alle ToolStrip-Host-Controls,
  komplexe Grid-Zelltypen und Icon-Werte sind nicht vollständig implementiert.
  MonthCalendar zeigt einen Monat; DateTimePicker navigiert grundlegende Teile
  auch bei CustomFormat.
- **Scrollen und Fenster:** Eigenständige ScrollBars sind bedienbar; implizite
  Panel.AutoScroll-Leisten, Halten mit Auto-Repeat und Ziehen der internen
  List-/Tree-Scrollschieber fehlen. MDI, freies Größenändern per Fensterrand und
  Verschieben per Tastatur sind noch offen.
- **Layout:** Zellrundung kann Überlappungen verursachen. AutoSize-Blocktext kann
  mehr Breite benötigen als native Schrift. Übergroße Formulare und Inhalte
  werden geclippt; automatisches Viewport-Panning fehlt.
- **Betrieb:** Server Core, echte SSH-Verbindungen und weitere Terminal-Hosts
  einschließlich ihrer Maus-/Schriftkombinationen sind noch gesondert zu prüfen.
  Gleichzeitige native Fenster und TUI im selben Prozess sind kein unterstütztes
  Betriebsszenario. Eine Sitzung ersetzt Application.Run, aber nicht die gesamte
  Application-API oder deren Fehler-/Idle-Semantik.
