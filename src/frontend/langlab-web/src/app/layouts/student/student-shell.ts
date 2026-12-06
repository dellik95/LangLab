import { DOCUMENT } from '@angular/common';
import { Component, effect, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { UiAppShell, UiIcon, UiLink, UiWordContextMenu, WordContextMenuService } from '../../shared/ui';

@Component({
  selector: 'll-student-shell',
  host: {
    '(contextmenu)': 'onHostContextMenu($event)',
  },
  imports: [RouterLink, RouterLinkActive, TranslatePipe, UiAppShell, UiIcon, UiLink, UiWordContextMenu],
  templateUrl: './student-shell.html',
})
export class StudentShell {
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly wordContextMenu = inject(WordContextMenuService);
  protected readonly sessionStore = inject(SessionStore);
  protected readonly progressStore = inject(StudentProgressStore);
  protected readonly searchQuery = signal('');

  constructor() {
    effect(() => {
      const user = this.sessionStore.user();
      if (user) {
        void this.progressStore.loadRewards(user.activeTargetLanguage);
      } else {
        this.progressStore.reset();
      }
    });
  }

  protected onHostContextMenu(event: MouseEvent): void {
    const target = event.target as HTMLElement | null;
    if (!target || !this.sessionStore.isAuthenticated()) {
      return;
    }

    // Preserve native browser context menu for editable controls
    if (target.closest('input, textarea, select, [contenteditable="true"]')) {
      return;
    }

    // Match any element tagged with a target language (e.g., lang="es", ll-target-text, ll-interactive-text)
    const activeLang = (this.sessionStore.user()?.activeTargetLanguage ?? 'es').toLowerCase();
    const langHost = target.closest<HTMLElement>('[lang]');
    const langCode = langHost?.getAttribute('lang')?.trim().toLowerCase() ?? '';
    if (!langHost || !langCode || (langCode !== activeLang && !langCode.startsWith(`${activeLang}-`))) {
      return;
    }

    const word = this.wordContextMenu.extractWordFromEvent(event, this.document);
    if (!word) {
      return;
    }

    event.preventDefault();
    const lessonMatch = this.router.url.match(/\/app\/lessons\/([^/?#]+)/);
    const contextSentence = (langHost.textContent ?? word).replace(/\s+/g, ' ').trim().slice(0, 240);

    this.wordContextMenu.open({
      word,
      targetLanguage: activeLang,
      contextSentence,
      lessonId: lessonMatch?.[1] ?? null,
      x: event.clientX,
      y: event.clientY,
    });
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
