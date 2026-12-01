import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { DataRequestDto, PrivacyApiService } from '../../../core/profile/privacy-api.service';
import { SessionStore } from '../../../core/session/session.store';
import { UiAlert, UiBadge, UiButton, UiIcon, UiLink } from '../../../shared/ui';

@Component({
  selector: 'll-profile-privacy-tab',
  host: { class: 'block' },
  imports: [DatePipe, TranslatePipe, UiAlert, UiBadge, UiButton, UiIcon, UiLink],
  template: `
    <div class="space-y-6">
      @if (notice(); as msg) {
        <ll-alert tone="success" [message]="msg" />
      }
      @if (error(); as err) {
        <ll-alert tone="error" [message]="err" [traceId]="errorTraceId()" />
      }

      <!-- 1. GDPR Data Export Card (#96) -->
      <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-5 space-y-4">
        <div class="flex flex-wrap items-start justify-between gap-4">
          <div class="space-y-1 max-w-xl">
            <h3 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="shield" [size]="18" class="text-[var(--color-primary-on-soft)]" />
              <span>{{ 'privacy.exportTitle' | t }}</span>
            </h3>
            <p class="text-xs sm:text-sm text-[var(--color-text-secondary)] leading-relaxed">
              {{ 'privacy.exportDesc' | t }}
            </p>
          </div>
          <ll-button
            variant="primary"
            size="sm"
            [loading]="exporting()"
            (clicked)="onRequestExport()"
          >
            <ll-icon name="plus" [size]="14" />
            <span>{{ 'privacy.exportBtn' | t }}</span>
          </ll-button>
        </div>

        @if (requests().length > 0) {
          <div class="pt-3 border-t border-[var(--color-border)] space-y-2.5">
            <div class="text-xs font-bold text-[var(--color-text-secondary)] uppercase tracking-wide">
              {{ 'privacy.requestsHistoryTitle' | t }}
            </div>
            @for (req of requests(); track req.id) {
              <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2.5 flex flex-wrap items-center justify-between gap-3 text-xs">
                <div class="flex flex-wrap items-center gap-2">
                  <ll-badge [tone]="req.isExpired ? 'neutral' : req.type === 'Export' ? 'primary' : 'danger'">
                    {{ req.type === 'Export' ? ('privacy.typeExport' | t) : ('privacy.typeDelete' | t) }}
                  </ll-badge>
                  <span class="font-semibold text-[var(--color-text-primary)]">
                    {{ req.createdAtUtc | date : 'short' }}
                  </span>
                  <span class="text-[var(--color-text-secondary)]">
                    · {{ req.isExpired ? ('privacy.statusExpired' | t) : (('privacy.expiresLabel' | t) + ': ' + (req.expiresAtUtc | date : 'shortDate')) }}
                  </span>
                </div>

                @if (req.downloadUrl && !req.isExpired) {
                  <button
                    type="button"
                    (click)="onDownload(req)"
                    class="inline-flex items-center gap-1.5 rounded-lg border border-[var(--color-primary)]/40 bg-[var(--color-primary-soft)] px-3 py-1.5 text-xs font-bold text-[var(--color-primary-on-soft)] hover:opacity-90 cursor-pointer"
                  >
                    <ll-icon name="copy" [size]="13" />
                    <span>{{ 'privacy.downloadJsonBtn' | t }}</span>
                  </button>
                }
              </div>
            }
          </div>
        }
      </div>

      <!-- 2. Retention Policy Summary (#117) -->
      <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-5 space-y-3">
        <div class="flex items-center justify-between gap-2">
          <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="clock" [size]="16" class="text-[var(--color-primary-on-soft)]" />
            <span>{{ 'legal.privacyRetentionTitle' | t }}</span>
          </h3>
          <ll-link to="/legal/privacy" variant="inline">
            <span class="text-xs">{{ 'legal.privacyTitle' | t }} →</span>
          </ll-link>
        </div>
        <p class="text-xs text-[var(--color-text-secondary)] leading-relaxed">
          {{ 'legal.privacyRetentionBody' | t }}
        </p>
      </div>

      <!-- 3. Account Deletion Danger Zone (#96) -->
      <div class="rounded-2xl border border-[var(--color-danger)]/35 bg-[var(--color-danger-soft)]/35 p-5 space-y-4">
        <div class="space-y-1">
          <h3 class="text-base font-extrabold text-[var(--color-danger)] flex items-center gap-2">
            <ll-icon name="trash" [size]="18" />
            <span>{{ 'privacy.deleteTitle' | t }}</span>
          </h3>
          <p class="text-xs sm:text-sm text-[var(--color-text-secondary)] leading-relaxed">
            {{ 'privacy.deleteDesc' | t }}
          </p>
        </div>

        @if (!showDeleteConfirm()) {
          <button
            type="button"
            (click)="showDeleteConfirm.set(true)"
            class="inline-flex items-center gap-2 rounded-xl border border-[var(--color-danger)]/50 bg-[var(--color-surface-card)] px-4 py-2 text-xs font-bold text-[var(--color-danger)] hover:bg-[var(--color-danger-soft)] transition-colors cursor-pointer"
          >
            <ll-icon name="trash" [size]="14" />
            <span>{{ 'privacy.deleteStartBtn' | t }}</span>
          </button>
        } @else {
          <div class="space-y-3 pt-2 border-t border-[var(--color-danger)]/20">
            <label class="flex items-start gap-2.5 text-xs text-[var(--color-text-primary)] cursor-pointer">
              <input
                type="checkbox"
                [checked]="acknowledgeConsequences()"
                (change)="onAcknowledgeChange($event)"
                class="mt-0.5 rounded border-[var(--color-border)] accent-[var(--color-danger)]"
              />
              <span>{{ 'privacy.deleteAcknowledge' | t }}</span>
            </label>

            <div class="space-y-1">
              <label for="privacy-delete-password" class="block text-xs font-bold text-[var(--color-text-primary)]">
                {{ 'privacy.confirmPasswordLabel' | t }}
              </label>
              <input
                id="privacy-delete-password"
                type="password"
                autocomplete="current-password"
                [value]="confirmPassword()"
                (input)="onPasswordInput($event)"
                [placeholder]="'privacy.confirmPasswordPlaceholder' | t"
                class="w-full max-w-sm rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2 text-sm text-[var(--color-text-primary)] focus:border-[var(--color-danger)] focus:outline-none"
              />
            </div>

            <div class="flex flex-wrap items-center gap-3">
              <button
                type="button"
                [disabled]="!acknowledgeConsequences() || confirmPassword().length === 0 || deleting()"
                (click)="onConfirmDelete()"
                class="inline-flex items-center gap-2 rounded-xl bg-[var(--color-danger)] px-4 py-2 text-xs font-bold text-white hover:opacity-90 disabled:opacity-50 cursor-pointer"
              >
                <ll-icon name="trash" [size]="14" />
                <span>{{ deleting() ? ('common.loading' | t) : ('privacy.deleteConfirmBtn' | t) }}</span>
              </button>
              <button
                type="button"
                (click)="cancelDelete()"
                class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2 text-xs font-bold text-[var(--color-text-secondary)] cursor-pointer"
              >
                {{ 'common.cancel' | t }}
              </button>
            </div>
          </div>
        }
      </div>
    </div>
  `,
})
export class ProfilePrivacyTab implements OnInit {
  private readonly privacyApi = inject(PrivacyApiService);
  private readonly sessionStore = inject(SessionStore);
  private readonly i18n = inject(I18nStore);
  private readonly router = inject(Router);

  protected readonly requests = signal<readonly DataRequestDto[]>([]);
  protected readonly exporting = signal(false);
  protected readonly deleting = signal(false);
  protected readonly showDeleteConfirm = signal(false);
  protected readonly acknowledgeConsequences = signal(false);
  protected readonly confirmPassword = signal('');
  protected readonly notice = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly errorTraceId = signal<string | null>(null);

  ngOnInit(): void {
    void this.loadRequests();
  }

  protected async onRequestExport(): Promise<void> {
    if (this.exporting()) return;
    this.exporting.set(true);
    this.notice.set(null);
    this.error.set(null);
    try {
      const created = await firstValueFrom(this.privacyApi.requestExport());
      this.requests.update((list) => [created, ...list]);
      this.notice.set(this.i18n.translate('privacy.exportReadyNotice'));
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.exporting.set(false);
    }
  }

  protected async onDownload(req: DataRequestDto): Promise<void> {
    if (!req.downloadUrl) return;
    try {
      const blob = await firstValueFrom(this.privacyApi.downloadExport(req.downloadUrl));
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `langlab-data-export-${req.createdAtUtc.slice(0, 10)}.json`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err: unknown) {
      this.handleError(err);
    }
  }

  protected onAcknowledgeChange(event: Event): void {
    this.acknowledgeConsequences.set((event.target as HTMLInputElement).checked);
  }

  protected onPasswordInput(event: Event): void {
    this.confirmPassword.set((event.target as HTMLInputElement).value);
  }

  protected cancelDelete(): void {
    this.showDeleteConfirm.set(false);
    this.acknowledgeConsequences.set(false);
    this.confirmPassword.set('');
  }

  protected async onConfirmDelete(): Promise<void> {
    if (!this.acknowledgeConsequences() || !this.confirmPassword() || this.deleting()) return;
    this.deleting.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.privacyApi.requestAccountDeletion(this.confirmPassword()));
      this.sessionStore.clearSession();
      await this.router.navigate(['/']);
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.deleting.set(false);
    }
  }

  private async loadRequests(): Promise<void> {
    try {
      const list = await firstValueFrom(this.privacyApi.listRequests());
      this.requests.set(list);
    } catch {
      // Non-blocking history load
    }
  }

  private handleError(err: unknown): void {
    if (isApiError(err)) {
      this.error.set(err.detail || this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(err.traceId);
    } else {
      this.error.set(this.i18n.translate('common.errorGeneric'));
    }
  }
}
