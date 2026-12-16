import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SessionLocale } from './session-locale';
import { inject, Service, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore, UiLocale } from '../i18n/i18n.store';
import { OfflineSessionCache } from '../offline/offline-session-cache';
import { PatchUserProfileDto, ProfileApiService, UserProfileDto } from '../profile/profile-api.service';
import { SessionStore } from './session.store';

function asLocale(value: string): UiLocale {
  return value?.trim().toLowerCase() === 'en' ? 'en' : 'uk';
}

@Service()
export class SessionProfile {
  private readonly session = inject(SessionStore);
  private readonly api = inject(ProfileApiService);
  private readonly offline = inject(OfflineSessionCache);
  private readonly i18n = inject(I18nStore);
  private tail?: Promise<void>;
  private revision = 0;
  private confirmed = asLocale(this.session.user()?.uiLocale ?? this.i18n.locale());
  private readonly locale = inject(SessionLocale);
  readonly failedLocale = this.locale.failedLocale;
  readonly savedLocale = signal<{ locale: UiLocale; version: number } | null>(null);

  constructor() {
    this.locale.resetProfile.pipe(takeUntilDestroyed()).subscribe(locale => {
      this.tail = undefined;
      this.revision++;
      this.savedLocale.set(null);
      this.confirmed = locale;
    });
  }

  private applyLocale(locale: UiLocale): void {
    this.i18n.setLocale(locale);
    this.session.patchUserUiLocale(locale);
  }

  private snapshot(): void {
    const user = this.session.user();
    if (user && this.session.hasOfflineAccess()) void this.offline.saveOfflineSessionSnapshot(user);
  }

  // A full profile PATCH and a locale PUT both advance the optimistic profile version.
  private enqueue<T>(write: () => Promise<T>): Promise<T> {
    const result = this.tail ? this.tail.then(write) : write();
    const tail = result.then(() => undefined, () => undefined);
    this.tail = tail;
    void tail.then(() => { if (this.tail === tail) this.tail = undefined; });
    return result;
  }

  async changeUiLocale(locale: UiLocale): Promise<void> {
    const generation = this.session.sessionGeneration();
    const revision = ++this.revision;
    this.failedLocale.set(null);
    const loaded = this.i18n.setLocale(locale);
    if (this.i18n.locale() !== locale) {
      if (!await loaded || revision !== this.revision || generation !== this.session.sessionGeneration()) return;
    }
    this.session.patchUserUiLocale(locale);
    if (this.session.mode() !== 'online') {
      this.confirmed = locale;
      this.snapshot();
      return Promise.resolve();
    }
    return this.enqueue(async () => {
      if (generation !== this.session.sessionGeneration()) return;
      try {
        const saved = await firstValueFrom(this.api.updateUiLocale(locale));
        if (generation !== this.session.sessionGeneration()) return;
        this.confirmed = asLocale(saved.uiLocale);
        this.savedLocale.set({ locale: this.confirmed, version: saved.profileVersion });
        if (revision === this.revision) this.applyLocale(this.confirmed);
      } catch {
        if (generation !== this.session.sessionGeneration() || revision !== this.revision) return;
        this.applyLocale(this.confirmed);
        this.failedLocale.set(locale);
      }
      if (revision === this.revision) this.snapshot();
    });
  }

  async read(): Promise<UserProfileDto | null> {
    const generation = this.session.sessionGeneration();
    while (generation === this.session.sessionGeneration()) {
      if (this.tail) await this.tail;
      if (generation !== this.session.sessionGeneration()) return null;
      const revision = this.revision;
      const profile = await firstValueFrom(this.api.getProfile());
      if (generation !== this.session.sessionGeneration() || profile.userId !== this.session.user()?.id) return null;
      if (revision === this.revision && !this.tail) return profile;
    }
    return null;
  }

  save(payload: PatchUserProfileDto): Promise<UserProfileDto | null> {
    const generation = this.session.sessionGeneration();
    const revision = ++this.revision;
    return this.enqueue(async () => {
      if (generation !== this.session.sessionGeneration()) return null;
      const updated = await firstValueFrom(this.api.patchProfile(payload));
      const user = this.session.user();
      if (generation !== this.session.sessionGeneration() || updated.userId !== user?.id || !user) return null;
      this.confirmed = asLocale(updated.uiLocale);
      this.session.updateUser({
        ...user,
        displayName: updated.displayName,
        activeTargetLanguage: updated.activeTargetLanguage,
        onboardingCompleted: payload.completeOnboarding || user.onboardingCompleted,
      });
      if (revision === this.revision) {
        this.applyLocale(this.confirmed);
        this.failedLocale.set(null);
      }
      this.snapshot();
      return updated;
    });
  }
}
