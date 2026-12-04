# GPBikes Stats interface

The Angular interface of the desktop app (docs/rewrite.md). The app embeds the build of
this folder and serves it, with its internal API under `/api`, inside its window.

```
npm ci
npm start              # development server on http://localhost:4200
npm test               # unit tests (Vitest)
npm run lint           # angular-eslint
npm run format:check   # Prettier
npm run build          # dist/web/browser, embedded by app/src/GpbStats.Desktop
```

`src/app/api/types.ts` is generated from the C# API records: do not edit it by hand (see
`app/tests/GpbStats.Api.Tests/ApiTypesTests.cs`).

To work on the interface inside the app, start `npm start` and run the app with
`GPBSTATS_WEB_URL=http://localhost:4200`: the window then loads the development server and
still answers `/api` itself.
