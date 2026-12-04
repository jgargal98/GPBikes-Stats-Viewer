import { Component, ElementRef, inject, signal } from '@angular/core';
import { Appearance, TextSize, Theme } from './appearance';

/** "Display" button in the header, with the theme and text size choices. */
@Component({
  selector: 'app-appearance-menu',
  // A click anywhere else closes the panel
  host: { '(document:click)': 'closeFromOutside($event)' },
  template: `
    <button type="button" [attr.aria-expanded]="open()" (click)="open.set(!open())">Display</button>
    @if (open()) {
      <div class="panel" role="dialog" aria-label="Display">
        <fieldset>
          <legend>Theme</legend>
          @for (option of themes; track option.value) {
            <button
              type="button"
              [attr.aria-pressed]="appearance.theme() === option.value"
              (click)="appearance.setTheme(option.value)"
            >
              {{ option.label }}
            </button>
          }
        </fieldset>
        <fieldset>
          <legend>Text size</legend>
          @for (option of sizes; track option.value) {
            <button
              type="button"
              [attr.aria-pressed]="appearance.textSize() === option.value"
              (click)="appearance.setTextSize(option.value)"
            >
              {{ option.label }}
            </button>
          }
        </fieldset>
        <p class="hint">Ctrl + mouse wheel or Ctrl + / − zooms everything, as in a browser.</p>
      </div>
    }
  `,
  styles: `
    :host {
      position: relative;
    }
    .panel {
      position: absolute;
      right: 0;
      top: calc(100% + 6px);
      z-index: 10;
      width: 19rem;
      padding: 12px;
      background: var(--panel);
      border: 1px solid var(--line);
      border-radius: 8px;
      box-shadow: 0 8px 24px rgb(0 0 0 / 25%);
    }
    fieldset {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
      margin: 0 0 12px;
      padding: 0;
      border: 0;
    }
    legend {
      margin-bottom: 6px;
      color: var(--muted);
      font-size: 0.8125rem;
    }
    button[aria-pressed='true'] {
      border-color: var(--b);
      color: var(--b);
    }
    .hint {
      margin: 0;
      color: var(--muted);
      font-size: 0.8125rem;
    }
  `,
})
export class AppearanceMenu {
  protected readonly appearance = inject(Appearance);
  protected readonly open = signal(false);
  private readonly element = inject(ElementRef<HTMLElement>);

  protected readonly themes: { value: Theme; label: string }[] = [
    { value: 'system', label: 'Like Windows' },
    { value: 'light', label: 'Light' },
    { value: 'dark', label: 'Dark' },
  ];
  protected readonly sizes: { value: TextSize; label: string }[] = [
    { value: 'small', label: 'Small' },
    { value: 'normal', label: 'Normal' },
    { value: 'large', label: 'Large' },
    { value: 'x-large', label: 'Extra large' },
  ];

  protected closeFromOutside(event: MouseEvent): void {
    if (!this.element.nativeElement.contains(event.target as Node)) {
      this.open.set(false);
    }
  }
}
