import { DOCUMENT } from '@angular/common';
import { effect, inject, Service, signal } from '@angular/core';
import { STORAGE_KEYS } from '../constants/app.constants';
import { UiThemeValue } from '../profile/profile-api.service';

@Service()
export class ThemeService {
  private readonly documentRef = inject(DOCUMENT);
  private readonly themeSignal = signal<UiThemeValue>(this.readInitialTheme());

  readonly theme = this.themeSignal.asReadonly();

  constructor() {
    effect(() => {
      const current = this.themeSignal();
      const resolved =
        current === 'System'
          ? this.prefersDark()
            ? 'dark'
            : 'light'
          : current.toLowerCase();

      this.documentRef.documentElement.setAttribute('data-theme', resolved);
    });
  }

  setTheme(theme: UiThemeValue): void {
    this.themeSignal.set(theme);
    if (typeof globalThis.localStorage !== 'undefined') {
      globalThis.localStorage.setItem(STORAGE_KEYS.theme, theme);
    }
  }

  setLanguageAccent(accentColor: string): void {
    this.documentRef.documentElement.style.setProperty('--color-lang-accent', accentColor);
  }

  private readInitialTheme(): UiThemeValue {
    if (typeof globalThis.localStorage === 'undefined') {
      return 'System';
    }
    const raw = globalThis.localStorage.getItem(STORAGE_KEYS.theme);
    return raw === 'Dark' || raw === 'Light' ? raw : 'System';
  }

  private prefersDark(): boolean {
    return (
      typeof globalThis.matchMedia === 'function' &&
      globalThis.matchMedia('(prefers-color-scheme: dark)').matches
    );
  }
}
