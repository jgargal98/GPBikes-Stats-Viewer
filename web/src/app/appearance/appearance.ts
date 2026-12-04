import { DOCUMENT, Injectable, effect, inject, signal } from '@angular/core';
import { AppearanceDto } from '../api/types';
import { AppearanceApi } from './appearance-api';

export type Theme = 'system' | 'light' | 'dark';
export type TextSize = 'small' | 'normal' | 'large' | 'x-large';

/**
 * Theme and text size: applied to the page as attributes the global styles react to, and
 * saved in the app's choices so the next start looks the same.
 */
@Injectable({ providedIn: 'root' })
export class Appearance {
  private readonly api = inject(AppearanceApi);

  readonly theme = signal<Theme>('system');
  readonly textSize = signal<TextSize>('normal');

  constructor() {
    const root = inject(DOCUMENT).documentElement;
    effect(() => {
      // "system" leaves the colour scheme to Windows
      const theme = this.theme();
      if (theme === 'system') {
        root.removeAttribute('data-theme');
      } else {
        root.setAttribute('data-theme', theme);
      }
      root.setAttribute('data-text-size', this.textSize());
    });

    this.api.get().subscribe((saved) => {
      this.theme.set(saved.theme as Theme);
      this.textSize.set(saved.textSize as TextSize);
    });
  }

  setTheme(theme: Theme): void {
    this.theme.set(theme);
    this.save();
  }

  setTextSize(size: TextSize): void {
    this.textSize.set(size);
    this.save();
  }

  private save(): void {
    const appearance: AppearanceDto = { theme: this.theme(), textSize: this.textSize() };
    this.api.set(appearance).subscribe();
  }
}
