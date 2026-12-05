# GPBikes Stats Viewer

A Windows app to analyse your laps and personal bests in [GP Bikes](https://www.gp-bikes.com/),
with **gpbstats**, a plugin for the game that records official lap and split times alongside
the telemetry.

## Install

From the [latest release](https://github.com/jgargal98/GPBikes-Stats-Viewer/releases/latest):

1. **The plugin**: download `gpbstats.zip` and copy the contents of its `plugins` folder into the
   `plugins` folder of the GP Bikes installation ([plugin/README.md](plugin/README.md)).
2. **The app**: download `GpbStats.exe` and run it from any folder, for example
   `GP Bikes\gpbstats-app`. It is a single file and installs nothing; to update it, replace
   the file. Windows SmartScreen may warn the first time, as it is not signed: *More info* →
   *Run anyway*.

Ride a few laps and open the app. It finds the plugin's sessions and the game's `records.ini`
on its own and follows them while it is open; where they are and how to change it is in
[app/README.md](app/README.md).

## What it shows

- **Telemetry** (the opening view, on the track of your last session): pick laps A and B,
  grouped by session and by each exit from the pits with its conditions and setup, or a
  bike's ideal lap. Filter the laps by setup, swap A and B, and draw the five fastest laps or
  the rest of A's session in grey behind them.
  - Speed, time delta (B − A) and speed delta (A − B) on top; the other charts in tabs:
    riding (the rider's throttle, brakes, gear), rider and chassis, engine and electronics
    (rpm, clutch, the throttle traction control and anti-wheelie take, rear wheel slip, and
    each lap's ECU settings and how long each aid acted), tyres and fuel.
  - The cursor and zoom are shared by every chart and the map. Drag across a chart, pick a
    sector, a corner or a braking zone to zoom; the horizontal wheel slides a zoomed stretch;
    double-click shows the whole lap. Inside a zoom the time delta restarts at zero.
  - A track map with five views: delta, each lap's line (red where both tyres are off the
    track and kerbs, MotoGP's track limits rule), braking points with a zone table, speed,
    and gear changes. Click it to enlarge; there the wheel zooms and dragging pans.
  - **Corners** of lap A: brake point, entry speed, peak pressure, stoppie, slowest point and
    gear, exit speed and time for A and B, what B gains or loses in each corner and where A
    loses most.
  - **Sectors**: every lap by the game's own sectors, best times in purple (any bike) and
    green (that bike), each bike's two ideal laps (best sectors, best ~100 m slices). Click a
    sector to count it or leave it out of bests, or exclude a whole lap; the app remembers.
  - **Crashes**: what the bike was doing half a second before each crash and its peaks over
    the last 3 seconds, against your laps without a crash at the same place.
- **Sessions**: every recorded session, with its runs and laps; delete the ones you do not
  need (they go to the Recycle Bin).
- **Track**: your best lap in each bike category on a track, from `records.ini`, and every
  bike you have ridden there. Bikes are put in categories by their name; change any of them
  under *Bike categories*.
- **Compare bikes**: two bikes on every track where you have a lap with both, with the gap on
  each, how many tracks each wins and the average difference.

Theme (system, light or dark) and text size are in the menu at the top right.

## How it measures

- Laps are pinned to the official lap and split times the plugin records, and the game's
  on-track clock, a 32-bit float that drifts as a session goes on, is corrected exactly.
- Laps are resampled every 2 m of track, so laps from different bikes line up corner by corner.
- A lap where, in some quarter, the bike covered clearly less distance than the track is
  *short* (the track was cut); a sector where the track position leaps ahead is *cut* and not
  timed. Sectors with a cut or more than a few metres off track do not count for bests or
  ideal laps, and a lap that went off cannot be the best lap, unless you count it by hand.

## Repository

| Folder | What it is |
|---|---|
| `app/` | The desktop app: .NET solution (`GpbStats.slnx`), see [app/README.md](app/README.md) |
| `web/` | The app's Angular interface, embedded in its executable |
| `plugin/` | The gpbstats plugin (C), see [plugin/README.md](plugin/README.md) |
| `config/gpbstats.ini` | The plugin's sample settings |
| `reference/` | Real sessions and the results the app is tested against |
| `docs/` | The plan of the desktop rewrite and its decision records |

The app replaced an earlier web page (`index.html`); the rewrite is described in
[docs/rewrite.md](docs/rewrite.md) and its decisions in [docs/adr](docs/adr/README.md).
