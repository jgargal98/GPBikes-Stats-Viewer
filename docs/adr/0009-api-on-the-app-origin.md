# 0009. The API lives under /api on the app's own origin

Date: 2026-12-04 · Status: Accepted · Refines [0002](0002-in-process-api.md)

## Context

ADR 0002 put the internal API on its own address (for example `https://api.gpbstats/`).
The interface would then call another origin, and the browser applies CORS to every call:
preflight requests before each `DELETE`, and response headers to allow them.

## Decision

The interface and the API share one origin, `https://app.gpbstats`: the interface at `/`
and the API under `/api`. The window answers both through WebView2's request interception,
as ADR 0002 decided. In development, with the interface from `ng serve`, the window
intercepts `/api` on that origin instead.

## Consequences

- No CORS: the interface calls `api/sessions` with relative URLs.
- Still no port and no web server, as in ADR 0002.
- The interface must not use paths under `/api` for its own routes.
