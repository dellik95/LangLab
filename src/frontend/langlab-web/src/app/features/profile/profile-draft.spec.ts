import { validZone } from '../../core/profile/timezone';
import { expect, it } from 'vitest';
import { rebaseDraft, toProfileDraft, toProfileRequest, toReminderDraft, toReminderRequest, validTime } from './profile-draft';
import { ReminderPreferenceDto } from '../../core/billing/billing-api.service';

const initial: ReminderPreferenceDto = {
  emailEnabled: true, pushEnabled: false, streakRiskEnabled: true, srsDueEnabled: false,
  timezone: 'Europe/Kyiv', preferredLocalTime: '15:30', quietHoursStart: '23:00', quietHoursEnd: '06:00',
  daysOfWeek: ['Mon'], availableDays: ['Mon', 'Tue'], activePushSubscriptions: 0,
  updatedAtUtc: '2026-03-01T12:15:23.1234567Z',
};

it('preserves local fields without re-enabling a concurrent unsubscribe or truncating the SQL timestamp', () => {
  const snapshot = toReminderDraft(initial);
  const local = { ...snapshot, daysOfWeek: ['Tue'] };
  const remote = { ...initial, emailEnabled: false, updatedAtUtc: '2026-03-01T12:15:23.1234568Z' };
  const next = rebaseDraft(snapshot, local, toReminderDraft(remote));
  expect(toReminderRequest(next, remote)).toEqual({
    ...local, emailEnabled: false, expectedUpdatedAtUtc: remote.updatedAtUtc,
  });
  expect(initial.daysOfWeek).toEqual(['Mon']);
  expect(validZone(initial.timezone)).toBe(true);
  expect(validZone('Unknown/Zone')).toBe(false);
  expect(validTime('00:00')).toBe(true);
  expect(validTime('23:59')).toBe(true);
  for (const invalid of ['', '7:30', '12:60', '24:00', '00:00:00']) expect(validTime(invalid)).toBe(false);
});

it('keeps absent optional profile fields absent and rebases only edited fields', () => {
  const base = { ...toProfileDraft(), displayName: 'Student', uiLocale: 'uk', timezone: 'UTC', levelCode: 'legacy', dailyGoalPoints: '50' };
  const draft = rebaseDraft(base, { ...base, displayName: ' Learner ' }, { ...base, uiLocale: 'en' });
  expect(JSON.parse(JSON.stringify(toProfileRequest(draft, { ...base, uiLocale: 'en' }, 8)))).toEqual({
    expectedVersion: 8, displayName: 'Learner', timezone: 'UTC', theme: 'System',
  });
});
