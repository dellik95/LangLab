import type { BadgeTone } from '../../../shared/ui';
import type { PublicationStatusValue } from './admin-courses-api.service';

const tones: Record<PublicationStatusValue, BadgeTone> = {
  Draft: 'warning',
  Published: 'success',
  Archived: 'neutral',
};

export const statusTone = (status: PublicationStatusValue) => tones[status];
export const statusLabelKey = (status: PublicationStatusValue) => 'admin.status' + status;
