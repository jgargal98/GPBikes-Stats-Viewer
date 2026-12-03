# 0002. Angular reaches C# through intercepted requests, without a port

Date: 2026-12-03 · Status: Accepted

## Context

The Angular interface needs session lists, laps and telemetry from the C# core. A
session holds about 65,000 samples of 40 channels, so the transfer has to handle large
binary data quickly.

Options:
- A local HTTP server (ASP.NET Core on localhost).
- WebView2 messages (`postMessage`), which carry strings or JSON.
- WebView2 request interception: the page calls `fetch` on an internal address and the
  host answers the request itself.

## Decision

The interface is served from the app's own files through a virtual host name, and the
API lives under an internal address (for example `https://api.gpbstats/`) that the host
answers through WebView2's request interception (`WebResourceRequested`).

## Consequences

- No port is opened, so nothing on the network can reach the app and there are no port
  conflicts or firewall prompts.
- Angular uses plain `fetch`/`HttpClient`, and telemetry travels as binary
  (`ArrayBuffer` turned into typed arrays) instead of JSON.
- In development, `ng serve` runs on localhost and the host still answers the API
  address; responses carry CORS headers for that origin.
- Messages were turned down because JSON is slow for telemetry; a local server because
  it opens a port and adds a web server to ship.
