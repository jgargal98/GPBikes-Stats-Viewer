# Reference results

The desktop app that replaces the web viewer has to give the same answers. This folder
holds real sessions and what the current web viewer (`index.html`) computes from them, so
the new code is tested against it.

## Contents

- `fixtures/`: input, as GP Bikes and the plugin write it.
  - `gpbstats/`: gpbstats 1.0 and 1.1 sessions (`.jsonl` + `.csv`, gzipped), the formats
    the app reads ([ADR 0008](../docs/adr/0008-ignore-brake-lever-columns.md)):

    | Session | Track | Plugin | Why it is here |
    |---|---|---|---|
    | 2026-12-02_16-36-43 | Monza | 1.0 | Two runs with a return to the pits, crashes |
    | 2026-12-02_18-07-42 | Monza | 1.0 | Best Monza lap, crashes |
    | 2026-12-02_19-48-32 | Monza | 1.1 | Latest format: two extra columns the app ignores |
    | 2026-12-03_12-11-17 | Misano | 1.1 | Second run after the pits whose only lap is untimed |
    | 2026-12-03_12-43-07 | Aspar | 1.1 | A run with no timed lap |
    | 2026-12-03_13-01-38 | ADR | 1.1 | An event with no run at all |
    | 2026-12-03_22-54-01 | Motegi | 1.1 | Seven laps with crashes, a third track |

  - `records.ini`: the game's personal bests, in its own encoding (Windows-1252).
- `expected/`: output of the web viewer for those fixtures.

  | File | What it holds |
  |---|---|
  | `records.json` | `records.ini` rows: track, bike, time (s), date (Unix) |
  | `sessions.json` | One entry per run: track, bike, dates, sample rate, and every lap with its time, start and end on the session clock, splits, crashes, speed trap and ECU settings |
  | `venues.json` | Per track: length, sector boundaries, and per lap its sector times, the sectors that cannot set a best, whether the lap counts and its off-track distance |
  | `ideals.json` | Both ideal laps per track and bike (best sectors, best ~100 m slices) with the lap behind each part and the stitched lap's time |
  | `corners.json` | Per track: the corners of every lap, and how every lap rides the corners of the fastest one |
  | `crashes.json` | Every crash: snapshot, peaks, the laps without a crash there and the values that stand out |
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

## Who checks what

- `app/tests/GpbStats.Core.Tests` (CI workflow `app`) checks `records.json`, `sessions.json`,
  `venues.json` (length, sector boundaries, sector times, the sectors that cannot set a
  best and whether a lap counts) and `resampled.json.gz`.
- The same tests check `ideals.json` (both ideal laps of each bike, the lap behind each
  part and the stitched lap), `corners.json` (corners of every lap and how each lap rides
  the fastest lap's corners) and `crashes.json` (snapshot, laps without a crash there and
  the values that stand out), plus the off-track distance of every lap in `venues.json`.

## Comparing

Times are seconds as doubles; compare with a tolerance of 1e-6 s. Resampled time is
rounded to 0.1 ms and speed to 0.01 km/h. Sector times that cannot be measured (a cut
sector) are `null`.

## Known questionable results

The reference records what the web does today, including what may be wrong. These are
checked when the code that produces them is ported, and the expected files are updated
only from a fixed `index.html`.

### Fixed

- **Off track depended on the other sessions loaded.** The surfaces that counted as track
  were the two most common ones, so with every Monza session loaded both wheels on surface
  7, a second kind of kerb at the track's edge, counted as off track and no Monza lap could
  set a best, not even the game's valid 1:47.609. Now any other surface ridden at least
  0.25% of the time and no more than 0.5 m further from the centre line than the main kerbs
  counts as kerb too (Monza's 7, Motegi's 9); grass and painted run-off (4, 5, 6) lie
  further out or are ridden only now and then.
