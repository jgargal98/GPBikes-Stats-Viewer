# Desktop rewrite

*Complete: every phase below is done and the web viewer was removed in phase 8.*

The web viewer becomes a Windows desktop app: a WPF window with WebView2, the interface
in Angular and the data work in C#. The gpbstats plugin does not change; the app reads
the files it writes. Decisions are recorded in [docs/adr](adr/README.md).

## Input

gpbstats 1.0 and 1.1 sessions, read as one format, and the game's `records.ini`. The
brake lever columns that 1.1 adds are ignored. Older gpbstats files and the built-in
telemetry plugin's CSVs are not read ([ADR 0008](adr/0008-ignore-brake-lever-columns.md)).

## Architecture

- **Core** (`app/src/GpbStats.Core`): the domain and pure calculations (game clock, laps,
  sectors, ideal laps, corners). No disk, WPF or WebView2: data in, results out.
- **Infrastructure** (`app/src/GpbStats.Infrastructure`): reading files, the cache, watching
  the sessions folder, settings. Implements interfaces defined in Core.
- **Api** (`app/src/GpbStats.Api`): the internal API, separate from the window so it is
  tested anywhere. Endpoints only take the request, call the layers below and return the
  result.
- **Desktop** (`app/src/GpbStats.Desktop`): the window, which serves the embedded interface
  and hands API requests to the Api project.
- **Web** (`web/`): Angular with standalone components and signals, by feature
  (`records`, `telemetry/charts`, `telemetry/map`, `telemetry/tables`), plus `core` (API
  client, state) and `shared` (reusable components).

Dependencies point inwards (Desktop → Api → Infrastructure → Core) and are wired with .NET
dependency injection; settings are typed with the Options pattern.

## Phases

Each phase is a branch and a pull request that passes CI, and ends with something that
works.

0. **Reference.** Real sessions and what the web viewer computes from them, in
   [reference/](../reference/README.md). *Done.*
1. **Core in C#.** Reading sessions and records: game clock, laps, sectors, crashes, ECU,
   resampling. Must reproduce the reference. Also each run's conditions from the `run`
   records: session type, weather, air and track temperature, setup name. The session
   type means something different in testing events (only "in progress") and race events
   (practice, qualifying, warm-up, race), so it is read together with the event type in
   the header. *Done: `app/src/GpbStats.Core`.*
2. **App shell.** Window with WebView2, internal API, folder watching; a minimal Angular
   page listing sessions that updates when a new one is recorded. Sessions can be
   deleted from the list (both files together, to the Recycle Bin, after a confirmation). *Done: the window
   serves the interface and the API under `/api` on one origin (ADR 0009).*
3. **Track tab.** Records. *Done: the Track and Compare bikes tabs, with bike categories
   set by hand kept in `choices.json`.*
   Then the appearance: light, dark or Windows' theme and four text sizes, kept in
   `choices.json`; colours come in light/dark pairs and sizes in rem, so later views get
   both for free. *Done.*
4. **Telemetry base.** Track and lap pickers, speed and delta, the chart tabs, cursor,
   zoom, ghost laps. The lap pickers show each run's conditions and setup, and laps can
   be filtered by setup. Only the setup's file name is recorded, so a setup changed and
   saved under the same name looks the same; the interface says so. A speed delta chart
   (A − B, km/h) sits under the time delta. Charts are drawn with uPlot. *Done.*
5. **Map.** Track model, off-track, sectors, speed trap, enlarged view with zoom and pan.
   Off track no longer cancels laps on tracks with a second kind of kerb (see
   reference/README.md). *Done.*
6. **Tables.** Corners, sectors with both ideal laps, crashes; exclusions kept in the
   settings file. Ideal laps open as lap A or B, and the sector count can be picked where
   the game recorded no splits, as in the web viewer. *Done.*
7. **Distribution.** A self-contained `.exe` published in GitHub Releases next to the
   plugin, with the tag's version. *Done.*
8. **Retire the web viewer.** Remove `index.html` and `update_records.ps1` once the app
   does everything they do. *Done*: the app also reads the plugin's `output_folder`, as
   the launcher did, and the reference results are kept frozen (reference/README.md).

## Code quality

**Automatic rules**, so they do not depend on remembering them:
- C#: nullable reference types, warnings as errors, .NET analyzers at the recommended
  level, `.editorconfig` with Microsoft's conventions, `dotnet format` checked in CI.
- Angular: strict TypeScript including templates, angular-eslint and Prettier, no `any`.
- The API types are defined once in C# and generated for TypeScript, so a changed field
  breaks the build on both sides.
- CI runs build, tests, lint and format on every push.

**Tests:**
- The reference tests: Core must reproduce `reference/expected` for the fixtures.
- Unit tests per calculation, including the cases that have bitten before: the clock past
  256 s, laps without splits, sessions without laps, distance going backwards, a crash in
  the middle of a braking zone.
- In Angular, tests of pure functions more than of components.

**DRY, by the rule of three:** nothing is abstracted before its third repetition. Known
repetition in the web viewer that gets a single home:
- The clean-lap filter (no crash, not virtual, not excluded) becomes one domain query.
- The CSV column map, today in the plugin, the web and the analysis notes, becomes one
  definition in Core.
- Loose thresholds (150 m before braking, 10 km/h speed drop, 35° lean...) become named,
  documented constants.
- Session grouping with pit separators, wheel slip and the lap pickers become shared
  components or functions.
- Charts stay defined as data: adding a chart is adding a line.

**Working method:**
- One branch per phase, merged through a pull request after a review against a fixed
  list: separated responsibilities, clear names, short functions, no dead code, comments
  only where they explain why.
- Conventional commits.
- Each phase closes with a refactoring pass before the next one starts.
- Decisions go to `docs/adr/`.
