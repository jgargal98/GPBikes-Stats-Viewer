# Architecture decision records

One page per decision that shapes the desktop rewrite: the context, what was decided,
and what was turned down. A decision that changes gets a new record that supersedes the
old one; records are not rewritten.

| # | Decision | Status |
|---|---|---|
| [0001](0001-wpf-host.md) | WPF hosts the app window | Accepted |
| [0002](0002-in-process-api.md) | Angular reaches C# through intercepted requests, without a port | Accepted, refined by 0009 |
| [0003](0003-uplot-charts.md) | uPlot draws the charts; the map stays custom SVG | Accepted |
| [0004](0004-dotnet-lts.md) | Target the current .NET LTS | Accepted |
| [0005](0005-release-before-rewrite.md) | Release the web viewer before the rewrite | Accepted |
| [0006](0006-gpbstats-1.1-only.md) | The app reads gpbstats 1.1 sessions only | Superseded by 0007 |
| [0007](0007-gpbstats-1.0-and-1.1.md) | The app reads gpbstats 1.0 and 1.1 sessions | Superseded by 0008 |
| [0008](0008-ignore-brake-lever-columns.md) | Ignore the brake lever columns of gpbstats 1.1 | Accepted |
| [0009](0009-api-on-the-app-origin.md) | The API lives under /api on the app's own origin | Accepted |
