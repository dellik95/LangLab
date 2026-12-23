import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { expect, it, vi } from 'vitest';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { AdminAiApiService, StoredTranslation, TranslationRules, TranslationSettings } from './admin-ai-api.service';
import { TranslationManagement } from './translation-management';

const range = { min: 0, max: 10, integer: true };
const rules: TranslationRules = {
  priority: { ...range, min: 1 }, timeoutSeconds: { ...range, min: 1, max: 7 }, retryCount: range,
  requestsPerMinute: range, monthlyCharacterLimit: { ...range, max: null }, circuitFailures: range,
  circuitSeconds: range, pricePerMillion: { ...range, integer: false, decimalPlaces: 4 },
  languagePattern: '^[a-z]{2}$', regionPattern: '^[a-z-]*$', languageCodeMaxLength: 2, languagesMaxLength: 10,
  textMaxLength: 25, translationMaxLength: 25, pageSize: 1, managedProvider: 'Managed',
  sortOptions: ['oldest'], contentTypes: ['word'], accessTypes: ['standard'],
};

function provider(name: string, priority: number): TranslationSettings {
  return Object.freeze({ name, priority, enabled: true, languages: 'es,uk', allowFallback: true,
    timeoutSeconds: 2, retryCount: 0, requestsPerMinute: 0, monthlyCharacterLimit: 0,
    circuitFailures: 1, circuitSeconds: 5, pricePerMillion: 0, endpoint: '', region: '' });
}

async function setup(rows: StoredTranslation[] = []) {
  const providers = [provider('First', 1), provider('Managed', 2)];
  const api = {
    translationRules: () => of(rules),
    translationProviders: () => of(providers),
    translationUsage: () => of([]),
    listTranslations: vi.fn(({ page }: { page: number }) =>
      of({ items: rows.slice(page - 1, page), count: rows.length })),
    translationHistory: () => of([]),
    saveTranslationProvider: vi.fn<() => Observable<void>>(() => of(undefined)),
    testTranslationProvider: vi.fn(() => of(undefined)),
    translationProviderHistory: vi.fn(() => of([
      { revision: 'rev-1', actor: 'admin', at: '2026-12-23T09:00:00Z', settings: { priority: 1, languages: 'es,uk' } },
    ])),
    rollbackTranslationProvider: vi.fn(() => of(undefined)),
    previewTranslationRoute: vi.fn(() => of({
      operation: 'plain', sourceLanguage: 'es', targetLanguage: 'uk', instructionLocale: 'uk',
      selectedPrimary: 'First',
      candidates: [
        { provider: 'First', priority: 1, enabled: true, ready: true, circuitOpen: false, eligible: true, reason: 'eligible' },
      ],
    })),
    addStandardTranslation: vi.fn<() => Observable<void>>(() => of(undefined)),
  };
  TestBed.configureTestingModule({ providers: [
    { provide: AdminAiApiService, useValue: api },
    { provide: LanguageRegistryStore, useValue: {
      data: signal({}), failed: signal(false), instructionLocales: signal(['uk', 'en']),
      languageOptions: signal([{ value: 'es', label: 'Español' }]), levelOptions: signal([{ value: 'A0', label: 'A0' }]),
      levels: signal(['A0']), defaultLanguage: signal({ code: 'es' }),
    } },
  ] });
  TestBed.inject(I18nStore).setLocale('uk');
  const fixture = TestBed.createComponent(TranslationManagement);
  const el: HTMLElement = fixture.nativeElement;
  const get = <T extends HTMLElement = HTMLInputElement>(selector: string) => el.querySelector<T>(selector)!;
  const settle = async () => {
    fixture.detectChanges();
    await fixture.whenRenderingDone();
    await fixture.whenStable();
    fixture.detectChanges();
  };
  await settle();
  for (const details of el.querySelectorAll('details')) details.open = true;
  const enter = (selector: string, value: string) => {
    const field = get(selector);
    field.value = value;
    field.dispatchEvent(new Event('input', { bubbles: true }));
    fixture.detectChanges();
  };
  const submit = async (selector: string) => {
    get(selector).closest('form')!.requestSubmit();
    await settle();
  };
  return { api, providers, el, get, enter, submit, settle };
}

it('keeps keyed provider drafts through validation, testing, reordering and a new search', async () => {
  const { api, providers, get, enter, submit } = await setup();
  expect(get('#Managed-timeoutSeconds')).toBeNull();
  const timeout = get('#First-timeoutSeconds');
  expect(timeout.max).toBe('7');
  enter('#First-timeoutSeconds', '8');
  enter('#Managed-priority', '4');
  await submit('#First-priority');
  expect(api.saveTranslationProvider).not.toHaveBeenCalled();
  expect(timeout.getAttribute('aria-invalid')).toBe('true');
  get('#First-priority').closest('form')!.querySelector<HTMLButtonElement>('button[type=button]')!.click();
  expect(api.testTranslationProvider).toHaveBeenCalledWith('First');
  await submit('#Managed-priority');
  expect(api.saveTranslationProvider).toHaveBeenCalledWith({ ...providers[1], priority: 4 }, providers[1]);
  expect(timeout.value).toBe('8');
  expect(providers[1].priority).toBe(2);
  enter('#Managed-priority', '5');
  enter('#First-timeoutSeconds', '7');
  enter('#First-priority', '6');
  await submit('#First-priority');
  expect(get('ll-translation-provider-form input[type=number]').id).toBe('Managed-priority');
  enter('#translations-q', 'word');
  await submit('#translations-q');
  expect(api.listTranslations).toHaveBeenLastCalledWith({ q: 'word', page: 1 });
  expect(get('#Managed-priority').value).toBe('5');
});

it('attaches server validation to the submitted field and retains drafts on conflicts', async () => {
  const { api, get, el, enter, submit, providers, settle } = await setup();
  api.saveTranslationProvider.mockReturnValueOnce(throwError(() => new HttpErrorResponse({
    status: 400, error: { traceId: 'ref-123', errors: { 'input.Endpoint': ['Invalid endpoint'] } },
  })));
  enter('#First-endpoint', 'https://example.test');
  await submit('#First-endpoint');
  await vi.waitFor(() => expect(get('#First-endpoint').getAttribute('aria-invalid')).toBe('true'));
  expect(el.textContent).toContain('ref-123');
  expect(el.textContent).toContain('Провайдер не підтримує');
  api.saveTranslationProvider.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 409 })));
  enter('#First-endpoint', '');
  providers[0] = { ...providers[0], timeoutSeconds: 6 };
  enter('#First-priority', '9');
  await submit('#First-priority');
  expect(get('#First-priority').value).toBe('9');
  expect(el.textContent).toContain('Запис змінився');
  const buttons = el.querySelectorAll<HTMLButtonElement>('ll-translation-provider-form button');
  const reconcile = Array.from(buttons).find(button => button.textContent?.includes('Застосувати актуальну версію'));
  expect(reconcile).toBeDefined();
  reconcile!.click();
  await settle();
  expect(get('#First-timeoutSeconds').value).toBe('6');
  expect(get('#First-priority').value).toBe('9');
  await submit('#First-priority');
  expect(api.saveTranslationProvider).toHaveBeenLastCalledWith({ ...providers[0], priority: 9 }, providers[0]);
});

it('rejects matching languages and only clears a submitted, unchanged standard translation', async () => {
  const { api, get, enter, submit, settle } = await setup();
  get<HTMLButtonElement>('ll-standard-translation-form button').click();
  await settle();
  enter('#standard-text', 'Hola');
  enter('#standard-translation', 'Привіт');
  const chooseSourceAsTarget = get('#standard-targetLanguage');
  chooseSourceAsTarget.click();
  await settle();
  get('ll-standard-translation-form [role=option]').click();
  await submit('#standard-text');
  expect(api.addStandardTranslation).not.toHaveBeenCalled();
  expect(chooseSourceAsTarget.getAttribute('aria-invalid')).toBe('true');
  chooseSourceAsTarget.click();
  await settle();
  get('ll-standard-translation-form [role=option]:nth-child(2)').click();
  const saving = new Subject<void>();
  api.addStandardTranslation.mockReturnValueOnce(saving);
  get('#standard-text').closest('form')!.requestSubmit();
  expect(api.addStandardTranslation).toHaveBeenCalledWith({
    text: 'Hola', translation: 'Привіт', sourceLanguage: 'es', targetLanguage: 'uk',
    instructionLocale: 'uk', levelCode: 'A0',
  });
  enter('#standard-text', 'Hola de nuevo');
  saving.next();
  saving.complete();
  await settle();
  expect(get('#standard-text').value).toBe('Hola de nuevo');
  await submit('#standard-text');
  await vi.waitFor(() => expect(get('#standard-text').value).toBe(''));
  expect(get('#standard-translation').value).toBe('');
});

it('uses the server page size, keeps the query and restores revision drafts when returning to a page', async () => {
  const rows = ['first', 'second'].map(id => ({
    id, revision: id, sourceLanguage: 'es', targetLanguage: 'uk', sourceText: id, translatedText: 'text',
    context: '', provider: 'First', model: '', isManual: false, standard: true, updatedAtUtc: '',
  }));
  const { get, api, settle, enter, submit } = await setup(rows);
  enter('#translations-q', 'query');
  await submit('#translations-q');
  expect(get('ll-data-table caption').textContent).toContain('Збережені переклади');
  get('ll-data-table tbody button').click();
  await settle();
  enter('#translation-edit', 'new text');
  get('ll-data-table ll-button:last-child button').click();
  await settle();
  expect(api.listTranslations).toHaveBeenLastCalledWith({ q: 'query', page: 2 });
  expect(get('ll-data-table tbody button').textContent).toContain('second');
  get('ll-data-table ll-button:first-child button').click();
  await settle();
  get('ll-data-table tbody button').click();
  await settle();
  expect(get('#translation-edit').value).toBe('new text');
  expect(rows[0].translatedText).toBe('text');
});

it('previews translation routes without external calls and rolls back provider policy history', async () => {
  const { api, el, settle } = await setup();
  const previewBtn = Array.from(el.querySelectorAll<HTMLButtonElement>('button'))
    .find(button => button.textContent?.includes('Перевірити маршрут'));
  expect(previewBtn).toBeDefined();
  previewBtn!.click();
  await settle();
  expect(api.previewTranslationRoute).toHaveBeenCalledWith({
    sourceLanguage: 'es', targetLanguage: 'uk', operation: 'plain', isGuest: false,
  });
  expect(el.textContent).toContain('Основний кандидат: First');

  const historyBtn = Array.from(el.querySelectorAll<HTMLButtonElement>('ll-translation-provider-form button'))
    .find(button => button.textContent?.includes('Історія політики'));
  expect(historyBtn).toBeDefined();
  historyBtn!.click();
  await settle();
  expect(api.translationProviderHistory).toHaveBeenCalledWith('First');

  const rollbackBtn = Array.from(el.querySelectorAll<HTMLButtonElement>('ll-translation-provider-form button'))
    .find(button => button.textContent?.includes('Відкотити'));
  expect(rollbackBtn).toBeDefined();
  rollbackBtn!.click();
  await settle();
  expect(api.rollbackTranslationProvider).toHaveBeenCalledWith('First', '00000000-0000-0000-0000-000000000000', 'rev-1');
});
