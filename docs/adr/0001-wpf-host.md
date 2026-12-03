# 0001. WPF hosts the app window

Date: 2026-12-03 · Status: Accepted

## Context

The viewer becomes a Windows desktop app: a .NET host with the Angular interface inside
WebView2 (Electron was ruled out earlier). The host window is a thin shell; nearly all
of the interface lives in Angular.

## Decision

The host is a WPF application with one window holding a WebView2 control.

## Consequences

- WPF handles per-monitor DPI scaling properly, which matters for a window full of charts
  on laptops with Windows display scaling.
- WinForms would also work and is slightly simpler, but its DPI handling is weaker. Since
  the window has almost no code of its own, WPF costs nothing extra.
- The app is Windows only, like GP Bikes.
