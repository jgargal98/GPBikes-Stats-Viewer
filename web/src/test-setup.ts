// jsdom lacks what the charts and the map use to fit the window.
// uPlot asks matchMedia for the screen's pixel ratio when it loads, which jsdom lacks.
// Loaded before every spec through the test builder's setupFiles.
globalThis.matchMedia ??= (query: string) =>
  ({
    matches: false,
    media: query,
    addEventListener: () => undefined,
    removeEventListener: () => undefined,
  }) as unknown as MediaQueryList;

globalThis.ResizeObserver ??= class {
  observe = () => undefined;
  unobserve = () => undefined;
  disconnect = () => undefined;
} as unknown as typeof ResizeObserver;
