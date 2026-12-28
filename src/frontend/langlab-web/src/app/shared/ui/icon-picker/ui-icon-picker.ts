import { Component, computed, ElementRef, inject, input, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon, type UiIconName } from '../icon/ui-icon';

export interface IconPickerOption {
  readonly value: UiIconName;
  readonly label: string;
  readonly keywords: string;
}

export const ICON_PICKER_OPTIONS: readonly IconPickerOption[] = [
  { value: 'book-open', label: 'Book / Theory', keywords: 'book theory read lesson книга теорія читання' },
  { value: 'sparkles', label: 'Sparkles / Vocabulary', keywords: 'sparkles vocab words magic словник слова' },
  { value: 'layers', label: 'Layers / Table', keywords: 'layers table grammar grid таблиця граматика' },
  { value: 'lightbulb', label: 'Lightbulb / Tip', keywords: 'tip idea hint bulb порада підказка ідея' },
  { value: 'message', label: 'Message / Dialogue', keywords: 'dialogue chat speech message діалог розмова' },
  { value: 'volume', label: 'Audio / Pronunciation', keywords: 'audio sound voice speak аудіо вимова звук' },
  { value: 'globe', label: 'Globe / Culture', keywords: 'globe culture world language культура мова світ' },
  { value: 'image', label: 'Image / Media', keywords: 'image photo picture media фото зображення медіа' },
  { value: 'play', label: 'Play / Listening', keywords: 'play audio video listen слухати відтворити' },
  { value: 'target', label: 'Target / Practice', keywords: 'target practice goal exercise практика ціль вправа' },
  { value: 'check-circle', label: 'Check / Quiz', keywords: 'check quiz test true false квіз тест перевірка' },
  { value: 'bolt', label: 'Bolt / Blitz', keywords: 'bolt fast blitz lightning бліц швидко блискавка' },
  { value: 'layout-grid', label: 'Grid / Sort', keywords: 'grid sort categorize boxes сортування категорії' },
  { value: 'list', label: 'List / Accordion', keywords: 'list accordion faq items список акордеон' },
  { value: 'file-text', label: 'Checklist / Notes', keywords: 'file text checklist notes чеклист нотатки' },
  { value: 'rocket', label: 'Rocket / Mission', keywords: 'rocket mission launch task місія завдання' },
  { value: 'award', label: 'Award / Games', keywords: 'award trophy game medal ігри нагорода' },
  { value: 'trophy', label: 'Trophy / Challenge', keywords: 'trophy challenge winner кубок виклик' },
  { value: 'crown', label: 'Crown / Mastery', keywords: 'crown mastery pro корона майстерність' },
  { value: 'flame', label: 'Flame / Streak', keywords: 'flame fire streak hot вогонь серія' },
  { value: 'compass', label: 'Compass / Guide', keywords: 'compass guide travel map компас гід подорож' },
  { value: 'map', label: 'Map / Context', keywords: 'map location place карта локація' },
  { value: 'alert-triangle', label: 'Warning / Attention', keywords: 'warning alert caution danger увага попередження' },
  { value: 'info', label: 'Info / Note', keywords: 'info note detail інфо примітка' },
  { value: 'flag', label: 'Flag / Milestone', keywords: 'flag milestone mark прапор етап' },
  { value: 'clock', label: 'Clock / Time', keywords: 'clock time timer minutes час годинник' },
  { value: 'calendar', label: 'Calendar / Schedule', keywords: 'calendar schedule date календар розклад' },
  { value: 'users', label: 'Users / Roleplay', keywords: 'users people pair team люди рольова' },
  { value: 'edit', label: 'Edit / Writing', keywords: 'edit write pen pencil письмо редагувати' },
  { value: 'sliders', label: 'Sliders / Structure', keywords: 'sliders divider settings розділювач структура' },
  { value: 'shield', label: 'Shield / Rule', keywords: 'shield rule grammar щит правило' },
  { value: 'key', label: 'Key / Keyword', keywords: 'key hint secret ключ підказка' },
  { value: 'book', label: 'Dictionary', keywords: 'dictionary book reference словник довідник' },
  { value: 'bot', label: 'AI / Assistant', keywords: 'ai bot assistant помічник' },
  { value: 'cloud-ai', label: 'AI Spark', keywords: 'cloud ai smart розумний' },
  { value: 'home', label: 'Home / Intro', keywords: 'home start intro початок вступ' },
];

@Component({
  selector: 'll-icon-picker',
  imports: [UiIcon, TranslatePipe],
  host: {
    class: 'block relative',
    '(document:click)': 'onDocumentClick($event)',
    '(document:keydown.escape)': 'open.set(false)',
  },
  template: `
    <button
      type="button"
      [attr.id]="inputId() || null"
      [attr.aria-haspopup]="'listbox'"
      [attr.aria-expanded]="open()"
      (click)="toggle($event)"
      class="w-full flex items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-2.5 py-2 text-xs font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-primary)]/60 focus-visible:outline-2 focus-visible:outline-[var(--color-primary)] transition-colors cursor-pointer"
    >
      <span class="flex items-center gap-2 min-w-0">
        @if (selectedOption(); as opt) {
          <span class="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-lg bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]">
            <ll-icon [name]="opt.value" [size]="14" />
          </span>
          <span class="truncate">{{ opt.label }}</span>
        } @else {
          <span class="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-lg border border-dashed border-[var(--color-border)] text-[var(--color-text-muted)]">
            <ll-icon name="sparkles" [size]="12" />
          </span>
          <span class="truncate text-[var(--color-text-secondary)]">
            {{ placeholderKey() | t }}
          </span>
        }
      </span>
      <ll-icon
        name="chevron-down"
        [size]="14"
        class="shrink-0 text-[var(--color-text-secondary)] transition-transform"
        [class.rotate-180]="open()"
      />
    </button>

    @if (open()) {
      <div
        role="listbox"
        [attr.aria-label]="placeholderKey() | t"
        class="absolute left-0 right-0 z-40 mt-1.5 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-2 shadow-xl space-y-2"
      >
        <input
          type="search"
          [value]="query()"
          (input)="query.set($any($event.target).value)"
          [placeholder]="'common.search' | t"
          [attr.aria-label]="'common.search' | t"
          class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-2.5 py-1.5 text-xs text-[var(--color-text-primary)] focus:border-[var(--color-primary)] focus:outline-none"
        />

        <div class="max-h-56 overflow-y-auto overscroll-contain space-y-0.5 pr-0.5">
          @if (allowClear()) {
            <button
              type="button"
              role="option"
              [attr.aria-selected]="!value()"
              (click)="choose(null)"
              class="w-full flex items-center gap-2 rounded-xl px-2 py-1.5 text-xs font-semibold text-left transition-colors cursor-pointer"
              [class]="
                !value()
                  ? 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]'
                  : 'text-[var(--color-text-secondary)] hover:bg-[var(--color-surface-canvas)]'
              "
            >
              <span class="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-lg border border-dashed border-[var(--color-border)]">
                <ll-icon name="x" [size]="12" />
              </span>
              <span class="truncate">{{ placeholderKey() | t }}</span>
            </button>
          }

          @for (opt of filteredOptions(); track opt.value) {
            <button
              type="button"
              role="option"
              [attr.aria-selected]="value() === opt.value"
              (click)="choose(opt.value)"
              class="w-full flex items-center gap-2 rounded-xl px-2 py-1.5 text-xs font-semibold text-left transition-colors cursor-pointer"
              [class]="
                value() === opt.value
                  ? 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]'
                  : 'text-[var(--color-text-primary)] hover:bg-[var(--color-surface-canvas)]'
              "
            >
              <span class="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-lg bg-[var(--color-surface-canvas)] border border-[var(--color-border)] text-[var(--color-primary)]">
                <ll-icon [name]="opt.value" [size]="14" />
              </span>
              <span class="truncate">{{ opt.label }}</span>
            </button>
          } @empty {
            <p class="py-3 text-center text-[11px] text-[var(--color-text-muted)]">
              {{ 'common.noResults' | t }}
            </p>
          }
        </div>
      </div>
    }
  `,
})
export class UiIconPicker {
  private readonly host = inject(ElementRef<HTMLElement>);

  readonly value = input<string | null>(null);
  readonly inputId = input<string>('');
  readonly allowClear = input<boolean>(true);
  readonly placeholderKey = input<string>('builder.iconDefault');
  readonly valueChange = output<UiIconName | null>();

  protected readonly open = signal(false);
  protected readonly query = signal('');

  protected readonly selectedOption = computed(
    () => ICON_PICKER_OPTIONS.find((opt) => opt.value === this.value()) ?? null,
  );

  protected readonly filteredOptions = computed(() => {
    const q = this.query().trim().toLowerCase();
    if (!q) return ICON_PICKER_OPTIONS;
    return ICON_PICKER_OPTIONS.filter(
      (opt) =>
        opt.value.includes(q) ||
        opt.label.toLowerCase().includes(q) ||
        opt.keywords.toLowerCase().includes(q),
    );
  });

  protected toggle(event: Event): void {
    event.stopPropagation();
    const next = !this.open();
    this.open.set(next);
    if (next) this.query.set('');
  }

  protected choose(icon: UiIconName | null): void {
    this.valueChange.emit(icon);
    this.open.set(false);
  }

  protected onDocumentClick(event: Event): void {
    if (!this.open()) return;
    if (!this.host.nativeElement.contains(event.target as Node)) {
      this.open.set(false);
    }
  }
}
