import { Component, computed, ElementRef, inject, input, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon } from '../icon/ui-icon';

@Component({
  selector: 'll-hint',
  host: {
    class: 'relative inline-flex',
    '(document:keydown.escape)': 'onEscape()',
    '(document:mousedown)': 'onDocumentMouseDown($event)',
  },
  imports: [TranslatePipe, UiIcon],
  template: `
    @if (hintList().length > 0) {
      <button
        type="button"
        (click)="toggle($event)"
        [attr.aria-expanded]="open()"
        [attr.aria-label]="resolvedLabel()"
        class="inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-bold transition-colors cursor-pointer"
        [class.border-[#F5A623]/60]="open()"
        [class.bg-[var(--color-accent-warm-soft)]]="open()"
        [class.text-[var(--color-accent-warm-text)]]="open()"
        [class.border-[var(--color-border)]]="!open()"
        [class.bg-[var(--color-surface-canvas)]]="!open()"
        [class.text-[var(--color-text-secondary)]]="!open()"
        [class.hover:border-[#F5A623]/50]="!open()"
        [class.hover:bg-[var(--color-accent-warm-soft)]]="!open()"
        [class.hover:text-[var(--color-accent-warm-text)]]="!open()"
      >
        <ll-icon name="lightbulb" [size]="14" class="text-[var(--color-warning)] shrink-0" />
        <span>{{ resolvedLabel() }}</span>
        @if (hintList().length > 1) {
          <span
            class="inline-flex h-4 min-w-4 items-center justify-center rounded-full bg-[#F5A623]/20 px-1 text-[10px] font-extrabold text-[var(--color-accent-warm-text)]"
          >
            {{ hintList().length }}
          </span>
        }
      </button>

      @if (open()) {
        <div
          role="tooltip"
          class="absolute z-40 w-72 sm:w-80 max-w-[calc(100vw-2rem)] rounded-2xl border border-[#F5A623]/40 bg-[var(--color-surface-card)] p-4 shadow-xl text-left space-y-2.5"
          [class.top-full]="position() === 'bottom'"
          [class.mt-2]="position() === 'bottom'"
          [class.bottom-full]="position() === 'top'"
          [class.mb-2]="position() === 'top'"
          [class.left-0]="align() === 'start'"
          [class.right-0]="align() === 'end'"
        >
          <div class="flex items-center justify-between gap-2 pb-1.5 border-b border-[var(--color-border)]">
            <div class="flex items-center gap-1.5 text-xs font-extrabold text-[var(--color-accent-warm-text)]">
              <ll-icon name="lightbulb" [size]="14" class="text-[var(--color-warning)] shrink-0" />
              <span>{{ heading() || resolvedLabel() }}</span>
            </div>
            <button
              type="button"
              (click)="close()"
              [attr.aria-label]="'common.close' | t"
              class="inline-flex h-5 w-5 items-center justify-center rounded-md text-[var(--color-text-secondary)] hover:bg-[var(--color-surface-subtle)] hover:text-[var(--color-text-primary)] cursor-pointer"
            >
              <ll-icon name="x" [size]="12" />
            </button>
          </div>

          @if (hintList().length === 1) {
            <p class="text-xs sm:text-sm leading-relaxed text-[var(--color-text-primary)]">
              {{ hintList()[0] }}
            </p>
          } @else {
            <ul class="space-y-2 text-xs sm:text-sm leading-relaxed text-[var(--color-text-primary)]">
              @for (item of hintList(); track $index) {
                <li class="flex items-start gap-2">
                  <span class="mt-1.5 h-1.5 w-1.5 rounded-full bg-[var(--color-accent-warm)] shrink-0" aria-hidden="true"></span>
                  <span>{{ item }}</span>
                </li>
              }
            </ul>
          }
        </div>
      }
    }
  `,
})
export class UiHint {
  private readonly hostRef = inject(ElementRef<HTMLElement>);

  readonly text = input<string | null>(null);
  readonly items = input<readonly string[]>([]);
  readonly label = input<string | null>(null);
  readonly heading = input<string | null>(null);
  readonly align = input<'start' | 'end'>('start');
  readonly position = input<'bottom' | 'top'>('bottom');

  readonly opened = output<void>();

  protected readonly open = signal(false);

  protected readonly hintList = computed<readonly string[]>(() => {
    const out: string[] = [];
    const single = this.text()?.trim();
    if (single) {
      out.push(single);
    }
    for (const entry of this.items()) {
      const trimmed = entry?.trim();
      if (trimmed) {
        out.push(trimmed);
      }
    }
    return out;
  });

  protected readonly resolvedLabel = computed(() => this.label()?.trim() || 'Hint');

  protected toggle(event: MouseEvent): void {
    event.stopPropagation();
    const next = !this.open();
    this.open.set(next);
    if (next) {
      this.opened.emit();
    }
  }

  protected close(): void {
    this.open.set(false);
  }

  protected onEscape(): void {
    if (this.open()) {
      this.open.set(false);
    }
  }

  protected onDocumentMouseDown(event: MouseEvent): void {
    if (!this.open()) return;
    const target = event.target as Node | null;
    if (target && !this.hostRef.nativeElement.contains(target)) {
      this.open.set(false);
    }
  }
}
