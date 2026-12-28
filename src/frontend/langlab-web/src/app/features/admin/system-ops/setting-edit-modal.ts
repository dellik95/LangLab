import { Component, input, output } from '@angular/core';
import type { SystemSettingDto } from '../../../core/admin/system-operations-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiField, UiIcon, UiInput, UiModal } from '../../../shared/ui';

@Component({
  selector: 'll-setting-edit-modal',
  imports: [TranslatePipe, UiAlert, UiBadge, UiButton, UiField, UiIcon, UiInput, UiModal],
  template: `
    @if (setting(); as current) {
      <ll-modal labelledBy="setting-edit-modal-title" [busy]="busy()" (dismissed)="dismissed.emit()">
        <form class="space-y-4" (submit)="onSubmit($event, current)" novalidate>
          <div class="flex items-start justify-between gap-2">
            <div class="space-y-1 min-w-0">
              <h2
                id="setting-edit-modal-title"
                class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2 min-w-0"
              >
                <ll-icon name="settings" [size]="17" class="text-[var(--color-primary)] shrink-0" />
                <span class="font-mono truncate">{{ current.key }}</span>
              </h2>
              <div class="flex flex-wrap items-center gap-1.5">
                <ll-badge tone="neutral">{{ current.category }}</ll-badge>
                <ll-badge tone="neutral">v{{ current.version }}</ll-badge>
                @if (current.isSecret) {
                  <ll-badge tone="warning">{{ 'controls.secret' | t }}</ll-badge>
                }
              </div>
            </div>
            <ll-button variant="ghost" size="sm" [disabled]="busy()" (clicked)="dismissed.emit()">
              <ll-icon name="x" [size]="15" />
            </ll-button>
          </div>

          @if (current.isSecret) {
            <ll-alert tone="warning" [message]="'admin.settingSecretEditHint' | t" />
          }

          <ll-field
            [label]="'admin.settingNewValueLabel' | t"
            [hint]="current.isSecret ? '' : ('admin.settingValueHint' | t)"
            fieldId="setting-edit-modal-input"
          >
            <ll-input
              inputId="setting-edit-modal-input"
              [type]="current.isSecret ? 'password' : 'text'"
              [value]="draftValue()"
              [disabled]="busy()"
              (valueChange)="draftValueChange.emit($event)"
            />
          </ll-field>

          <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
            <ll-button variant="secondary" [disabled]="busy()" (clicked)="dismissed.emit()">
              {{ 'common.cancel' | t }}
            </ll-button>
            <ll-button type="submit" variant="primary" [loading]="busy()" [disabled]="!canSave()">
              {{ 'common.save' | t }}
            </ll-button>
          </div>
        </form>
      </ll-modal>
    }
  `,
})
export class SettingEditModal {
  readonly setting = input<SystemSettingDto | null>(null);
  readonly draftValue = input('');
  readonly busy = input(false);
  readonly canSave = input(false);

  readonly draftValueChange = output<string>();
  readonly saved = output<SystemSettingDto>();
  readonly dismissed = output<void>();

  protected onSubmit(event: Event, setting: SystemSettingDto): void {
    event.preventDefault();
    this.saved.emit(setting);
  }
}
