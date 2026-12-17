import { ApplicationRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { adminList } from './admin-list';
import { PendingRows } from './pending-rows';
import { acceptsSetting } from './system-ops/setting-draft';
import type { SystemSettingDto } from '../../core/admin/system-operations-api.service';
import { validMedia } from './media/media-upload';

it('resets filters, recovers from 403 and backs up from an empty last page', async () => {
  const filter = signal('initial');
  let denied = true;
  let totalCount = 21;
  const list = TestBed.runInInjectionContext(() =>
    adminList(
      () => ({ q: filter() }),
      ({ page }) =>
        denied ? throwError(() => ({ status: 403 })) : of({ page, totalCount, pageSize: 20 }),
    ),
  );
  const settle = async () => {
    TestBed.tick();
    await TestBed.inject(ApplicationRef).whenStable();
    TestBed.tick();
  };
  await settle();
  expect(list.error()).toBeTruthy();
  denied = false;
  list.reload();
  await settle();
  list.page.set(2);
  await settle();
  expect(list.result()?.page).toBe(2);
  totalCount--;
  list.reload();
  await settle();
  expect(list.page()).toBe(1);
  list.page.set(2);
  filter.set('changed');
  expect(list.page()).toBe(1);
});

it('prevents a duplicate command without blocking a second row', () => {
  const pending = new PendingRows();
  expect(pending.start('x')).toBe(true);
  expect(pending.start('x')).toBe(false);
  expect(pending.start('y')).toBe(true);
  pending.finish('x');
  expect(pending.has('y')).toBe(true);
  expect(pending.start('x')).toBe(true);
});

it('validates structured settings and never posts a masked secret as a replacement', () => {
  const check = (displayValue: string, value: string, isSecret = false) =>
    acceptsSetting({ displayValue, isSecret } as SystemSettingDto, value);
  expect(check('true', 'no')).toBe(false);
  expect(check('7', '7.3')).toBe(false);
  expect(check('{}', '[]')).toBe(false);
  expect(check('{}', '{"a":1}')).toBe(true);
  expect(check('***', '***', true)).toBe(false);
  expect(check('***', '', true)).toBe(false);
});

it('rejects empty or unsupported files and accepts only images for course covers', () => {
  expect(validMedia(new File([], 'empty.jpg', { type: 'image/jpeg' }))).toBe(false);
  expect(validMedia(new File(['x'], 'bad.bin'))).toBe(false);
  const pdf = new File(['x'], 'info.pdf', { type: 'application/pdf' });
  expect(validMedia(pdf)).toBe(true);
  expect(validMedia(pdf, true)).toBe(false);
});
