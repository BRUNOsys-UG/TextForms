# TextForms Runner

[English](README.md)

TextForms Runner startet Windows-Forms-Anwendungen unter Windows im Terminal.
Jede Anwendung läuft in einem neuen Prozess. Quellcode und Originaldateien
bleiben unverändert.

## Bauen und starten

Zum Bauen benötigen Sie das .NET SDK ab Version 8. Zum Ausführen brauchen Sie
eine passende .NET Desktop Runtime und einen `dotnet`-Host im `PATH`.

Führen Sie `dotnet publish` im Stammverzeichnis des TextForms-Repositorys aus.
Wählen Sie anschließend den Startbefehl für Ihre Anwendung und ersetzen Sie den
Beispielpfad durch den tatsächlichen Pfad.

```powershell
dotnet publish src/TextForms.Runner -c Release --self-contained false -o .\out\runner

.\out\runner\TextForms.Runner.exe "C:\Apps\MyApp.exe"
.\out\runner\TextForms.Runner.exe "C:\Apps\MyApp.dll" -- "erstes Argument"
```

Geben Sie das vollständige Ausgabeverzeichnis des Runners weiter. Die Anwendung
bleibt mit ihren Abhängigkeiten und Ressourcen im ursprünglichen Verzeichnis.

## Befehlszeile

```text
TextForms.Runner [Optionen] <Anwendung.exe|Anwendung.dll> [--] [Anwendungsargumente]
```

Die Optionen des Runners stehen vor dem Anwendungspfad. Das optionale `--`
trennt den Pfad von den Argumenten für die Anwendung. Der Runner behält das
Arbeitsverzeichnis des Aufrufers bei und gibt den Exitcode der Anwendung zurück.

| Option | Wirkung |
| --- | --- |
| `--help` | Zeigt die Hilfe an und beendet den Runner. |
| `--dotnet <Pfad>` | Wählt eine bestimmte `dotnet.exe` als Host aus. |
| `--input-script <Pfad>` | Liest Eingaben aus einer JSON-Datei ohne interaktives Terminal. |
| `--capture <Pfad>` | Speichert beim Beenden den letzten Bildschirminhalt oder bei Skripteingaben die VT-Ausgabesequenzen. |

Bei einer verwalteten EXE mit dem Merkmal `Requires32Bit` wählt der Runner unter
64-Bit-Windows automatisch den x86-Host. Dafür muss die passende x86 Desktop
Runtime installiert sein. Ein mit `--dotnet` angegebener Pfad hat Vorrang.

### Eingaben per Skript

`--input-script` liest ein JSON-Array. Jeder Schritt enthält genau eine der
Angaben `text`, `key` oder `click`. Die Koordinaten eines Klicks zählen die
Terminalzellen von der linken oberen Ecke aus und beginnen bei null.

```json
[
  { "text": "Example" },
  { "key": "Tab" },
  { "click": { "x": 12, "y": 4 } }
]
```

## Kompatibilität

Der Runner startet die Anwendung mit `dotnet exec`. Ein .NET-Startup-Hook lädt
TextForms vor `Main` und leitet `Application.Run` an eine Terminalsitzung weiter.
Vorhandene Startup-Hooks bleiben erhalten. Die Anwendung muss Startup-Hooks
zulassen.

### .NET ab Version 8

Bei einer frameworkabhängigen Anwendung können Sie die verwaltete DLL oder die
zugehörige Apphost-EXE angeben. Der Runner lädt die DLL neben der Apphost-EXE
und verwendet die `.runtimeconfig.json` der Anwendung.

Unterstützte Single-File-EXEs einschließlich eigenständiger Bundles entpackt der
Runner nach `%LOCALAPPDATA%\TextForms\Runner\Bundles`. Er verwendet eine
installierte Desktop Runtime. Das Basisverzeichnis der Anwendung verweist auf
die Kopie im Cache. Begleitdateien außerhalb des Bundles bleiben neben der
Original-EXE. Anwendungen, die diese Dateien oder den ursprünglichen EXE-Pfad
voraussetzen, können Anpassungen erfordern.

### .NET Framework

Verwaltete EXEs ohne `.runtimeconfig.json` laufen unter modernem .NET mit der
Laufzeitkonfiguration des Runners. Funktionen von CLR 4 wie Remoting, zusätzliche
AppDomains, die Suche im GAC und Binding Redirects stehen unter Umständen nicht
zur Verfügung.

Der Runner kann Aufrufe des alten `Mutex`-Konstruktors mit `MutexSecurity` sowie
Verweise auf `ProtectedMemory` und `MemoryProtectionScope` anpassen. Er ändert
dazu ausschließlich eine Kopie der Startassembly im Cache unter
`%LOCALAPPDATA%\TextForms\Runner\LegacyApis`. Der Pfad der geladenen Assembly
ändert sich. Das kann Integritätsprüfungen beeinflussen. Das Basisverzeichnis,
die Suche nach privaten Assemblys und der Pfad zur `.exe.config` beziehen sich
weiterhin auf das ursprüngliche Verzeichnis.

Der Runner liest gängige ältere WinForms-Ressourcen wie Bitmaps, Symbole,
Schriftarten und Layoutwerte. Die allgemeine Deserialisierung mit
`BinaryFormatter` bleibt deaktiviert.

## Einschränkungen

- Der Runner unterstützt einen UI-Thread. Er kann bereits geöffnete Fenster
  nicht übernehmen.
- WPF, native EXEs, Native AOT, gemischtes C++/CLI und eigenständige
  Bereitstellungen ohne Single-File-Bundle werden nicht unterstützt.
- Selbst gezeichnete Inhalte, ActiveX, eingebettete Browser und Steuerelemente,
  die native Fensterhandles benötigen, können fehlerhaft erscheinen oder ausfallen.
- Der Start über `dotnet` kann den Prozesspfad, die Suche nach nativen DLLs
  und den Neustart der Anwendung beeinflussen.
