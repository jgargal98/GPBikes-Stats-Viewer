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
      @if (readout(); as r) {
        <span class="at">{{ r.at }}</span>
        @for (v of r.values; track $index) {
          <span [class]="v.colour">{{ v.text }}</span>
        }
      }
    </div>
    <div #plot class="plot" [style.height.px]="height()"></div>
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
      cursor: crosshair;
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
  readonly zoomChange = output<Zoom>();
  /** Point under the cursor, shared with the other charts and the map; null when it leaves. */
  readonly cursor = input<number | null>(null);
  readonly cursorChange = output<number | null>();

  private readonly plotElement = viewChild.required<ElementRef<HTMLElement>>('plot');
  private readonly colours = inject(ChartColoursService).colours;
  private readonly hovered = signal<number | null>(null);
  private plot: uPlot | null = null;

  protected readonly height = computed(() => heights[this.panel().height]);

  /** Distance and values under the cursor, lap A first; grey laps are not listed. */
  protected readonly readout = computed(() => {
    const i = this.hovered() ?? this.cursor();
    if (i === null) {
      return null;
    }
    const decimals = this.panel().decimals;
    return {
      at: distance(this.x()[i]),
      values: this.lines()
        .filter((l) => l.colour !== 'ghost')
        .reverse()
        .map((l) => ({ colour: l.colour, text: l.values[i]?.toFixed(decimals) ?? '—' })),
    };
  });

  constructor() {
    // A new chart for new data or colours; only the scale moves when another chart zooms
    afterRenderEffect({
      write: () => {
        const [panel, x, lines, colours] = [this.panel(), this.x(), this.lines(), this.colours()];
        untracked(() => this.build(panel, x, lines, colours));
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
              this.hovered.set(i);
              if (i !== untracked(() => this.cursor())) {
                this.cursorChange.emit(i);
              }
            },
          ],
          setScale: [(u, key) => key === 'x' && this.reportZoom(u)],
        },
      },
      [x, ...lines.map((l) => l.values)] as uPlot.AlignedData,
      element,
    );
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
