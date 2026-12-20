import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, signal } from '@angular/core';
import { parseHandbookJson, parseProgressState } from '../../shared/ui/lesson-handbook/handbook.models';
import { findNextIncompleteExerciseAnchor, prepareHandbook } from '../../shared/ui/lesson-handbook/handbook-progress';
import type { LessonAttempt } from './lesson-progress-writer';
import type { PublishedLessonDto } from '../../core/content/course.models';

const MOBILE_CLOSE_MS = 40;
const SCROLL_GRACE_MS = 1200;
const POSITION_DELAY_MS = 450;
const RENDER_DELAY_MS = 100;
const FLUSH_THRESHOLD_SEC = 30;
const IDLE_TIMEOUT_MS = 5 * 60 * 1000;
const MS_PER_SECOND = 1000;

export class LessonActivity {
  private start = 0;
  private activeUntil = 0;
  private elapsed = 0;

  interact(now = Date.now()) {
    this.pause(now);
    this.start = now;
    this.activeUntil = now + IDLE_TIMEOUT_MS;
  }

  pause(now = Date.now()) {
    this.elapsed += Math.max(0, Math.min(now, this.activeUntil) - this.start);
    this.start = now;
    this.activeUntil = now;
  }

  take(now = Date.now()) {
    const until = this.activeUntil;
    this.pause(now);
    this.activeUntil = until;
    const seconds = Math.floor(this.elapsed / MS_PER_SECOND);
    this.elapsed -= seconds * MS_PER_SECOND;
    return seconds;
  }
}

export class LessonViewport {
  readonly resumedFromAnchor = signal<string | null>(null);
  readonly activeOutlineId = signal<string | null>(null);
  readonly mobileOutlineOpen = signal(false);
  private readonly document = inject(DOCUMENT);
  private attempt?: LessonAttempt;
  private clock = new LessonActivity();
  private positionSyncTimer: ReturnType<typeof setTimeout> | null = null;
  private resumeTimer: ReturnType<typeof setTimeout> | null = null;
  private mobileTimer?: ReturnType<typeof setTimeout>;
  private rendering?: MutationObserver;
  private sectionObserver: IntersectionObserver | null = null;
  private lastTrackedSectionId: string | null = null;
  private lastSentSectionId: string | null = null;
  private highlightTimer: ReturnType<typeof setTimeout> | null = null;
  private highlightedEl: HTMLElement | null = null;
  private suppressObserverUntil = 0;
  private userHasScrolled = false;

  constructor() {
    const controller = new AbortController();
    const options = { passive: true, signal: controller.signal };
    const win = this.document.defaultView;
    const interact = () => {
      if (this.document.visibilityState === 'visible') this.clock.interact();
    };
    const scroll = () => {
      interact();
      if (Date.now() >= this.suppressObserverUntil) this.userHasScrolled = true;
    };
    const hide = () => { this.clock.pause(); this.flush(); };
    win?.addEventListener('pointerdown', interact, options);
    win?.addEventListener('keydown', interact, options);
    win?.addEventListener('scroll', scroll, options);
    win?.addEventListener('pagehide', hide, options);
    this.document.getElementById('main-content')?.addEventListener('scroll', scroll, options);
    this.document.addEventListener('visibilitychange', () => {
      if (this.document.visibilityState === 'hidden') hide();
      else interact();
    }, options);
    const timer = setInterval(() => this.flush(), FLUSH_THRESHOLD_SEC * MS_PER_SECOND);
    inject(DestroyRef).onDestroy(() => {
      this.isDestroyed = true;
      controller.abort();
      clearInterval(timer);
      this.detach();
    });
  }

  attach(attempt: LessonAttempt, lesson: PublishedLessonDto, hb: ReturnType<typeof parseHandbookJson>, fragment: string | null) {
    this.attempt = attempt;
    this.clock = new LessonActivity();
    if (this.document.visibilityState === 'visible') this.clock.interact();
    const target = this.resolveResumeAnchor(lesson, hb, fragment);
    const isResume = Boolean(target) && (!fragment || fragment.trim() === lesson.progress?.lastSectionId);
    const ready = () => {
      this.rendering?.disconnect();
      this.scheduleSectionObserver(lesson.id);
      if (target) this.scheduleResumeScroll(target, isResume, RENDER_DELAY_MS, true);
    };
    if (hb && !this.document.querySelector('ll-lesson-handbook')) {
      this.rendering = new MutationObserver(() => {
        if (this.document.querySelector('ll-lesson-handbook')) ready();
      });
      this.rendering.observe(this.document.body, { childList: true, subtree: true });
    } else ready();
  }

  detach() {
    this.flush();
    this.attempt = undefined;
    this.rendering?.disconnect();
    this.sectionObserver?.disconnect();
    clearTimeout(this.mobileTimer);
    if (this.sectionObserverTimer !== null) clearTimeout(this.sectionObserverTimer);
    if (this.positionSyncTimer !== null) clearTimeout(this.positionSyncTimer);
    if (this.resumeTimer !== null) clearTimeout(this.resumeTimer);
    if (this.highlightTimer !== null) clearTimeout(this.highlightTimer);
    this.highlightedEl?.classList.remove('ll-exercise-highlight');
    this.highlightedEl = null;
    this.lastSentSectionId = this.lastTrackedSectionId = null;
    this.userHasScrolled = false;
    this.activeOutlineId.set(null);
    this.mobileOutlineOpen.set(false);
    this.resumedFromAnchor.set(null);
  }

  private flush() {
    if (!this.attempt) return;
    this.attempt.leave(this.clock.take(), this.lastTrackedSectionId !== this.lastSentSectionId ? this.lastTrackedSectionId : null);
    this.lastSentSectionId = this.lastTrackedSectionId;
  }

  capture(anchor?: string | null) {
    if (anchor) {
      this.activeOutlineId.set(anchor);
      this.recordCurrentAnchor(anchor);
      this.lastSentSectionId = anchor;
    }
    return { lastSectionId: this.lastTrackedSectionId, seconds: this.clock.take() };
  }

  scrollToAnchor(elementId: string): void {
    const wasMobileOpen = this.mobileOutlineOpen();
    this.suppressObserverUntil = Date.now() + SCROLL_GRACE_MS;
    this.activeOutlineId.set(elementId);
    this.mobileOutlineOpen.set(false);
    this.recordCurrentAnchor(elementId);
    this.schedulePositionSync();

    const doScroll = () => {
      const el = this.document.getElementById(elementId);
      el?.scrollIntoView({ behavior: this.scrollBehavior, block: 'start' });
    };

    if (wasMobileOpen) {
      this.mobileTimer = setTimeout(doScroll, MOBILE_CLOSE_MS);
    } else {
      doScroll();
    }
  }

  private get scrollBehavior(): ScrollBehavior {
    return this.document.defaultView?.matchMedia?.('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth';
  }

  scrollToTop(): void {
    this.resumedFromAnchor.set(null);
    this.suppressObserverUntil = Date.now() + SCROLL_GRACE_MS;
    const main = this.document.getElementById('main-content');
    if (main && main.scrollHeight > main.clientHeight) {
      main.scrollTo({ top: 0, behavior: this.scrollBehavior });
    } else {
      this.document.defaultView?.scrollTo({ top: 0, behavior: this.scrollBehavior });
    }
  }

  dismissResumedBanner(): void {
    this.resumedFromAnchor.set(null);
  }

  recordCurrentAnchor(anchorId: string): void {
    const currentLessonId = this.attempt?.owner.lessonId;
    if (!currentLessonId || !anchorId) return;
    this.lastTrackedSectionId = anchorId;
    try {
      this.document.defaultView?.localStorage?.setItem(
        `langlab:lesson-pos:${this.attempt?.owner.userId}:${currentLessonId}`,
        anchorId,
      );
    } catch {
      // Ignore storage quota or private-mode restrictions
    }
  }

  private readLocalAnchor(lessonId: string): string | null {
    try {
      const value = this.document.defaultView?.localStorage?.getItem(
        `langlab:lesson-pos:${this.attempt?.owner.userId}:${lessonId}`,
      );
      return value && value.trim().length > 0 ? value.trim() : null;
    } catch {
      return null;
    }
  }

  private clearLocalAnchor(lessonId: string): void {
    try {
      this.document.defaultView?.localStorage?.removeItem(
        `langlab:lesson-pos:${this.attempt?.owner.userId}:${lessonId}`,
      );
    } catch {
      // Ignore storage restrictions
    }
  }

  scrollToExercise(anchorId: string, delayMs = 450): void {
    if (!anchorId) return;
    this.suppressObserverUntil = Date.now() + SCROLL_GRACE_MS;
    this.activeOutlineId.set(this.outlineAnchorFor(anchorId));
    this.recordCurrentAnchor(anchorId);
    this.scheduleResumeScroll(anchorId, false, delayMs, true);
  }

  private outlineAnchorFor(anchorId: string): string {
    if (anchorId.startsWith('handbook-gap-') || anchorId.startsWith('handbook-translation-')) {
      return 'handbook-practice';
    }
    if (anchorId.startsWith('handbook-game-')) {
      return 'handbook-games';
    }
    if (anchorId.startsWith('handbook-quiz-')) {
      return 'handbook-quiz';
    }
    return anchorId;
  }

  private highlightElement(el: HTMLElement): void {
    if (this.highlightTimer !== null) clearTimeout(this.highlightTimer);
    this.highlightedEl?.classList.remove('ll-exercise-highlight');
    this.highlightedEl = el;
    el.classList.add('ll-exercise-highlight');
    this.highlightTimer = setTimeout(() => {
      this.highlightedEl?.classList.remove('ll-exercise-highlight');
      this.highlightedEl = null;
      this.highlightTimer = null;
    }, 2200);
  }

  private resolveResumeAnchor(
    lesson: { id: string; progress: { progressPercent: number; isCompleted: boolean; stateJson: string; lastSectionId?: string | null } | null },
    hb: ReturnType<typeof parseHandbookJson>,
    fragment: string | null,
  ): string | null {
    if (fragment && fragment.trim().length > 0 && fragment.trim() !== lesson.progress?.lastSectionId) {
      return fragment.trim();
    }

    const progress = lesson.progress;
    const parsedState = parseProgressState(progress?.stateJson);
    if (!progress) {
      this.clearLocalAnchor(lesson.id);
      return null;
    }

    const hasStarted =
      progress.progressPercent > 0 ||
      Boolean(progress.lastSectionId) ||
      parsedState.completedSections.length > 0 ||
      parsedState.studiedWords.length > 0 ||
      Object.keys(parsedState.quizAnswers).length > 0 ||
      parsedState.gapSolved.length > 0 ||
      parsedState.translationSolved.length > 0 ||
      parsedState.checklistDone.length > 0 ||
      parsedState.missionText.trim().length > 0 ||
      parsedState.missionCriteria.length > 0 ||
      parsedState.matchGameDone ||
      parsedState.sentenceGameDone ||
      Boolean(parsedState.lastAnchorId);

    if (!hasStarted || progress.isCompleted) {
      return null;
    }

    // Exercise-anchored resume: always jump directly to the first incomplete exercise
    if (hb) {
      const prepared = prepareHandbook(hb);
      const nextExercise = findNextIncompleteExerciseAnchor(prepared, parsedState);
      if (nextExercise) {
        return nextExercise;
      }

      const completedSet = new Set(parsedState.completedSections);
      const firstIncompleteSection = hb.sections.find((s) => !completedSet.has(s.id));
      if (firstIncompleteSection) {
        return `handbook-${firstIncompleteSection.id}`;
      }
    }

    return this.normalizeAnchorId(
      progress.lastSectionId ?? parsedState.lastAnchorId ?? this.readLocalAnchor(lesson.id),
      hb,
    );
  }

  private normalizeAnchorId(
    raw: string | null | undefined,
    hb: ReturnType<typeof parseHandbookJson>,
  ): string | null {
    if (!raw || raw.trim().length === 0) {
      return null;
    }
    const trimmed = raw.trim();
    if (trimmed.startsWith('handbook-')) {
      return trimmed;
    }
    if (hb?.sections.some((s) => s.id === trimmed)) {
      return `handbook-${trimmed}`;
    }
    return trimmed;
  }

  private schedulePositionSync(): void {
    if (this.positionSyncTimer !== null) {
      clearTimeout(this.positionSyncTimer);
    }
    this.positionSyncTimer = setTimeout(() => {
      this.positionSyncTimer = null;
      this.flush();
    }, POSITION_DELAY_MS);
  }

  private scheduleResumeScroll(
    anchorId: string,
    showBanner: boolean,
    delayMs = RENDER_DELAY_MS,
    smooth = false,
  ): void {
    if (this.resumeTimer !== null) {
      clearTimeout(this.resumeTimer);
    }
    this.suppressObserverUntil = Date.now() + SCROLL_GRACE_MS;

    let attempts = 0;
    const tryScroll = () => {
      const el =
        this.document.getElementById(anchorId) ??
        (attempts >= 4 ? this.document.getElementById(this.outlineAnchorFor(anchorId)) : null);
      if (!el) {
        if (attempts < 4) {
          attempts++;
          this.resumeTimer = setTimeout(tryScroll, 80);
        }
        return;
      }
      this.activeOutlineId.set(this.outlineAnchorFor(anchorId));
      this.lastTrackedSectionId = anchorId;
      this.lastSentSectionId = anchorId;
      const isExerciseCard =
        anchorId.startsWith('handbook-gap-') ||
        anchorId.startsWith('handbook-translation-') ||
        anchorId.startsWith('handbook-quiz-') ||
        anchorId.startsWith('handbook-game-');
      el.scrollIntoView({
        behavior: smooth ? this.scrollBehavior : 'auto',
        block: isExerciseCard ? 'center' : 'start',
      });
      if (isExerciseCard || anchorId === 'handbook-mission') {
        this.highlightElement(el);
      }
      if (showBanner) {
        this.resumedFromAnchor.set(anchorId);
      }
    };

    this.resumeTimer = setTimeout(tryScroll, delayMs);
  }

  private sectionObserverTimer: ReturnType<typeof setTimeout> | null = null;
  private isDestroyed = false;

  private scheduleSectionObserver(lessonId: string): void {
    if (this.sectionObserverTimer !== null) {
      clearTimeout(this.sectionObserverTimer);
      this.sectionObserverTimer = null;
    }
    this.sectionObserver?.disconnect();
    this.sectionObserver = null;

    const win = this.document.defaultView;
    if (!win || typeof win.IntersectionObserver === 'undefined') {
      return;
    }

    this.sectionObserverTimer = setTimeout(() => {
      this.sectionObserverTimer = null;
      if (this.isDestroyed || this.attempt?.owner.lessonId !== lessonId) return;
      const targets = Array.from(this.document.querySelectorAll<HTMLElement>('[id^="handbook-"]'));
      if (targets.length === 0) return;

      const rootEl = this.document.getElementById('main-content');
      const useMainRoot = Boolean(rootEl && rootEl.scrollHeight > rootEl.clientHeight);

      this.sectionObserver = new win.IntersectionObserver(
        (entries) => {
          if (this.attempt?.owner.lessonId !== lessonId || !this.userHasScrolled || Date.now() < this.suppressObserverUntil) {
            return;
          }
          const visible = entries
            .filter((e) => e.isIntersecting && e.target.id)
            .sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top);
          if (visible.length > 0) {
            const topId = visible[0].target.id;
            this.activeOutlineId.set(topId);
          }
        },
        {
          root: useMainRoot ? rootEl : null,
          rootMargin: '-12% 0px -65% 0px',
          threshold: 0,
        },
      );

      for (const el of targets) {
        this.sectionObserver.observe(el);
      }
    }, RENDER_DELAY_MS);
  }
}
