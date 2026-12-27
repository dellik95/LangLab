import type { DependencyStatus } from '../../core/admin/system-operations-api.service';
import type { BadgeTone } from '../../shared/ui';

export const DEPENDENCY_HEALTH_TONES: Readonly<Record<DependencyStatus, BadgeTone>> = {
  Healthy: 'success',
  Degraded: 'warning',
  Unavailable: 'danger',
  Disabled: 'neutral',
  Unconfigured: 'warning',
  Configured: 'sky',
};

const DEPENDENCY_STATUS_LABELS: Readonly<Record<DependencyStatus, string>> = {
  Healthy: 'admin.healthStatusHealthy',
  Degraded: 'admin.healthStatusDegraded',
  Unavailable: 'admin.healthStatusUnhealthy',
  Disabled: 'translations.disabled',
  Unconfigured: 'admin.aiProviderNotConfigured',
  Configured: 'admin.aiProviderConfiguredBadge',
};

export function dependencyStatusTone(status: string): BadgeTone {
  return DEPENDENCY_HEALTH_TONES[status as DependencyStatus] ?? 'neutral';
}

export function dependencyStatusLabelKey(status: string): string {
  return DEPENDENCY_STATUS_LABELS[status as DependencyStatus] ?? 'admin.healthStatusUnhealthy';
}
