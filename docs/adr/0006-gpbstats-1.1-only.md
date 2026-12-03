# 0006. The app reads gpbstats 1.1 sessions only

Date: 2026-12-03 · Status: Superseded by [0007](0007-gpbstats-1.0-and-1.1.md)

## Context

The web viewer reads every gpbstats version from 0.1 on and the CSVs of GP Bikes'
built-in telemetry plugin. The versions before 1.0 were development builds that only
exist on the author's PC, and the built-in plugin is no longer used.

## Decision

The app reads gpbstats 1.1 sessions only, recognised by the `plugin` field of the event
header (`"gpbstats 1.1"`). Any other session is skipped and noted in the app's log; the
built-in plugin's CSVs are not read.

## Consequences

- One input format: the core needs no version branches or missing-column fallbacks, and
  every session has the run, on-track time and distance of each event, the track's
  centre line and the brake lever inputs.
- Sessions recorded before 1.1 do not open in the app, including the 1.0 sessions at
  Monza. Personal bests from those days stay in `records.ini`.
- A future plugin version adds a new decision on whether the app reads it, and how.
