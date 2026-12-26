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
