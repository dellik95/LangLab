import { DOCUMENT } from '@angular/common';
import { Component, effect, inject, signal, untracked } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { firstValueFrom, catchError, of } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionCoordinator } from '../../core/session/session-coordinator.service';
import { SessionStore } from '../../core/session/session.store';
import { UiAppShell } from '../../shared/ui/shell';
import { UiIcon, UiLink } from '../../shared/ui';
import { WordContextMenuService } from '../../shared/ui/word-context-menu/word-context-menu.service';

@Component({
  selector: 'll-student-shell',
  host: {
    '(contextmenu)': 'onHostContextMenu($event)',
  },
  imports: [RouterLink, RouterLinkActive, TranslatePipe, UiAppShell, UiIcon, UiLink],
  templateUrl: './student-shell.html',
})
export class StudentShell {
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly wordContextMenu = inject(WordContextMenuService);
  private readonly sessionCoordinator = inject(SessionCoordinator);
  protected readonly sessionStore = inject(SessionStore);
  protected readonly progressStore = inject(StudentProgressStore);
  protected readonly offlineStorage = inject(OfflineStorageService);
  protected readonly searchQuery = signal('');

  constructor() {
    effect(() => {
      const user = this.sessionStore.user();
      if (user) {
        void this.progressStore.loadRewards(user.activeTargetLanguage);
        if (this.sessionStore.hasOfflineAccess()) {
          void this.offlineStorage.hydrateIndex(user.id);
        }
      } else {
        this.progressStore.reset();
      }
    });

    // Auto-reconnect & flush queued offline actions when network returns for Pro+ subscribers
    effect(() => {
      const online = this.offlineStorage.isOnline();
      const user = this.sessionStore.user();
      if (!online || !user || !this.sessionStore.hasOfflineAccess()) {
        return;
      }

      const wasOfflineSession = this.sessionStore.isOfflineSession();
      const pending = this.offlineStorage.pendingSyncCount();
      if (wasOfflineSession || (pending > 0 && !this.offlineStorage.lastSyncError())) {
        untracked(() => void this.reconnectAndSync(user.id, user.activeTargetLanguage, wasOfflineSession));
      }
    });
  }

  protected async triggerManualSync(): Promise<void> {
    const user = this.sessionStore.user();
    if (!user || !this.sessionStore.hasOfflineAccess() || !this.offlineStorage.isOnline()) {
      return;
    }
    await this.reconnectAndSync(user.id, user.activeTargetLanguage, this.sessionStore.isOfflineSession());
  }

  private async reconnectAndSync(
    userId: string,
    targetLanguage: string,
    needsAuthRefresh: boolean,
  ): Promise<void> {
    const generation = this.sessionStore.sessionGeneration();
    const current = () => this.sessionStore.sessionGeneration() === generation &&
      this.sessionStore.user()?.id === userId && this.sessionStore.hasOfflineAccess() &&
      this.sessionStore.mode() === 'online';
    if (needsAuthRefresh) {
      await firstValueFrom(this.sessionCoordinator.refreshSingleFlight().pipe(catchError(() => of(null))));
    }

    if (!current()) return;

    const report = await this.offlineStorage.syncPendingActions(userId);
    if (!current()) return;
    if (report && report.appliedCount > 0) {
      void this.progressStore.loadDashboard(targetLanguage);
    } else if (needsAuthRefresh) {
      void this.progressStore.loadRewards(targetLanguage);
    }
  }

  protected onHostContextMenu(event: MouseEvent): void {
    const target = event.target as HTMLElement | null;
    if (!target || !this.sessionStore.isAuthenticated()) {
      return;
    }

    if (
      target.closest(
        'll-lesson-handbook table, ll-interactive-text, input, textarea, select, [contenteditable="true"], ll-word-context-menu, [role="dialog"], nav, header',
      )
    ) {
      return;
    }

    const activeLang = (this.sessionStore.user()?.activeTargetLanguage ?? 'es').toLowerCase();
    const langHost = target.closest<HTMLElement>('[lang]');
    const langCode = langHost?.getAttribute('lang')?.trim().toLowerCase() ?? '';
    const insideTargetLang =
      Boolean(langHost) && (langCode === activeLang || langCode.startsWith(`${activeLang}-`));

    const word = this.wordContextMenu.extractWordFromEvent(event, this.document);
    if (!word) {
      return;
    }

    if (!insideTargetLang || !this.wordContextMenu.isTargetLanguageText(word, activeLang)) {
      return;
    }

    event.preventDefault();
    const lessonMatch = this.router.url.match(/\/app\/lessons\/([^/?#]+)/);
    const contextHost = langHost ?? target.closest<HTMLElement>('p, td, li, div') ?? target;
    const contextSentence = (contextHost.textContent ?? word).replace(/\s+/g, ' ').trim().slice(0, 240);

    this.wordContextMenu.open({
      word,
      targetLanguage: activeLang,
      contextSentence,
      lessonId: lessonMatch?.[1] ?? null,
      x: event.clientX,
      y: event.clientY,
    }, target);
  }

  protected onSearchInput(event: Event): void {
    this.searchQuery.set((event.target as HTMLInputElement).value);
  }

  protected clearSearch(): void {
    this.searchQuery.set('');
  }

  protected onSearchSubmit(event: Event): void {
    event.preventDefault();
    const query = this.searchQuery().trim();
    void this.router.navigate(['/app/courses'], {
      queryParams: { q: query || null },
    });
  }
}
