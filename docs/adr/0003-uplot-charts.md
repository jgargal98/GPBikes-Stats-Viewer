# 0003. uPlot draws the charts; the map stays custom SVG

Date: 2026-12-03 · Status: Accepted

## Context

The web viewer draws every chart by hand in SVG: speed, delta, the tab charts, cursor
values, zoom, ghost laps and off-track bands. Each lap is about 3,000 points per channel
and the charts can show up to seven laps at once. SVG gets slow with that many points, and
the drawing code is a large share of `index.html`.

## Decision

Charts use uPlot, a small time-series library that draws on canvas. The track map stays
custom SVG.

## Consequences

- Canvas keeps redraws fast while zooming and moving the cursor, even with ghost laps.
- uPlot already has a synchronised cursor across charts, zoom, and hooks to draw bands
  and markers, so less code has to be kept.
- The map is specific to this app (track band, sectors, speed trap, delta colouring), so a
  general chart library would not fit it.
- Writing our own canvas renderer was turned down: it is more code that does what uPlot
  already does.
