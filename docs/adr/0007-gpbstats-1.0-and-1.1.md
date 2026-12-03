# 0007. The app reads gpbstats 1.0 and 1.1 sessions

Date: 2026-12-03 · Status: Superseded by [0008](0008-ignore-brake-lever-columns.md) · Supersedes [0006](0006-gpbstats-1.1-only.md)

## Context

ADR 0006 limited the app to gpbstats 1.1. That left out the 1.0 sessions, which hold
real riding worth keeping (Monza, including the best lap there). 1.0 and 1.1 write the
same events; 1.1 only adds two CSV columns at the end, `InputFrontBrake` and
`InputRearBrake`.

## Decision

The app reads gpbstats 1.0 and 1.1 sessions, recognised by the `plugin` field of the
event header. The brake lever inputs are optional channels: present from 1.1, absent in
1.0. Older gpbstats files are skipped and noted in the app's log; the built-in plugin's
CSVs are not read.

## Consequences

- Still one format for the core, with two optional channels instead of version branches.
- The 1.0 Monza sessions open in the app and join the reference fixtures; one of them has
  a return to the pits, a case the reference needed.
- A future plugin version adds a new decision on whether the app reads it, and how.
