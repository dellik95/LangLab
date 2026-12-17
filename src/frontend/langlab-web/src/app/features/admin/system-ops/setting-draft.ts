import type { SystemSettingDto } from '../../../core/admin/system-operations-api.service';

export interface SettingDraft {
  readonly value: string;
  readonly version: number;
}

export function acceptsSetting(setting: SystemSettingDto, value: string) {
  if (setting.isSecret) return !!value.trim() && value !== setting.displayValue;
  const previous = setting.displayValue.trim();
  if (/^(true|false)$/i.test(previous)) return /^(true|false)$/i.test(value.trim());
  if (/^-?(0|[1-9]\d*)(\.\d+)?$/.test(previous)) {
    return (
      !!value.trim() &&
      Number.isFinite(Number(value)) &&
      (previous.includes('.') || Number.isSafeInteger(Number(value)))
    );
  }
  if (previous.startsWith('{') || previous.startsWith('[')) {
    try {
      const parsed = JSON.parse(value);
      return (
        parsed !== null &&
        typeof parsed === 'object' &&
        Array.isArray(parsed) === previous.startsWith('[')
      );
    } catch {
      return false;
    }
  }
  return true;
}
