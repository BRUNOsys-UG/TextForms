# TextForms Runner

[Deutsch](README.de.md)

TextForms Runner launches a Windows Forms application in a terminal on Windows.
It starts a new process and leaves the application's source code and original
files unchanged.

## Build and run

Install the .NET 8 SDK or later to build the runner. To run it, you need a
compatible .NET Desktop Runtime and a `dotnet` host on `PATH`.

From the TextForms repository root, publish the runner and choose the command
that matches your application. Replace the example path with your own.

```powershell
dotnet publish src/TextForms.Runner -c Release --self-contained false -o .\out\runner

.\out\runner\TextForms.Runner.exe "C:\Apps\MyApp.exe"
.\out\runner\TextForms.Runner.exe "C:\Apps\MyApp.dll" -- "first argument"
```

Keep the entire publish directory together. Leave the application with its own
dependencies and resources in its original directory.

## Command line

```text
TextForms.Runner [options] <application.exe|application.dll> [--] [application arguments]
```

Place runner options before the application path. The optional `--` separates
the path from the arguments passed to the application. The runner preserves the
caller's working directory and returns the application's exit code.

| Option | Effect |
| --- | --- |
| `--help` | Show usage and exit. |
| `--dotnet <path>` | Select a specific `dotnet.exe` host. |
| `--input-script <path>` | Read input from a JSON file without an interactive terminal. |
| `--capture <path>` | Save the final screen on exit, or the VT output stream when using a script. |

For a managed EXE marked `Requires32Bit`, the runner automatically selects the
x86 host on 64-bit Windows. Install the matching x86 Desktop Runtime.
An explicit `--dotnet` path takes precedence.

### Scripted input

`--input-script` reads a JSON array. Each step specifies exactly one of `text`,
`key` or `click`. Click coordinates count terminal cells from the top left,
starting at zero.

```json
[
  { "text": "Example" },
  { "key": "Tab" },
  { "click": { "x": 12, "y": 4 } }
]
```

## Application compatibility

The runner uses `dotnet exec` and a .NET startup hook to load TextForms before
`Main`. The hook redirects `Application.Run` to a terminal session. Existing
startup hooks are preserved. Applications must allow startup hooks.

### .NET 8 and later

For a framework-dependent application, pass the managed DLL or its apphost EXE.
The runner loads the DLL alongside the apphost and uses the application's
`.runtimeconfig.json`.

For supported single-file EXEs, including self-contained bundles, the runner
extracts the application to `%LOCALAPPDATA%\TextForms\Runner\Bundles` and uses
an installed Desktop Runtime. The application base directory points to the
cached copy. Files next to the original EXE that are outside the bundle stay
in place. Applications that rely on those files or on the original EXE path
may need adjustments.

### .NET Framework

A managed EXE without a `.runtimeconfig.json` runs on modern .NET using the
runner's runtime configuration. CLR 4 features such as remoting, additional
application domains, GAC lookup and binding redirects may be unavailable.

The runner can adapt specific calls to the legacy `Mutex` constructor with
`MutexSecurity` and references to `ProtectedMemory` and `MemoryProtectionScope`.
It changes only a cached copy of the entry assembly under
`%LOCALAPPDATA%\TextForms\Runner\LegacyApis`. The loaded assembly path changes,
which can affect integrity checks. The application base directory, private
assembly lookup and `.exe.config` path still refer to the original directory.

The resource reader supports common legacy WinForms resources such as bitmaps,
icons, fonts and layout values. It does not enable general `BinaryFormatter`
deserialization.

## Limitations

- The runner supports one UI thread. It cannot attach to a running window.
- WPF, native executables, Native AOT, mixed-mode C++/CLI and unpackaged
  self-contained deployments are unsupported.
- Custom drawing, ActiveX, embedded browsers and controls that depend on native
  window handles may render incorrectly or fail to work.
- Hosting the application through `dotnet` can affect the process path, native
  DLL lookup and application restarts.
