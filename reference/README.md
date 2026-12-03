# Reference results

The desktop app that replaces the web viewer has to give the same answers. This folder
holds real sessions and what the current web viewer (`index.html`) computes from them, so
the new code is tested against it.

## Contents

- `fixtures/`: input, as GP Bikes and the plugins write it.
  - `gpbstats/`: gpbstats sessions (`.jsonl` + `.csv`, gzipped) chosen to cover the cases
    the reader must handle:

    | Session | Track | Why it is here |
    |---|---|---|
    | 2026-12-02_12-42-34 | Sentul | Events only, no CSV: skipped |
    | 2026-12-02_13-03-36 | ADR Motor Speedway | Plugin 0.2: early format, fewer columns, two runs |
    | 2026-12-02_13-51-24 | ADR Motor Speedway | Plugin 0.4: no samples at all |
    | 2026-12-02_13-52-31 | Bremenring | Two runs, crashes, sectors ruled out |
    | 2026-12-02_15-24-28 | Estoril | Out-lap only: a session with no timed lap |
    | 2026-12-02_16-36-43 | Monza | Plugin 1.0: two runs with a return to the pits, crashes |
    | 2026-12-02_18-07-42 | Monza | Plugin 1.0: best Monza lap, crashes |
    | 2026-12-02_19-48-32 | Monza | Plugin 1.1: brake lever inputs |

  - `builtin/`: CSVs from GP Bikes' built-in telemetry plugin (laps from beacon markers):
    a full session at Jakabaring and a short one at Cheste with no complete lap.
  - `records.ini`: the game's personal bests, in its own encoding (Windows-1252).
- `expected/`: output of the web viewer for those fixtures.

  | File | What it holds |
  |---|---|
  | `records.json` | `records.ini` rows: track, bike, time (s), date (Unix) |
  | `sessions.json` | One entry per run: track, bike, dates, sample rate, and every lap with its time, start and end on the session clock, splits, crashes, speed trap and ECU settings |
  | `venues.json` | Per track: length, sector boundaries, and per lap its sector times, the sectors that cannot set a best and whether the lap counts |
  | `ideals.json` | Both ideal laps per track and bike (best sectors, best ~100 m slices) with the lap behind each part |
  | `resampled.json.gz` | Every lap resampled every 2 m of track: time from the lap start and speed |

- `tools/export_reference.py`: rebuilds `expected/` from `index.html`.

## Rebuilding

```
pip install playwright
python reference/tools/export_reference.py
```

It needs Chrome (or `playwright install chromium`). CI runs it with `--check`, which
compares a fresh export with the committed files and fails when they differ: a change to
`index.html` that changes results must come with the new expected files.

## Comparing

Times are seconds as doubles; compare with a tolerance of 1e-6 s. Resampled time is
rounded to 0.1 ms and speed to 0.01 km/h. Sector times that cannot be measured (a cut
sector) are `null`.

## Known questionable results

The reference records what the web does today, including what may be wrong. These are
checked when the code that produces them is ported, and the expected files are updated
only from a fixed `index.html`:

- **Monza: no lap counts for the best lap.** Every Monza lap has at least one sector
  ruled off track, even the game's valid 1:47.609. Both wheels on surface 7 count as off
  track, because only the two most common surfaces (asphalt 1 and kerb 9) count as track.
  Surface 7 may be a second kind of kerb.
