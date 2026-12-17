import { Component, computed, effect, input, linkedSignal, output } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import type { Observable } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAlert, UiButton } from '../../shared/ui';

interface PageInfo {
  readonly totalCount: number;
  readonly page: number;
  readonly pageSize: number;
}

export function adminList<F extends object, T extends PageInfo>(
  filters: () => F,
  load: (query: F & { page: number }) => Observable<T>,
) {
  const criteria = computed(filters);
  const page = linkedSignal({ source: criteria, computation: () => 1 });
  const resource = rxResource({
    params: () => ({ ...criteria(), page: page() }),
    stream: ({ params }) => load(params),
  });
  const result = computed(() => (resource.hasValue() ? resource.value() : null));
  effect(() => {
    const data = result();
    if (!data || resource.isLoading() || data.pageSize <= 0) return;
    const last = Math.max(1, Math.ceil(data.totalCount / data.pageSize));
    if (page() > last) page.set(last);
  });
  return {
    page,
    result,
    loading: resource.isLoading,
    error: resource.error,
    reload: () => resource.reload(),
  };
}

@Component({
  selector: 'll-admin-pager',
  imports: [UiAlert, UiButton, TranslatePipe],
  template: `
    @if (failed()) {
      <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
      <ll-button (clicked)="retry.emit()">{{ 'common.retry' | t }}</ll-button>
    } @else if (loading()) {
      <p role="status">{{ 'common.loading' | t }}</p>
    } @else if (data(); as info) {
      @if (info.totalCount > info.pageSize) {
        <div class="flex flex-wrap items-center justify-between gap-2">
          <ll-button size="sm" [disabled]="info.page <= 1" (clicked)="go.emit(info.page - 1)">{{
            'translations.previous' | t
          }}</ll-button>
          <span aria-live="polite">{{ info.page }}</span>
          <ll-button
            size="sm"
            [disabled]="info.page * info.pageSize >= info.totalCount"
            (clicked)="go.emit(info.page + 1)"
            >{{ 'translations.next' | t }}</ll-button
          >
        </div>
      }
    }
  `,
})
export class AdminPager {
  readonly data = input.required<PageInfo | null>();
  readonly failed = input<unknown>();
  readonly loading = input.required<boolean>();
  readonly retry = output<void>();
  readonly go = output<number>();
}
