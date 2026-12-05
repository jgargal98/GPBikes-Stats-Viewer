# gpbstats plugin

A GP Bikes plugin that records what the built-in telemetry plugin cannot:
official lap and split times straight from the game.

What it records, per event (track and bike loaded):

- official lap and split times, the invalid flag and best-lap marks;
- telemetry at 50 Hz (configurable) stamped with the game's on-track clock;
- speed trap readings, crashes, pit limiter use and ECU setting changes;
- the track centre line.

## Install

1. Download `gpbstats.zip` from the [latest release](https://github.com/jgargal98/GPBikes-Stats-Viewer/releases/latest).
2. Copy the contents of its `plugins` folder (`gpbstats64.dlo` and `gpbstats.ini`) into the
   `plugins` folder of the GP Bikes installation. It runs alongside `telemetry64.dlo`.

## Settings

`gpbstats.ini`, next to the DLL. Every key is optional; without the file the defaults apply.

| Key | Default | Meaning |
|-----|---------|---------|
| `enabled` | `1` | `0` loads the plugin but records nothing |
| `sample_rate` | `50` | Telemetry samples per second: 100, 50, 20 or 10 (other values round down) |
| `keep_sessions` | `0` | Sessions to keep; older ones are deleted when the game starts. `0` keeps all |
| `output_folder` | empty | Where to write sessions; empty means `Documents\PiBoSo\GP Bikes\gpbstats`. Use a full path whose parent exists |

The desktop app reads `output_folder` from `plugins\gpbstats.ini` when it sits in a folder of its
own inside the GP Bikes folder (for example `GP Bikes\gpbstats-app`); otherwise set the folder
in the app's `settings.json` (see [app/README.md](../app/README.md)).

## Output

Written to the output folder (by default `Documents\PiBoSo\GP Bikes\gpbstats\`):

- `YYYY-MM-DD_hh-mm-ss.jsonl`: one file per event (track and bike loaded), one JSON record per line:
  `event`, `run` (bike goes on track), `split`, `lap` (`timeMs`, `invalid`, `best`), `speed` (speed trap,
  `kmh`, `raceNum`), `entry` (rider and race number), `crash` / `crashEnd`, `pitLimiter` (`on`),
  `ecu` (`map`, `tc`, `eb`, `aw`; written at the start of each run and on every change),
  `track` (`segments`: `[type, length, radius, angle, x, y, height]` per centre line segment; type 0 straight,
  1 curve; radius negative for left curves; angle in degrees from north), `runEnd`, `eventEnd`.
  Split, lap, speed and run-end records carry `run`, `t` (on-track time of the latest telemetry sample)
  and `d` (its distance along the centreline), to line them up with the CSV.
- `YYYY-MM-DD_hh-mm-ss.csv`: telemetry at 50 Hz with the column names and units of the built-in
  plugin (`Time` s, `Distance` m along the centreline, `Speed` km/h, `Throttle` %, brakes in bar,
  `Steer` deg, accelerations in G), plus `Run` and `Lap` (laps completed in the run; 0 = out lap).
  Further columns: `InputThrottle` and `Clutch` (%), `Lean` (roll) and `Pitch` (relative to the ground, deg),
  `PosZ` (height, m), `FrontSusp` / `RearSusp` (% of travel), `FrontWheel` / `RearWheel` (m/s),
  `MatF` / `MatR` (surface under each wheel; 0 = in the air), `CylHeadTemp` / `WaterTemp` (C), `Fuel` (l),
  `TyreFL` ... `TyreRR` (tread temperature left / middle / right, C), `TC` / `EB` / `AW` (ECU levels),
  `ECU` (bit 1 TC active, bit 2 engine braking active, bit 3 anti-wheeling active), `Crashed`, `PitLim`, and from 1.1 `InputFrontBrake` and `InputRearBrake`: how far the rider pulls each brake lever (%), to compare with the `FrontBrake` and `RearBrake` line pressure.
- `gpbstats.log`: settings in use, sessions deleted, and any mismatch between the game's data
  structures and the ones the plugin expects.

## Build

Requires clang, lld-link and llvm-dlltool (LLVM 15 or later). No Windows SDK is needed:
the DLL is freestanding and only imports kernel32.

```sh
plugin/build.sh
```

GitHub Actions builds it on every change to the plugin. Pushing a tag like `v1.2.0` publishes a release with the build attached, and notes made from the commits since the previous release; a release created on GitHub gets the files added instead.

## Credits

Structure layouts from the GP Bikes plugin SDK by PiBoSo, as transcribed in
[mxbmrp3](https://github.com/thomas4f/mxbmrp3) (MIT License).
