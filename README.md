# GPBikes Stats Viewer

A small offline page to browse and compare your personal best laps in [GP Bikes](https://www.gp-bikes.com/).

GP Bikes stores your best lap for every track and bike in `records.ini`. This page reads that file and lets you:

- **Track view**: pick a track and see the best lap in each category, sorted by time with the gap to the fastest, plus the full list of bikes you have ridden there.
- **Compare bikes**: pick two bikes and see every track where you have a lap with both, the gap on each one, how many tracks each bike wins and the average difference.
- **Telemetry** (the opening view): pick a track, then laps A and B from that track's sessions. Speed and time delta stay on top; the other charts sit in tabs (riding; rider and chassis; engine and electronics, with rpm, clutch, the ECU settings of each lap and how long each aid acted; tyres and fuel) that only show what the laps have data for. Lap B can be set to "No comparison" to study one lap alone, and "Also show" draws the five fastest laps or the rest of lap A's session in grey behind A and B. An ideal lap picked for comparison is drawn in purple. Load the CSV files recorded by GP Bikes' built-in telemetry plugin and overlay two laps: speed, time delta, throttle, front brake, gear and lateral G along the track, a track map coloured by where each lap gains time, a track map drawn over the track itself (the game's centre line from gpbstats, or the average of the fastest laps) with five views (line: each lap's line on the track, red where both tyres are off the track and kerbs, as in MotoGP's track limits rule; time delta, braking points with a zone-by-zone table, speed for lap A, lap B or A vs B, and gear-change points for each lap), a sector table with two ideal laps per bike: best sectors, and best ~100 m slices, a corner table for laps A and B (brake point, entry speed, peak pressure, stoppie, minimum speed and gear, exit speed and time through each corner of lap A, with what B gains or loses in each and the three corners where A loses most), and a crash report: every crash with what the bike was doing half a second before it and its peaks over the last 3 seconds, highlighted where they stand out from the clean laps at the same place.

Bikes are grouped into categories from their folder name (MotoGP, Classic MotoGP, Moto2, WorldSBK, stock superbikes, supersport and middleweight, minibikes). You can reassign any bike from the page; the choice is kept in your browser.

## Usage

### Automatic (Windows)

Double-click **`Open records.bat`**. It runs `update_records.ps1`, which:

1. Finds `records.ini` under `Documents\PiBoSo\GP Bikes\profiles` (the most recently played profile if there are several).
2. Writes the records to `records_data.js` next to the page.
3. Opens `index.html` in your default browser with the fresh data.

Tip: right-click the `.bat` file and choose *Send to > Desktop (create shortcut)*.

### Manual

Open `index.html` and use **Load records.ini** to pick the file from your profile folder.

## Telemetry

The best source is the bundled **gpbstats** plugin (download it from [Releases](https://github.com/jgargal98/GPBikes-Stats-Viewer/releases/latest); see [plugin/README.md](plugin/README.md)): it records official lap and split times from the game alongside 50 Hz telemetry, and the launcher picks its sessions up from `Documents\PiBoSo\GP Bikes\gpbstats\`. Runs it recorded are not loaded a second time from the built-in plugin's files.

GP Bikes ships a telemetry plugin (`plugins\telemetry64.dlo`) that records every session to `Documents\PiBoSo\GP Bikes\logdata.csv` in PiBoSo CSV format. Out of the box it samples at 10 Hz and overwrites the same file each session.

To keep every session and get finer data, copy [`config/telemetry.ini`](config/telemetry.ini) into the game's `plugins` folder. It sets:

| Key | Value | Effect |
| --- | --- | --- |
| `sample_rate` | `25` | Samples per second (default 10). |
| `unique_filename` | `1` | One dated file per session instead of overwriting `logdata.csv`. |
| `disable` | `0` | Set to `1` to turn the plugin off. |

`Open records.bat` loads the six most recent sessions automatically. Any other file can be added with **Add telemetry CSV** or by dropping it on the page.

Click the map to enlarge it; there, the mouse wheel zooms in and out around the pointer, dragging moves the map, and a double click fits the whole map again.

To look at part of a lap, drag across any chart, pick a sector button, or pick a corner. The charts, the distance axis and the map follow that stretch, and the delta restarts at zero so it shows the time gained or lost inside it. Double-click a chart or press *Full lap* to go back.

How the comparison works:

- Laps are split at the finish-line markers stored in the file.
- Both laps are resampled every 2 m of track distance, so laps from different bikes line up on the same corners.
- Sectors are equal-length slices of the track. Each bike gets its own ideal lap from its best time in each sector; purple marks the best of any bike, green the best of that bike.
- Each bike's ideal lap can be picked as lap A or B: it is stitched together from that bike's best sectors, so you can see exactly where a real lap loses time against it.
- The game's on-track clock, which both plugins stamp samples with, is a 32-bit float that adds 2 ms physics steps: from 256 s on track it runs 0.71% fast and from 1024 s 2.34% slow. The viewer undoes that rounding exactly for both plugins' files; gpbstats sessions are also pinned to the official split and lap times.
- Laps where, in some quarter of the lap, the bike covered clearly less distance than the track (the track was cut) are tagged *short*; their affected sectors are underlined and kept out of bests.
- Every lap counts. A sector where the track position leaps ahead faster than the bike can move (the rider left the track and rejoined further on) is shown as *cut* and left out of the bests.

## Files

| File | Purpose |
| --- | --- |
| `index.html` | The page. Self-contained: no build step, no server. |
| `update_records.ps1` | Converts `records.ini` and the latest telemetry files into `records_data.js` and `telemetry_data.js`, then opens the page. |
| `config/telemetry.ini` | Suggested settings for the game's telemetry plugin. |
| `Open records.bat` | Double-click launcher for the script. |
| `records_data.js`, `telemetry_data.js` | Generated locally, ignored by Git. |
| `app/` | The desktop rewrite: .NET solution (`GpbStats.slnx`), see [app/README.md](app/README.md). |
| `web/` | The desktop app's Angular interface, embedded in its executable. |
| `reference/` | Real sessions and this page's results for them, the reference for the desktop rewrite. |
| `docs/` | The desktop rewrite plan and its decision records. |

## Limitations

- `records.ini` only stores the total lap time; sector times come from telemetry files.
- Lean angle is not part of the telemetry file, so it cannot be shown.
- The telemetry file does not record track-limit or invalid-lap flags; *cut* sectors are inferred from the position data.
- Category detection is name based; bikes with unusual folder names fall into *Other* until you reassign them.

## Desktop rewrite

The page is being rewritten as a Windows desktop app (WPF, WebView2, Angular). The plan, phases and code rules are in [docs/rewrite.md](docs/rewrite.md); the decisions behind it in [docs/adr](docs/adr/README.md).

To use it, download `GpbStats.exe` from the [latest release](https://github.com/jgargal98/GPBikes-Stats-Viewer/releases/latest) and run it from any folder: it installs nothing and finds the gpbstats sessions and `records.ini` on its own (see [app/README.md](app/README.md)).
