import { Component, computed, input, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon, type UiIconName } from '../icon/ui-icon';
import type { HandbookCategorizeData } from './handbook.models';

@Component({
  selector: 'll-handbook-categorize-block',
  imports: [TranslatePipe, UiBadge, UiButton, UiIcon],
  host: { class: 'block min-w-0' },
  template: `
    @let cat = data();
    <div
      [id]="'handbook-categorize-' + blockIndex()"
      class="scroll-mt-24 rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 sm:p-6 shadow-2xs space-y-4 text-left"
    >
      <div class="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--color-border)] pb-3">
        <div class="flex items-center gap-3">
          <span class="inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-[var(--color-pastel-sky)] text-[var(--color-info)]">
            <ll-icon [name]="customIcon() ?? 'layout-grid'" [size]="18" />
          </span>
          <div>
            <h3 class="text-lg sm:text-xl font-extrabold text-[var(--color-text-primary)]">
              {{ heading() || ('builder.blockCategorize' | t) }}
            </h3>
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ cat.instruction || ('builder.blockCategorizeDesc' | t) }}
            </p>
          </div>
        </div>

        <div class="flex items-center gap-2">
          @if (isSolved() || checked()) {
            <ll-badge [tone]="isSolved() || score() === cat.items.length ? 'success' : 'primary'">
              {{ isSolved() ? cat.items.length : score() }} / {{ cat.items.length }}
            </ll-badge>
          }
          @if (placedCount() > 0 || isSolved()) {
            <ll-button size="sm" variant="secondary" (clicked)="reset()">
              <ll-icon name="rotate-ccw" [size]="12" />
              {{ 'lesson.retryQuiz' | t }}
            </ll-button>
          }
        </div>
      </div>

      <!-- Unplaced Chips Pool -->
      @if (unplacedIndices().length > 0) {
        <div class="rounded-2xl border border-dashed border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3 space-y-2">
          <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--color-text-muted)]">
            {{ 'builder.categorizePoolHint' | t }}
          </p>
          <div class="flex flex-wrap gap-2">
            @for (itemIdx of unplacedIndices(); track itemIdx) {
              @let item = cat.items[itemIdx];
              <button
                type="button"
                (click)="selectItem(itemIdx)"
                [attr.aria-pressed]="selectedItemIdx() === itemIdx"
                class="inline-flex items-center gap-1.5 rounded-xl border px-3 py-1.5 text-xs sm:text-sm font-bold transition-all cursor-pointer"
                [class]="
                  selectedItemIdx() === itemIdx
                    ? 'border-[var(--color-primary)] bg-[var(--color-primary)] text-white shadow-2xs scale-[1.02]'
                    : 'border-[var(--color-border)] bg-[var(--color-surface-card)] text-[var(--color-text-primary)] hover:border-[var(--color-primary)]'
                "
              >
                <span [attr.lang]="targetLanguage()">{{ item.text }}</span>
              </button>
            }
          </div>
        </div>
      }

      <!-- Category Buckets -->
      <div
        class="grid gap-3"
        [class]="cat.categories.length >= 3 ? 'md:grid-cols-3' : 'md:grid-cols-2'"
      >
        @for (bucket of cat.categories; track $index; let bIdx = $index) {
          <div
            (click)="placeSelectedIn(bIdx)"
            class="rounded-2xl border-2 p-3.5 space-y-2.5 min-h-[110px] transition-all"
            [class]="
              selectedItemIdx() !== null
                ? 'border-dashed border-[var(--color-primary)] bg-[var(--color-primary-soft)]/25 cursor-pointer hover:bg-[var(--color-primary-soft)]/45'
                : 'border-[var(--color-border)] bg-[var(--color-surface-canvas)]'
            "
          >
            <div class="flex items-center justify-between gap-2 pb-1.5 border-b border-[var(--color-border)]">
              <span class="text-xs sm:text-sm font-extrabold text-[var(--color-primary)]">{{ bucket }}</span>
              <ll-badge tone="neutral">{{ itemsInBucket(bIdx).length }}</ll-badge>
            </div>

            <div class="flex flex-wrap gap-1.5">
              @for (itemIdx of itemsInBucket(bIdx); track itemIdx) {
                @let item = cat.items[itemIdx];
                @let isRight = item.categoryIndex === bIdx;
                <button
                  type="button"
                  (click)="$event.stopPropagation(); unplace(itemIdx)"
                  class="inline-flex items-center gap-1.5 rounded-xl border px-2.5 py-1 text-xs font-bold transition-colors cursor-pointer"
                  [class.border-[var(--color-success)]]="(checked() || isSolved()) && isRight"
                  [class.bg-[var(--color-success-soft)]]="(checked() || isSolved()) && isRight"
                  [class.text-[var(--color-success)]]="(checked() || isSolved()) && isRight"
                  [class.border-[var(--color-danger)]]="checked() && !isRight"
                  [class.bg-[var(--color-danger-soft)]]="checked() && !isRight"
                  [class.text-[var(--color-danger)]]="checked() && !isRight"
                  [class.border-[var(--color-border)]]="!checked() && !isSolved()"
                  [class.bg-[var(--color-surface-card)]]="!checked() && !isSolved()"
                  [class.text-[var(--color-text-primary)]]="!checked() && !isSolved()"
                >
                  <span [attr.lang]="targetLanguage()">{{ item.text }}</span>
                  @if (!checked() && !isSolved()) {
                    <ll-icon name="x" [size]="11" class="opacity-60" />
                  }
                </button>
              } @empty {
                <p class="text-[11px] text-[var(--color-text-muted)] py-2">
                  {{ 'builder.categorizeBucketEmpty' | t }}
                </p>
              }
            </div>
          </div>
        }
      </div>

      @if (unplacedIndices().length === 0 && cat.items.length > 0 && !checked() && !isSolved()) {
        <div class="flex justify-end">
          <ll-button size="sm" variant="primary" (clicked)="check()">
            <ll-icon name="check" [size]="14" />
            {{ 'lesson.checkAnswer' | t }}
          </ll-button>
        </div>
      }
    </div>
  `,
})
export class HandbookCategorizeBlock extends HandbookPart {
  readonly data = input.required<HandbookCategorizeData>();
  readonly blockIndex = input(0);
  readonly heading = input<string>('');
  readonly customIcon = input<UiIconName | null>(null);

  protected readonly placements = signal<Readonly<Record<number, number>>>({});
  protected readonly selectedItemIdx = signal<number | null>(null);
  protected readonly checked = signal(false);

  protected readonly isSolved = computed(() =>
    this.state().categorizeSolved.includes(this.blockIndex()),
  );

  private readonly effectivePlacements = computed<Readonly<Record<number, number>>>(() => {
    if (this.isSolved() && Object.keys(this.placements()).length === 0) {
      const solved: Record<number, number> = {};
      this.data().items.forEach((item, idx) => {
        solved[idx] = item.categoryIndex;
      });
      return solved;
    }
    return this.placements();
  });

  protected readonly unplacedIndices = computed(() => {
    const map = this.effectivePlacements();
    return this.data().items.map((_, i) => i).filter((i) => map[i] === undefined);
  });

  protected readonly placedCount = computed(() => Object.keys(this.effectivePlacements()).length);

  protected readonly score = computed(() => {
    const map = this.effectivePlacements();
    return this.data().items.filter((item, idx) => map[idx] === item.categoryIndex).length;
  });

  protected itemsInBucket(bucketIdx: number): readonly number[] {
    const map = this.effectivePlacements();
    return this.data().items.map((_, i) => i).filter((i) => map[i] === bucketIdx);
  }

  protected selectItem(idx: number): void {
    this.selectedItemIdx.set(this.selectedItemIdx() === idx ? null : idx);
  }

  protected placeSelectedIn(bucketIdx: number): void {
    const itemIdx = this.selectedItemIdx();
    if (itemIdx === null) return;
    this.checked.set(false);
    this.placements.update((prev) => ({ ...prev, [itemIdx]: bucketIdx }));
    this.selectedItemIdx.set(null);
  }

  protected unplace(itemIdx: number): void {
    this.checked.set(false);
    this.placements.update((prev) => {
      const next = { ...prev };
      delete next[itemIdx];
      return next;
    });
  }

  protected check(): void {
    this.checked.set(true);
    const items = this.data().items;
    if (items.length > 0 && this.score() === items.length) {
      const idx = this.blockIndex();
      this.updateState(
        (prev) => ({
          ...prev,
          categorizeSolved: prev.categorizeSolved.includes(idx)
            ? prev.categorizeSolved
            : [...prev.categorizeSolved, idx],
        }),
        `handbook-categorize-${idx}`,
      );
    }
  }

  protected reset(): void {
    this.placements.set({});
    this.selectedItemIdx.set(null);
    this.checked.set(false);
    const idx = this.blockIndex();
    if (this.isSolved()) {
      this.updateState(
        (prev) => ({
          ...prev,
          categorizeSolved: prev.categorizeSolved.filter((i) => i !== idx),
        }),
        `handbook-categorize-${idx}`,
      );
    }
  }
}
