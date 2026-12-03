# 0005. Release the web viewer before the rewrite

Date: 2026-12-03 · Status: Accepted

## Context

The rewrite will take a while, and the web viewer and the gpbstats plugin work today.

## Decision

Publish release v1.1.0 (gpbstats plugin 1.1 and the web viewer) before the rewrite starts.
The tag matches the plugin version.

## Consequences

- A fixed, downloadable version of what works today, independent of the rewrite.
- `index.html` keeps working until the app does everything it does. Its results are
  captured in `reference/` and checked in CI, so they cannot change by accident.
