# GPBikes Stats desktop app

A Windows app (WPF + WebView2) that lists and analyses the sessions recorded by the
gpbstats plugin. Plan and rules: [docs/rewrite.md](../docs/rewrite.md).

| Project | What it is |
|---|---|
| `src/GpbStats.Core` | Domain and calculations: reading sessions and records, laps, sectors, resampling. No disk or UI. |
| `src/GpbStats.Infrastructure` | The sessions folder: listing, deleting to the Recycle Bin, watching for changes. |
| `src/GpbStats.Api` | The internal API the interface calls, independent of WebView2 so it is tested anywhere. |
| `src/GpbStats.Desktop` | The window: serves the embedded interface and the API to WebView2. Windows only. |
| `tests/*` | xUnit tests; `GpbStats.Core.Tests` checks the core against [reference/](../reference/README.md). |

## Build

Needs the .NET 10 SDK and Node.js 22 or later. The interface is built first, because the
executable embeds it:

```
cd web && npm ci && npm run build && cd ..
cd app
dotnet build
dotnet test
dotnet publish src/GpbStats.Desktop -c Release -o ../publish   # publish/GpbStats.exe
```

The executable is self-contained: the PC running it needs nothing installed beyond the
WebView2 runtime that comes with Windows 10 and 11. Both build on Linux too; the executable
only runs on Windows.

## Settings

Optional, in `%LOCALAPPDATA%\GpbStats\settings.json`:

```json
{ "Sessions": { "Path": "D:\\somewhere\\gpbstats" } }
```

Without it, sessions are read from the plugin's default folder,
`Documents\PiBoSo\GP Bikes\gpbstats`.
