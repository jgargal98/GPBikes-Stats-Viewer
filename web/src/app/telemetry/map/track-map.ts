import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { TrackMapDto } from '../../api/types';
import { LapData } from '../lap-data';
import { Zoom } from '../telemetry-state';
import { rampGradient } from './lap-marks';
import { MapLap, MapMode, MapTransform, fitted, mapScene } from './map-scene';

const modes: { mode: MapMode; label: string }[] = [
  { mode: 'delta', label: 'Delta' },
  { mode: 'line', label: 'Line' },
  { mode: 'brake', label: 'Braking' },
  { mode: 'speed', label: 'Speed' },
  { mode: 'gear', label: 'Gear' },
];

/**
 * The track with laps A and B on it, coloured by the view picked. It follows the charts'
 * zoom and cursor. A click enlarges it; enlarged, the wheel zooms and dragging pans.
 */
@Component({
  selector: 'app-track-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './track-map.html',
  styleUrl: './track-map.css',
  host: { '[class.big]': 'big()', '(document:keydown.escape)': 'setBig(false)' },
})
export class TrackMap {
  readonly map = input<TrackMapDto>();
  readonly a = input.required<LapData>();
  readonly b = input<LapData>();
  readonly zoom = input<Zoom>(null);
  readonly cursor = input<number | null>(null);
  /** A braking zone picked in the list: the point where lap A brakes. */
  readonly cursorChange = output<number>();

  protected readonly modes = modes;
  protected readonly mode = signal<MapMode>('delta');
  protected readonly lap = signal<MapLap>('both');
  protected readonly big = signal(false);
  private readonly transform = signal<MapTransform>(fitted);
  private readonly size = signal({ width: 0, height: 0 });
  protected readonly dragging = signal(false);

  private readonly svg = viewChild.required<ElementRef<SVGSVGElement>>('svg');

  /** Delta needs two laps: a single lap shows its speed instead. */
  protected readonly shownMode = computed(() =>
    this.mode() === 'delta' && !this.b() ? 'speed' : this.mode(),
  );
  protected readonly scene = computed(() => {
    const { width, height } = this.size();
    return width === 0
      ? null
      : mapScene({
          map: this.map(),
          a: this.a(),
          b: this.b(),
          mode: this.mode(),
          lap: this.lap(),
          zoom: this.zoom(),
          width,
          height,
          transform: this.transform(),
        });
  });
  protected readonly cursorAt = computed(() => {
    const [i, scene] = [this.cursor(), this.scene()];
    return i === null || !scene ? null : scene.at(i);
  });
  protected readonly hasTrap = computed(() => typeof this.map()?.speedTrap === 'number');
  protected readonly rampGradient = rampGradient;

  constructor() {
    const resize = new ResizeObserver(([entry]) =>
      this.size.set({ width: entry.contentRect.width, height: entry.contentRect.height }),
    );
    afterNextRender(() => resize.observe(this.svg().nativeElement));
    inject(DestroyRef).onDestroy(() => resize.disconnect());
  }

  protected setBig(big: boolean): void {
    this.big.set(big);
    this.transform.set(fitted);
  }

  protected click(): void {
    if (!this.big()) {
      this.setBig(true);
    }
  }

  // The point under the pointer stays put while the wheel zooms
  protected wheel(event: WheelEvent): void {
    if (!this.big()) {
      return;
    }
    event.preventDefault();
    const box = this.svg().nativeElement.getBoundingClientRect();
    const [mx, my] = [event.clientX - box.left, event.clientY - box.top];
    const t = this.transform();
    const k = Math.max(
      1,
      Math.min(40, t.k * Math.exp(-event.deltaY * (event.deltaMode ? 0.05 : 0.0015))),
    );
    // Back at the fitted size there is nothing to pan, so the map recentres
    this.transform.set(
      k === 1 ? fitted : { k, tx: mx - ((mx - t.tx) * k) / t.k, ty: my - ((my - t.ty) * k) / t.k },
    );
  }

  protected pointerDown(event: PointerEvent): void {
    if (!this.big() || event.button !== 0) {
      return;
    }
    const svg = this.svg().nativeElement;
    const [x0, y0, start] = [event.clientX, event.clientY, this.transform()];
    svg.setPointerCapture(event.pointerId);
    this.dragging.set(true);
    const move = (e: PointerEvent) =>
      this.transform.set({
        ...start,
        tx: start.tx + e.clientX - x0,
        ty: start.ty + e.clientY - y0,
      });
    const up = () => {
      this.dragging.set(false);
      svg.removeEventListener('pointermove', move);
      svg.removeEventListener('pointerup', up);
      svg.removeEventListener('pointercancel', up);
    };
    svg.addEventListener('pointermove', move);
    svg.addEventListener('pointerup', up);
    svg.addEventListener('pointercancel', up);
  }

  /** Double click puts the enlarged map back to its fitted size. */
  protected doubleClick(): void {
    if (this.big()) {
      this.transform.set(fitted);
    }
  }

  protected metres(i: number): string {
    return (i * this.a().step).toFixed(0);
  }
}
