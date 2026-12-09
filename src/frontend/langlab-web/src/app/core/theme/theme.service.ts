import { DOCUMENT } from '@angular/common';
import { computed, DestroyRef, effect, inject, Service, signal } from '@angular/core';
import { STORAGE_KEYS } from '../constants/app.constants';
import { UiThemeValue } from '../profile/profile-api.service';

@Service()
export class ThemeService {
  private readonly documentRef = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);
  private readonly themeSignal = signal<UiThemeValue>(this.readInitialTheme());
  private readonly systemPrefersDark = signal<boolean>(this.readSystemPrefersDark());

  readonly theme = this.themeSignal.asReadonly();
  readonly resolvedTheme = computed<'light' | 'dark'>(() => {
    const current = this.themeSignal();
    if (current === 'System') {
      return this.systemPrefersDark() ? 'dark' : 'light';
    }
    return current === 'Dark' ? 'dark' : 'light';
  });

  readonly isDark = computed(() => this.resolvedTheme() === 'dark');

  constructor() {
    if (typeof globalThis.matchMedia === 'function') {
      const mql = globalThis.matchMedia('(prefers-color-scheme: dark)');
      const onChange = (event: MediaQueryListEvent) => this.systemPrefersDark.set(event.matches);
      if (typeof mql.addEventListener === 'function') {
        mql.addEventListener('change', onChange);
        this.destroyRef.onDestroy(() => mql.removeEventListener('change', onChange));
      }
    }

    effect(() => {
      const resolved = this.resolvedTheme();
      this.documentRef.documentElement.setAttribute('data-theme', resolved);
      this.documentRef.documentElement.style.colorScheme = resolved;
    });
  }

  toggleLightDark(): void {
    this.setTheme(this.resolvedTheme() === 'dark' ? 'Light' : 'Dark');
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

  private readSystemPrefersDark(): boolean {
    return (
      typeof globalThis.matchMedia === 'function' &&
      globalThis.matchMedia('(prefers-color-scheme: dark)').matches
    );
  }
}
