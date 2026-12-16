import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { firstValueFrom, Observable } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { UiButton, UiCard } from '../../../shared/ui';
import { AdminAiApiService, StoredTranslation, TranslationSettings, TranslationUsage } from './admin-ai-api.service';

@Component({
  selector: 'll-translation-management',
  imports: [FormsModule, DatePipe, UiButton, UiCard],
  templateUrl: './translation-management.html',
  styles: `label { display: grid; gap: .25rem; font-size: .85rem }
    input, select, textarea { border: 1px solid var(--color-border); border-radius: .5rem; padding: .5rem; max-width: 100% }
    summary { cursor: pointer; font-weight: 600 } th, td { padding: .5rem; text-align: left }`,
})
export class TranslationManagement implements OnInit {
  private readonly api = inject(AdminAiApiService);
  protected readonly providers = signal<TranslationSettings[]>([]);
  protected readonly usage = signal<TranslationUsage[]>([]);
  protected readonly entries = signal<StoredTranslation[]>([]);
  protected readonly count = signal(0);
  protected readonly notice = signal('');
  protected readonly busy = signal(false);
  protected readonly history = signal<{at: string; text: string}[]>([]);
  protected readonly selected = signal<StoredTranslation | null>(null);
  protected page = 1;
  protected draft = '';
  protected provider = '';
  protected filters = { q: '', source: '', target: '', provider: '', type: '', contentType: '', sort: '', from: '', until: '' };
  protected readonly registry = inject(LanguageRegistryStore);
  private readonly locale = inject(I18nStore).locale;
  protected readonly standardLevel = this.registry.levelSelection();
  protected standard = { text: '', translation: '', sourceLanguage: '', targetLanguage: this.locale(), instructionLocale: this.locale() };
  protected readonly numberFields = [
    ['priority', 'Пріоритет'], ['timeoutSeconds', 'Тайм-аут, с'], ['retryCount', 'Повторні спроби'],
    ['requestsPerMinute', 'Запити за хвилину'], ['monthlyCharacterLimit', 'Символи за місяць'],
    ['circuitFailures', 'Поріг помилок'], ['circuitSeconds', 'Пауза після помилок, с'], ['pricePerMillion', 'USD за мільйон символів'],
  ] as const;

  ngOnInit() { void this.refresh(); }

  private async refresh() {
    try {
      const [providers, usage] = await Promise.all([firstValueFrom(this.api.translationProviders()), firstValueFrom(this.api.translationUsage())]);
      this.providers.set(providers.sort((a,b) => a.priority - b.priority));
      this.usage.set(usage);
      await this.search(this.page);
    } catch (error) { this.notice.set(extractApiError(error, 'Помилка завантаження')); }
  }

  protected async search(page: number) {
    this.page = page;
    this.selected.set(null);
    const params = Object.fromEntries(Object.entries(this.filters).filter(([,v]) => v));
    try {
      const data = await firstValueFrom(this.api.listTranslations({...params, page}));
      this.entries.set(data.items);
      this.count.set(data.count);
    } catch (error) { this.notice.set(extractApiError(error, 'Помилка пошуку')); }
  }

  protected async select(row: StoredTranslation) {
    this.selected.set(row);
    this.draft = row.translatedText;
    this.provider = '';
    this.history.set([]);
    try {
      const history = await firstValueFrom(this.api.translationHistory(row.id));
      if (this.selected()?.id === row.id) this.history.set(history);
    } catch (error) { this.notice.set(extractApiError(error, 'Помилка історії')); }
  }

  private async submit(request: Observable<unknown>, message: string) {
    if (this.busy()) return;
    this.busy.set(true);
    try { await firstValueFrom(request); this.notice.set(message); await this.refresh(); }
    catch (error) { this.notice.set(extractApiError(error, 'Операція не вдалася')); }
    finally { this.busy.set(false); }
  }
  protected save(p: TranslationSettings) { return this.submit(this.api.saveTranslationProvider(p), 'Налаштування збережено'); }
  protected test(p: TranslationSettings) { return this.submit(this.api.testTranslationProvider(p.name), 'Тестовий переклад отримано'); }
  protected add() {
    const sourceLanguage = this.standard.sourceLanguage || this.registry.defaultLanguage()?.code;
    const levelCode = this.standardLevel();
    if (!levelCode || !sourceLanguage) return;
    return this.submit(this.api.addStandardTranslation({ ...this.standard, sourceLanguage, levelCode }), 'Навчальний переклад додано');
  }
  protected change(row: StoredTranslation, action: string) {
    if (action === 'invalidate' && !confirm('Видалити цей переклад та історію змін?')) return;
    return this.submit(this.api.changeTranslation(row, action, this.draft, this.provider), 'Зміни збережено');
  }
}
