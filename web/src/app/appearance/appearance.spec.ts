import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AppearanceDto } from '../api/types';
import { Appearance } from './appearance';
import { AppearanceApi } from './appearance-api';

describe('Appearance', () => {
  let saved: AppearanceDto[];

  function start(stored: AppearanceDto): Appearance {
    saved = [];
    TestBed.configureTestingModule({
      providers: [
        {
          provide: AppearanceApi,
          useValue: {
            get: () => of(stored),
            set: (a: AppearanceDto) => (saved.push(a), of(undefined)),
          },
        },
      ],
    });
    const appearance = TestBed.inject(Appearance);
    TestBed.tick();
    return appearance;
  }

  const root = () => document.documentElement;

  it('applies the saved choice on start', () => {
    start({ theme: 'light', textSize: 'large' });

    expect(root().getAttribute('data-theme')).toBe('light');
    expect(root().getAttribute('data-text-size')).toBe('large');
  });

  it('leaves the theme to Windows when following the system', () => {
    start({ theme: 'system', textSize: 'normal' });

    expect(root().hasAttribute('data-theme')).toBe(false);
  });

  it('applies and saves a change', () => {
    const appearance = start({ theme: 'system', textSize: 'normal' });

    appearance.setTheme('dark');
    appearance.setTextSize('x-large');
    TestBed.tick();

    expect(root().getAttribute('data-theme')).toBe('dark');
    expect(root().getAttribute('data-text-size')).toBe('x-large');
    expect(saved.at(-1)).toEqual({ theme: 'dark', textSize: 'x-large' });
  });
});
