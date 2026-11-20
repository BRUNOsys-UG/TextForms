# TextForms Runner

Startet fremde WinForms-Anwendungen als Textoberfläche, ohne die Originaldateien
oder ihren Quellcode zu ändern. Der Runner läuft auf Windows. Er benötigt einen
installierten modernen .NET Desktop Runtime und einen `dotnet`-Host im PATH.

## Bauen und starten

Vom Repository-Stamm aus:

```powershell
dotnet publish src/TextForms.Runner -c Release --self-contained false -o .artifacts/TextForms.Runner

.\.artifacts\TextForms.Runner\TextForms.Runner.exe "C:\Programme\MeineAnwendung.exe"
.\.artifacts\TextForms.Runner\TextForms.Runner.exe "C:\Programme\MeineAnwendung.dll" -- "erstes Argument"
```

Das **gesamte Ausgabe-Verzeichnis** weitergeben, nicht nur die Runner-EXE.
Es enthält den Startup-Hook, TextForms und Harmony. Die Zielanwendung bleibt in
ihrem ursprünglichen Verzeichnis mit ihren eigenen DLLs, Ressourcen und Dateien.
Das Arbeitsverzeichnis des Aufrufers bleibt erhalten; die BaseDirectory wird
auf das Verzeichnis der Ziel-Assembly gesetzt.

Bei einem modernen .NET-Apphost (`MeineAnwendung.exe`) lädt der Runner die
zugehörige `MeineAnwendung.dll`. Bei klassischen, rein verwalteten EXEs wird
die EXE selbst als Assembly gestartet. Die Zielanwendung läuft in einem eigenen
Prozess; ihre Argumente und ihr Exitcode werden weitergereicht.

## Single-file-Anwendungen

Gebündelte .NET-EXEs werden automatisch an ihrem Bundle-Header erkannt. Der
Runner liest das Manifest einschließlich komprimierter Einträge und legt die
Anwendungsdateien in einem eigenen Cache unter
`%LOCALAPPDATA%\TextForms\Runner\Bundles` ab. Das ursprüngliche Bundle wird nicht
verändert. Pfade, Payload-Grenzen und deklarierte Dekompressionsgrößen werden
vor beziehungsweise während des Schreibens geprüft.

Die Anwendung wird danach mit einer installierten passenden .NET Desktop
Runtime gestartet. Ihre eigenen DLLs und nativen Abhängigkeiten bleiben erhalten;
gebündelte Framework-Assemblies werden aus Ausgabe und Dependency-Manifest
entfernt. Die Runtime-Konfiguration verweist auf die entsprechenden Shared
Frameworks. So kann Harmony die separate JIT-Bibliothek verwenden, die beim
direkten Start eines selbstständigen Bundles in der EXE fehlen kann.

Der Cache wird anhand des SHA-256 der vollständigen EXE wiederverwendet. Nach
dem Beenden aller zugehörigen Anwendungen kann er bei Bedarf gelöscht werden.
BaseDirectory und Assembly-Pfade zeigen bei diesem Start auf die rekonstruierte
Anwendung im Cache. Nicht eingebettete Begleitdateien neben der ursprünglichen
EXE werden nicht automatisch kopiert. Die Argumente des Aufrufers bleiben
erhalten; Anwendungen, die ihren ursprünglichen EXE-Pfad voraussetzen, müssen
gesondert geprüft werden. Deaktivierte Startup-Hooks werden nicht umgangen.

Als konkreter Nachweis wurde die unveränderte `LabTrack.exe` (.NET 8,
self-contained, Single-file, x64) gestartet. Ihr eingebauter `--smoke-test`
bestand mit eigener Testdatenbank: Anlegen, Ändern, Suche/Statusfilter,
CSV-Export, Löschen und Validierung. Die Terminalausgabe wurde aufgezeichnet;
der Bitmap-Screenshot des Samples ist kein Nachweis einer allgemeinen
`DrawToBitmap`-/OwnerDraw-Unterstützung im Terminal.

## Klassische .NET-Framework-Anwendungen

**Klassische EXEs werden unter modernem .NET ausgeführt, nicht unter CLR 4.**
Das ist ein Kompatibilitätsmodus für vorhandene Binärdateien. Es ist noch kein
TextForms-Backend für die originale .NET-Framework-Runtime.

Für exakt erkannte, verschobene Framework-APIs gibt es zusätzlich einen
Kompatibilitätsadapter. Der alte Konstruktor
`Mutex(bool, string, out bool, MutexSecurity)` wird in einer privaten Cache-Kopie
der Eingangsassembly durch `MutexAcl.Create` ersetzt. Alle vier Argumente,
einschließlich der Zugriffsrechte, bleiben erhalten. Der Originaldatei wird
nichts geschrieben. Andere Mutex-Überladungen und unbekannte APIs werden nicht
ersetzt. Die Tests lesen den DACL des erzeugten Mutex zurück und prüfen die
angeforderten Rechte auch bei Ausführung unter .NET 8.

Diese Kopien liegen unter `%LOCALAPPDATA%\TextForms\Runner\LegacyApis`, getrennt
nach SHA-256 der Originaldatei. App-Basisverzeichnis, `.exe.config` und die Suche
nach privaten DLLs verweisen weiterhin auf das Originalverzeichnis. Der Pfad der
geladenen Assembly und das erste Argument von `Environment.GetCommandLineArgs()`
zeigen bei einer adaptierten EXE jedoch auf die Kopie. Die Originalsignatur kann
für geänderten IL-Code nicht neu ausgestellt werden. Eigene Integritätsprüfungen,
Plug-in-Loader und weitere Framework-APIs sind damit nicht allgemein kompatibel;
der Adapter bearbeitet derzeit nur die Eingangsassembly.

Die entfernten Typen `System.Security.Cryptography.ProtectedMemory` und
`MemoryProtectionScope` werden aus dem alten `System.Security` auf
`TextForms.Compatibility.dll` abgebildet. Diese Fassade ruft wie .NET Framework
die Windows-Funktionen `SystemFunction040/041` auf. Die Daten werden im
übergebenen Array verschlüsselt beziehungsweise entschlüsselt; es gibt keinen
Klartext-Ersatz. Blockgröße (16 Byte), Scope-Werte und Fehler werden geprüft.
Tests decken Rundläufe aller Scopes, die Zusammenarbeit mit dem originalen
.NET-Framework-Code in beide Richtungen und die Prozessbindung von `SameProcess`
ab. Der versionierte Cache verhindert, dass ältere Kopien ohne diese Abbildung
wiederverwendet werden. Die Kompatibilitäts-DLL gehört zur vollständigen
Runner-Ausgabe und muss mitgegeben werden.

Für KeePass 2.62 beseitigt diese Abbildung den gemeldeten Mutex-Konstruktorfehler.
Ein Test mit einer separaten leeren KeePass-Konfiguration erreichte das
Hauptfenster im Terminal und schloss es wieder. Passwortdatenbanken und
Kennwortoperationen waren nicht Teil dieses Starttests. Zusätzlich wurde in einem
separaten .NET-8-Prozess KeePass' tatsächlicher `ProtectedString` mit synthetischen
UTF-8-Daten instanziiert und wieder ausgelesen; sein gewählter Schutzmodus war
`ProtectedMemory`. Echte Passwortdatenbanken waren nicht Teil dieser Prüfung.

Der automatisierte Nachweis verwendet eine echte, gegen .NET Framework 4.8
kompilierte WinForms-EXE mit einer separaten DLL und ohne TextForms-Referenz.
TextBox, Button, Label, Eventhandler, STA, Argumente und das Schließen wurden in
einem separaten Prozess geprüft. Alle drei Einstiege werden getestet:
`Application.Run(Form)`, `Application.Run(ApplicationContext)` mit überschriebenem
`OnMainFormClosed`, und `Application.Run()` mit `Application.ExitThread()`.
Die gleichen Tests laufen mit frameworkabhängigen Builds für .NET 8 und .NET 10.

Nicht jede Framework-Anwendung kann unter modernem .NET laufen. Unter anderem
sind Remoting, zusätzliche AppDomains, alte Framework-Interna, GAC-Abhängigkeiten,
Binding-Redirects und alte Serialisierungs-/Konfigurationsmechanismen nicht
allgemein kompatibel. Der Hook setzt `APP_CONFIG_FILE` auf die `.exe.config`;
das emuliert weder den alten CLR-Konfigurationslader noch sämtliche Framework-APIs.
Private verwaltete DLLs/EXEs und Satelliten-Assemblies werden im Anwendungsverzeichnis
gesucht. Zusätzliche private Suchpfade und die GAC-Auflösung werden nicht emuliert.
Eine typische Drittanbieter-Anwendung muss daher einzeln getestet werden.

Bei einer mit `Requires32Bit` markierten EXE wählt der Runner automatisch den
installierten x86-Host unter `Program Files (x86)\dotnet`. Der passende x86
Desktop Runtime muss vorhanden sein. Ein expliziter Host hat Vorrang:

```powershell
.\.artifacts\TextForms.Runner\TextForms.Runner.exe --dotnet "C:\Program Files (x86)\dotnet\dotnet.exe" "C:\Tools\Altprogramm.exe"
```

Klassische UI-Ressourcen werden direkt im `ResourceReader` gezielt aus ihren
NRBF-Daten gelesen. Unterstützt sind Bitmap, Icon, Font, Point/Size/Rectangle
(einschließlich der F-Varianten), Padding sowie bekannte Enums aus
`System.Drawing` und `System.Windows.Forms`. Damit funktionieren sowohl
`GetObject` als auch Ressourcen-Aufzählung und
`ComponentResourceManager.ApplyResources`. Dazu wird `System.Formats.Nrbf`
verwendet; allgemeine BinaryFormatter-Deserialisierung wird nicht eingeschaltet.
Andere serialisierte Anwendungstypen werden von diesem Fallback nicht
rekonstruiert. Die Regressionstests prüfen auch, dass ein nicht unterstütztes
Objekt bei abgeschaltetem BinaryFormatter abgewiesen bleibt. Sie enthalten dafür
echte .NET-Framework-Ressourcendateien;
`samples/PlainWinForms/CreateLegacyResources.ps1` kann sie mit Windows PowerShell
neu erzeugen. Der klassische Ressourcenpfad wird unter .NET 8 und der aktuellen
installierten Desktop-Runtime getestet.

Zusätzlich zum Testsample wurde das externe Artefakt „Advanced Calculator“
(`Calculator.exe`, Version 1.0.0.0, 32-Bit-CLR-4-Assembly) unverändert gestartet.
Seine eingebetteten Bilder und Icons werden geladen. Mit Skript-Mausklicks wurde
`7 + 5 = 12` in der Terminalanzeige geprüft und die Anwendung mit Alt+F4 beendet.
Die rechts ausgerichteten TextBox-Anzeigen verwenden jetzt auch im Terminal die
angegebene Ausrichtung. Das individuelle Layout enthält weiterhin überlappende
Controls; der Test ist keine Zusage einer pixelgleichen Darstellung.

Die externe `OMF_Editor.exe` wurde ebenfalls unverändert gestartet. Der Test
prüft den Formularaufbau über `ApplyResources`, die Terminaldarstellung mit
Menüs und Eingabefeldern und das Schließen per Alt+F4. Das Laden, Bearbeiten und
Speichern einer OMF-Datei sowie die native `converter.dll` wurden nicht geprüft.

## Ablauf und Grenzen

Der Runner startet `dotnet exec` mit der Runtime-Konfiguration der modernen
Zielanwendung, beziehungsweise seiner eigenen im klassischen Kompatibilitätsmodus.
`DOTNET_STARTUP_HOOKS` lädt TextForms vor dem ursprünglichen `Main`. Der Hook
normalisiert das Terminal-Layout und startet eine Sitzung, bevor die Anwendung
Controls erzeugt. `Application.Run` wird zur Sitzung umgeleitet. Bereits
vorhandene Startup-Hooks bleiben erhalten.

- Moderne Zielanwendungen benötigen .NET 8 oder neuer, entweder als
  frameworkabhängiger Build mit Runtime-Konfiguration oder als unterstütztes
  Single-file-Bundle. Der klassische Modus verwendet die neueste
  installierte passende Desktop-Runtime ab .NET 8.
- Native EXEs, gemischtes C++/CLI, Native AOT und ungebündelte self-contained
  Deployments werden nicht unterstützt. Für self-contained Single-file-Bundles
  gilt der oben beschriebene Start über den Cache und eine installierte Runtime.
- Es gelten die bestehenden TextForms-Control-Grenzen. OwnerDraw, ActiveX,
  WebViews, direkte HWND-/Win32-Zugriffe und beliebige Fremd-Controls werden nicht
  automatisch in eine TUI übersetzt.
- WPF-Oberflächen (`System.Windows.Application`, XAML, DevExpress-XPF) werden
  nicht gerendert. Bei der untersuchten PDQ-Inventory-Installation ist
  `PDQInventory.exe` der Kommandozeilen-Einstieg und `PDQInventoryConsole.exe`
  die grafische WPF-Anwendung. Deren Start führt über
  `ProductApplication.Initialize<App>` und `BaseApplication : System.Windows.Application`.
  Der zuvor gemeldete Aufruf von `AppDomainSetup.ShadowCopyFiles` liegt in
  `AdminArsenal.dll`; ein Adapter für diese Framework-Eigenschaft würde allein
  noch keine Terminaldarstellung dieser WPF-Oberfläche ermöglichen. Die
  PDQ-Kommandozeile ist unabhängig vom WinForms-Runner direkt nutzbar.
- Der erste Runner unterstützt einen UI-Thread. Eigene weitere UI-Threads und
  gemischter GUI-/TUI-Betrieb sind nicht abgedeckt.
- Der Prozess wird durch `dotnet` gehostet. EXE-Manifest, Prozesspfad, native
  DLL-Suchpfade und Selbstneustarts sind nicht identisch zum direkten EXE-Start.
- Ein laufendes fremdes Fenster wird nicht übernommen; die Anwendung muss mit
  dem Runner neu gestartet werden.

## Reproduzierbare Eingaben

Für Smoke-Tests steht `--input-script` zur Verfügung. Es ersetzt den realen
Terminalkanal durch `ScriptedTerminal` und benötigt deshalb keine interaktive
Konsole. Beispiel `input.json`:

```json
[
  { "text": "Ada" },
  { "key": "Tab" },
  { "key": "Enter" },
  { "key": "Escape" }
]
```

Ein Schritt kann alternativ einen Mausklick in nullbasierten Terminal-Zellkoordinaten
enthalten, etwa `{ "click": { "x": 39, "y": 16 } }`. Pro Schritt ist genau eine
der Angaben `text`, `key` oder `click` erlaubt.

```powershell
dotnet build samples/PlainWinForms
.\.artifacts\TextForms.Runner\TextForms.Runner.exe --input-script input.json --capture output.vt samples/PlainWinForms/bin/Debug/net48/PlainWinForms.exe
```

`--capture` schreibt bei Skripteingaben die ausgegebenen VT-Sequenzen, bei einem
echten Terminal den letzten virtuellen Bildschirm. Das Testsample beendet sich
absichtlich mit Exitcode 17. Die Anwendung selbst hat keine TextForms-Referenz.

```powershell
dotnet test tests/TextForms.Runner.Tests -c Release
```

Die Runner-Tests bauen die drei Testziele selbst. Zum Bauen aller Testziele wird
das .NET-10-SDK benötigt; die .NET-Framework-Referenzassemblies kommen aus NuGet.
Ein interaktiver Test mit einer konkreten Fremdanwendung über SSH bleibt eine
zusätzliche Prüfung neben diesen automatisierten Prozess-Tests.

Der veröffentlichte Runner wurde außerdem mit der klassischen 4.8-Test-EXE in
einer lokalen PTY bedient: Text eingeben, mit Tab zum Button wechseln, Enter
für den Eventhandler und Escape zum Schließen. Das Ergebnis war `Hello, Ada!`
ohne native Formular-Handles. Für diese PTY wurde `TERM=xterm-256color` gesetzt;
der Tool-Standard `TERM=dumb` wird vom Terminalbackend erwartungsgemäß abgewiesen.
