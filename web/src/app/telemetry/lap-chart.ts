import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  afterRenderEffect,
  computed,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import uPlot from 'uplot';
import { ChartColours, ChartColoursService } from './chart-colours';
import { Panel, Series } from './panels';
import { Zoom } from './telemetry-state';

/** A line of a chart: lap A, lap B, a grey lap behind them, or a difference between A and B. */
export interface ChartLine {
  values: Series;
  colour: 'a' | 'b' | 'ghost' | 'text';
}

/** Charts sharing this key move their cursor together. */
const syncKey = 'gpbstats-telemetry';

const heights: Record<Panel['height'], number> = { tall: 260, mid: 190, short: 140 };

/**
 * One telemetry chart along the lap distance, drawn with uPlot. The cursor follows the
 * other charts; dragging across zooms them all, a double click shows the whole lap again.
 */
@Component({
  selector: 'app-lap-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="head">
      <span class="label">{{ panel().label }}</span>
      @if (at(); as d) {
        <span class="at">{{ d }}</span>
      }
    </div>
    <div #plot class="plot" [style.height.px]="height()">
      @if (readout(); as r) {
        @for (v of r.values; track $index) {
          <i class="dot" [style.left.px]="r.x" [style.top.px]="v.y" [style.background]="v.dot"></i>
          <span
            class="value"
            [class]="v.colour"
            [class.left]="r.left"
            [style.left.px]="r.x"
            [style.top.px]="v.labelY"
            >{{ v.text }}</span
          >
        }
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
      border-bottom: 1px solid var(--line);
      padding: 6px 0 2px;
    }
    .head {
      display: flex;
      gap: 12px;
      align-items: baseline;
      font-size: 0.8125rem;
      color: var(--muted);
      min-height: 1.4em;
      font-variant-numeric: tabular-nums;
    }
    .label {
      margin-right: auto;
    }
    .a {
      color: var(--a);
    }
    .b {
      color: var(--b);
    }
    .text {
      color: var(--text);
    }
    .plot {
      position: relative;
      cursor: crosshair;
    }
    /* Values sit next to the point of each line, right of the cursor or left near the edge */
    .dot {
      position: absolute;
      z-index: 2;
      width: 7px;
      height: 7px;
      margin: -3.5px 0 0 -3.5px;
      border-radius: 50%;
      pointer-events: none;
    }
    .value {
      position: absolute;
      z-index: 2;
      transform: translate(8px, -50%);
      font:
        600 0.75rem ui-monospace,
        'Cascadia Mono',
        monospace;
      font-variant-numeric: tabular-nums;
      white-space: nowrap;
      pointer-events: none;
      text-shadow:
        0 0 3px var(--bg),
        0 0 3px var(--bg),
        0 0 2px var(--bg);
    }
    .value.left {
      transform: translate(calc(-100% - 8px), -50%);
    }
  `,
})
export class LapChart {
  readonly panel = input.required<Panel>();
  /** Distance of each point from the finish line, metres. */
  readonly x = input.required<Float64Array>();
  /** Drawn in order, so the grey laps go first and lap A last, on top. */
  readonly lines = input.required<ChartLine[]>();
  readonly zoom = input<Zoom>(null);
  /** Changes when the view gives laps A or B another colour, so the chart draws again. */
  readonly palette = input('');
  readonly zoomChange = output<Zoom>();
  /** Point under the cursor, shared with the other charts and the map; null when it leaves. */
  readonly cursor = input<number | null>(null);
  readonly cursorChange = output<number | null>();

  private readonly plotElement = viewChild.required<ElementRef<HTMLElement>>('plot');
  private readonly colourService = inject(ChartColoursService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private plot: uPlot | null = null;

  protected readonly height = computed(() => heights[this.panel().height]);

  /** Distance at the cursor. */
  protected readonly at = computed(() => {
    const i = this.cursor();
    return i === null ? null : distance(this.x()[i]);
  });

  /** Values at the cursor, placed by the chart as the cursor moves; grey laps are not listed. */
  protected readonly readout = signal<Readout | null>(null);

  constructor() {
    // A new chart for new data or colours; only the scale moves when another chart zooms
    afterRenderEffect({
      write: () => {
        const [panel, x, lines] = [this.panel(), this.x(), this.lines()];
        // Read for the theme and the view's colours; the values come from this element
        this.colourService.colours();
        this.palette();
        untracked(() => this.build(panel, x, lines, this.colourService.resolveIn(this.host)));
      },
    });
    afterRenderEffect({ write: () => this.applyZoom(this.zoom()) });
    // A point picked elsewhere, such as a braking zone on the map
    afterRenderEffect({ write: () => this.applyCursor(this.cursor()) });

    // The chart follows the window's width
    const resize = new ResizeObserver(() => this.plot?.setSize(this.size()));
    afterNextRender(() => resize.observe(this.plotElement().nativeElement));

    // uPlot draws outside Angular, so it is removed by hand
    inject(DestroyRef).onDestroy(() => {
      resize.disconnect();
      this.plot?.destroy();
    });
  }

  private build(panel: Panel, x: Float64Array, lines: ChartLine[], colours: ChartColours): void {
    this.plot?.destroy();
    const element = this.plotElement().nativeElement;
    const stepped = panel.stepped ? uPlot.paths.stepped?.({ align: 1 }) : undefined;
    const axis = {
      stroke: colours.muted,
      grid: { stroke: colours.line, width: 1 },
      ticks: { stroke: colours.line, width: 1 },
      font: '11px system-ui, sans-serif',
    };

    this.plot = new uPlot(
      {
        ...this.size(),
        legend: { show: false },
        cursor: {
          sync: { key: syncKey },
          y: false,
          drag: { x: true, y: false, setScale: true },
          points: { show: false },
        },
        select: { show: true, left: 0, top: 0, width: 0, height: 0 },
        scales: {
          x: { time: false },
          y: { range: (_u, low, high) => valueRange(panel, low, high) },
        },
        axes: [
          { ...axis, values: (_u, ticks) => ticks.map(distance) },
          {
            ...axis,
            size: 52,
            values: (_u, ticks) => ticks.map((t) => t.toFixed(axisDecimals(ticks))),
          },
        ],
        series: [
          {},
          ...lines.map((l) => ({
            stroke: colours[l.colour],
            width: l.colour === 'ghost' ? 1 : 1.5,
            paths: stepped,
            points: { show: false },
            // A slow grey lap would flatten a difference between A and B
            auto: !(panel.difference && l.colour === 'ghost'),
          })),
        ],
        hooks: {
          setCursor: [
            (u) => {
              const i = u.cursor.idx ?? null;
              this.readout.set(this.place(u, i, panel, lines, colours));
              if (i !== untracked(() => this.cursor())) {
                this.cursorChange.emit(i);
              }
            },
          ],
          setScale: [(u, key) => key === 'x' && this.reportZoom(u)],
          // A difference between laps has its zero marked, so it reads as ahead or behind
          drawAxes: panel.difference ? [(u) => drawZero(u, colours.muted)] : [],
        },
      },
      [x, ...lines.map((l) => l.values)] as uPlot.AlignedData,
      element,
    );
    // The horizontal wheel (or shift + wheel) slides a zoomed stretch along the lap
    this.plot.over.addEventListener('wheel', (e) => this.pan(e), { passive: false });
    this.applyZoom(untracked(() => this.zoom()));
  }

  private applyZoom(zoom: Zoom): void {
    const u = this.plot;
    if (!u) {
      return;
    }
    const x = u.data[0];
    const [min, max] = zoom ?? [x[0], x[x.length - 1]];
    if (u.scales['x'].min !== min || u.scales['x'].max !== max) {
      u.setScale('x', { min, max });
    }
  }

  private pan(e: WheelEvent): void {
    const [u, zoom] = [this.plot, this.zoom()];
    if (!u || !zoom || Math.abs(e.deltaX) <= Math.abs(e.deltaY)) {
      return;
    }
    e.preventDefault();
    const x = u.data[0];
    const [first, last] = [x[0], x[x.length - 1]];
    const width = zoom[1] - zoom[0];
    // Pixels across the chart, or lines of about 40 px
    const pixels = e.deltaX * (e.deltaMode === 1 ? 40 : 1);
    const from = Math.max(
      first,
      Math.min(last - width, zoom[0] + (pixels * width) / u.over.clientWidth),
    );
    if (from !== zoom[0]) {
      this.zoomChange.emit([from, from + width]);
    }
  }

  // Each value next to its line's point at the cursor; close ones are pushed apart
  private place(
    u: uPlot,
    i: number | null,
    panel: Panel,
    lines: ChartLine[],
    colours: ChartColours,
  ): Readout | null {
    const left = u.cursor.left ?? -1;
    if (i === null || left < 0) {
      return null;
    }
    const [plot, over] = [
      this.plotElement().nativeElement.getBoundingClientRect(),
      u.over.getBoundingClientRect(),
    ];
    const [dx, dy, height] = [over.left - plot.left, over.top - plot.top, over.height];
    const values = lines
      .map((l) => ({ line: l, v: l.values[i] }))
      .filter(({ line, v }) => line.colour !== 'ghost' && Number.isFinite(v))
      .reverse()
      .map(({ line, v }) => ({
        colour: line.colour,
        dot: colours[line.colour],
        text: panel.difference ? signed(v, panel.decimals) : v.toFixed(panel.decimals),
        y: dy + u.valToPos(v, 'y'),
        labelY: 0,
      }));
    const gap = 14;
    const sorted = [...values].sort((p, q) => p.y - q.y);
    sorted.forEach((v, k) => (v.labelY = k ? Math.max(v.y, sorted[k - 1].labelY + gap) : v.y));
    const overflow = (sorted.at(-1)?.labelY ?? 0) - (dy + height - 8);
    for (const v of sorted) {
      v.labelY = Math.max(dy + 8, v.labelY - Math.max(0, overflow));
    }
    return { x: dx + left, left: left > over.width - 90, values };
  }

  private applyCursor(i: number | null): void {
    const u = this.plot;
    if (!u || i === null || u.cursor.idx === i) {
      return;
    }
    // Moving the cursor here moves it on the charts it is synced with too
    u.setCursor({ left: u.valToPos(u.data[0][i], 'x'), top: u.bbox.height / devicePixelRatio / 2 });
  }

  // Tells the other charts about a zoom made here, the whole lap as null
  private reportZoom(u: uPlot): void {
    const x = u.data[0];
    const [min, max] = [u.scales['x'].min ?? x[0], u.scales['x'].max ?? x[x.length - 1]];
    const zoom: Zoom = min <= x[0] && max >= x[x.length - 1] ? null : [min, max];
    const current = this.zoom();
    if (zoom?.[0] !== current?.[0] || zoom?.[1] !== current?.[1]) {
      this.zoomChange.emit(zoom);
    }
  }

  private size(): { width: number; height: number } {
    return { width: this.plotElement().nativeElement.clientWidth, height: this.height() };
  }
}

/** Values at the cursor, in the plot's own coordinates. */
interface Readout {
  x: number;
  /** Near the right edge the values go left of the cursor. */
  left: boolean;
  values: { colour: ChartLine['colour']; dot: string; text: string; y: number; labelY: number }[];
}

// A line across the chart at zero
function drawZero(u: uPlot, colour: string): void {
  const y = Math.round(u.valToPos(0, 'y', true));
  const { left, top, width, height } = u.bbox;
  if (y < top || y > top + height) {
    return;
  }
  const ctx = u.ctx;
  ctx.save();
  ctx.strokeStyle = colour;
  ctx.lineWidth = Math.max(1, devicePixelRatio);
  ctx.beginPath();
  ctx.moveTo(left, y);
  ctx.lineTo(left + width, y);
  ctx.stroke();
  ctx.restore();
}

/** e.g. 0.25 -> "+0.250", -1 -> "−1.000". */
function signed(v: number, decimals: number): string {
  return `${v > 0 ? '+' : v < 0 ? '−' : ''}${Math.abs(v).toFixed(decimals)}`;
}

/** Ends of the value axis: the panel's fixed ones, or the data's with a little room. */
function valueRange(panel: Panel, low: number | null, high: number | null): uPlot.Range.MinMax {
  let [min, max] = [low ?? 0, high ?? 1];
  const room = Math.max((max - min) * 0.06, 1e-3);
  min = panel.min ?? min - room;
  max = panel.max ?? max + room;
  return [min, max];
}

/** Decimals the value ticks need, from their spacing. */
function axisDecimals(ticks: number[]): number {
  const spacing = ticks.length > 1 ? Math.abs(ticks[1] - ticks[0]) : 1;
  return spacing >= 1 ? 0 : Math.min(3, Math.ceil(-Math.log10(spacing)));
}

/** e.g. 850 -> "850 m", 2340 -> "2.34 km". */
function distance(metres: number): string {
  return metres >= 1000 ? `${(metres / 1000).toFixed(2)} km` : `${metres.toFixed(0)} m`;
}
