# 0008. Ignore the brake lever columns of gpbstats 1.1

Date: 2026-12-03 · Status: Accepted · Supersedes [0007](0007-gpbstats-1.0-and-1.1.md)

## Context

ADR 0007 made the app read gpbstats 1.0 and 1.1, with the brake lever inputs that 1.1
adds (`InputFrontBrake`, `InputRearBrake`) as optional channels. Those columns were added
to track down a game bug that has since been fixed, and they are no longer needed.

## Decision

The app reads gpbstats 1.0 and 1.1 sessions, recognised by the `plugin` field of the
event header, as one format. The two brake lever columns of 1.1 are ignored. Older
gpbstats files are skipped and noted in the app's log; the built-in plugin's CSVs are not
read.

## Consequences

- One format and one set of channels for both versions: no optional channels.
- Columns are read by name, so the extra columns of 1.1 need no special handling.
- A future plugin version adds a new decision on whether the app reads it, and how.
