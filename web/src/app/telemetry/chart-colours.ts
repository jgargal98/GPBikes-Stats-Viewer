import { DOCUMENT, DestroyRef, Injectable, inject, signal } from '@angular/core';

/** Colours a chart draws with, as the canvas needs them (resolved, not CSS variables). */
export interface ChartColours {
  a: string;
  b: string;
  text: string;
  muted: string;
  line: string;
  ghost: string;
}

/**
 * The theme's colours resolved for canvas drawing. The variables are light-dark() pairs,
 * which a canvas cannot read, so a hidden probe resolves them; they are resolved again
 * when the theme or Windows' colour scheme changes.
 */
@Injectable({ providedIn: 'root' })
export class ChartColoursService {
  private readonly document = inject(DOCUMENT);
  readonly colours = signal<ChartColours>(this.resolve());

  constructor() {
    const update = () => this.colours.set(this.resolve());
    const observer = new MutationObserver(update);
    observer.observe(this.document.documentElement, { attributeFilter: ['data-theme'] });
    const scheme = this.document.defaultView?.matchMedia?.('(prefers-color-scheme: dark)');
    scheme?.addEventListener('change', update);
    inject(DestroyRef).onDestroy(() => {
      observer.disconnect();
      scheme?.removeEventListener('change', update);
    });
  }

  /**
   * The colours as an element sees them: a view can give laps A or B another colour (an
   * ideal lap is purple) by setting the variables on itself.
   */
  resolveIn(element: Element): ChartColours {
    return this.resolve(element);
  }

  private resolve(parent: Element = this.document.body): ChartColours {
    const probe = this.document.createElement('span');
    probe.hidden = true;
    parent.append(probe);
    const colour = (variable: string) => {
      probe.style.color = `var(${variable})`;
      return getComputedStyle(probe).color;
    };
    const colours = {
      a: colour('--a'),
      b: colour('--b'),
      text: colour('--text'),
      muted: colour('--muted'),
      line: colour('--line'),
      ghost: colour('--ghost'),
    };
    probe.remove();
    return colours;
  }
}
