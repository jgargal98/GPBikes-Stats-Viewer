# 0004. Target the current .NET LTS

Date: 2026-12-03 · Status: Accepted

## Context

The app is shipped as a single self-contained executable, so the runtime version is a
build choice and users do not need to install .NET.

## Decision

Target the current long-term support release of .NET, and move to the next LTS when it
ships.

## Consequences

- Three years of support per version and no forced upgrades in between.
- Standard-term releases (18 months) are skipped: nothing in the app needs their features.
