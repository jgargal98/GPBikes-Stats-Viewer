# gpbstats plugin

A GP Bikes plugin that records what the built-in telemetry plugin cannot:
official lap and split times straight from the game.

Work in progress, built in small phases:

- **1a:** official lap times, invalid flag, splits, event and session info.
- **1b:** telemetry at 50 Hz stamped with the game's real on-track time.
- **1c:** speed trap readings with where they happened, and the riders in the event.
- **1d:** more telemetry channels and events (crash, pit limiter, ECU setting changes).
- **2 (current):** the track centre line.

## Install

Copy `gpbstats64.dlo` into the `plugins` folder of the GP Bikes installation.
It runs alongside `telemetry64.dlo`.

## Output

Written to `Documents\PiBoSo\GP Bikes\gpbstats\`:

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
  `ECU` (bit 1 TC active, bit 2 engine braking active, bit 3 anti-wheeling active), `Crashed`, `PitLim`.
- `gpbstats.log`: load/unload messages and any mismatch between the game's data
  structures and the ones the plugin expects.

## Build

Requires clang, lld-link and llvm-dlltool (LLVM 15 or later). No Windows SDK is needed:
the DLL is freestanding and only imports kernel32.

```sh
plugin/build.sh
```

## Credits

Structure layouts from the GP Bikes plugin SDK by PiBoSo, as transcribed in
[mxbmrp3](https://github.com/thomas4f/mxbmrp3) (MIT License).
