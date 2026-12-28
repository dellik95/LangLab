import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { SystemOperationsApiService } from '../../../core/admin/system-operations-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiCard, UiIcon, UiInput, UiStateBox } from '../../../shared/ui';

@Component({
  selector: 'll-system-audit-tab',
  imports: [DatePipe, TranslatePipe, UiAlert, UiBadge, UiCard, UiIcon, UiInput, UiStateBox],
  template: `
    <ll-card>
      <div class="space-y-4">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="shield" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'm4.auditLogTitle' | t }}
          </h2>
          <div class="w-full sm:w-72">
            <ll-input
              size="sm"
              icon="search"
              [clearable]="true"
              [(value)]="auditTraceFilter"
              [placeholder]="'m4.auditTracePlaceholder' | t"
            />
          </div>
        </div>

        @if (auditResource.isLoading() && auditEntries().length === 0) {
          <ll-state-box kind="loading" [title]="'common.loading' | t" />
        } @else if (auditResource.error()) {
          <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
        } @else if (auditEntries().length === 0) {
          <ll-state-box kind="empty" [title]="'common.noResults' | t" />
        } @else {
          <div class="space-y-2">
            @for (entry of auditEntries(); track entry.id) {
              <div
                class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3 text-xs space-y-1.5"
              >
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <div class="flex flex-wrap items-center gap-2">
                    <ll-badge tone="primary">{{ entry.action }}</ll-badge>
                    <span class="font-mono text-[11px] text-[var(--color-text-secondary)]">
                      {{ 'controls.trace' | t }}: {{ entry.traceId }}
                    </span>
                  </div>
                  <span class="text-[11px] text-[var(--color-text-muted)]">
                    {{ entry.createdAtUtc | date: 'short' : undefined : formatLocale() }}
                  </span>
                </div>
                @if (entry.oldValueJson || entry.newValueJson) {
                  <div class="grid gap-2 sm:grid-cols-2 font-mono text-[11px]">
                    @if (entry.oldValueJson) {
                      <div
                        class="rounded-lg bg-[var(--color-surface-card)] border border-[var(--color-border)] p-2 break-all"
                      >
                        <span class="font-bold text-[var(--color-text-muted)]"
                          >{{ 'controls.old' | t }} </span
                        >{{ entry.oldValueJson }}
                      </div>
                    }
                    @if (entry.newValueJson) {
                      <div
                        class="rounded-lg bg-[var(--color-surface-card)] border border-[var(--color-border)] p-2 break-all"
                      >
                        <span class="font-bold text-[var(--color-primary)]"
                          >{{ 'controls.new' | t }} </span
                        >{{ entry.newValueJson }}
                      </div>
                    }
                  </div>
                }
              </div>
            }
          </div>
        }
      </div>
    </ll-card>
  `,
})
export class SystemAuditTab {
  private readonly i18n = inject(I18nStore);
  private readonly api = inject(SystemOperationsApiService);

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly auditTraceFilter = signal('');

  protected readonly auditResource = rxResource({
    params: () => this.auditTraceFilter(),
    stream: ({ params }) => this.api.listSystemAudit(params, 50),
  });
  protected readonly auditEntries = computed(() =>
    this.auditResource.hasValue() ? this.auditResource.value() : [],
  );

  reload(): void {
    this.auditResource.reload();
  }
}
