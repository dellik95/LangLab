import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { SystemOperationsApiService } from '../../../core/admin/system-operations-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiIcon, UiStatCard } from '../../../shared/ui';

@Component({
  selector: 'll-system-storage-tab',
  imports: [DatePipe, TranslatePipe, UiAlert, UiIcon, UiStatCard],
  template: `
    @if (storageResource.error()) {
      <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
    } @else if (storage(); as s) {
      <div class="space-y-4">
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <ll-stat-card [value]="formatBytes(s.mediaBytes)" [label]="'m4.mediaSizeKpi' | t" tone="primary">
            <ll-icon statIcon name="folder" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="s.usersCount" [label]="'nav.adminUsers' | t" tone="sky">
            <ll-icon statIcon name="users" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="s.knowledgeChunksCount" [label]="'m4.ragActiveChunksKpi' | t" tone="success">
            <ll-icon statIcon name="layers" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="s.auditEntriesCount" [label]="'m4.auditEntriesKpi' | t" tone="warm">
            <ll-icon statIcon name="shield" [size]="20" />
          </ll-stat-card>
        </div>
        <p class="text-xs text-[var(--color-text-muted)]">
          Media files: {{ s.mediaFilesCount }} · Courses: {{ s.coursesCount }} · Lessons:
          {{ s.lessonsCount }} · Checked:
          {{ s.checkedAtUtc | date: 'medium' : undefined : formatLocale() }}
        </p>
      </div>
    }
  `,
})
export class SystemStorageTab {
  private readonly i18n = inject(I18nStore);
  private readonly api = inject(SystemOperationsApiService);

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly storageResource = rxResource({
    stream: () => this.api.getSystemStorage(),
  });
  protected readonly storage = computed(() =>
    this.storageResource.hasValue() ? this.storageResource.value() : null,
  );

  reload(): void {
    this.storageResource.reload();
  }

  protected formatBytes(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  }
}
