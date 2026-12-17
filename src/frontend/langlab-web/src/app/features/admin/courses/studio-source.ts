import {
  ExtractSourceResponseDto,
  CourseStudioApiService,
  GenerateCourseBlueprintRequestDto,
} from './course-studio-api.service';
import { Component, computed, DestroyRef, inject, signal, input, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiIconName,
  UiInput,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../shared/ui';

interface AudienceCardOption {
  readonly value: string;
  readonly labelKey: string;
  readonly descKey: string;
  readonly icon: UiIconName;
}

@Component({
  selector: 'll-studio-source',
  imports: [
    UiAlert,
    UiCard,
    UiIcon,
    UiBadge,
    UiField,
    UiInput,
    UiTextarea,
    UiSelect,
    UiButton,
    TranslatePipe,
  ],
  templateUrl: './studio-source.html',
})
export class StudioSource {
  private readonly courseStudioApi = inject(CourseStudioApiService);
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly i18n = inject(I18nStore);
  protected readonly audienceCards: readonly AudienceCardOption[] = [
    { value: 'kids', labelKey: 'studio.audKids', descKey: 'studio.audKidsDesc', icon: 'sparkles' },
    { value: 'teens', labelKey: 'studio.audTeens', descKey: 'studio.audTeensDesc', icon: 'flame' },
    {
      value: 'adults',
      labelKey: 'studio.audAdults',
      descKey: 'studio.audAdultsDesc',
      icon: 'users',
    },
    {
      value: 'business',
      labelKey: 'studio.audBusiness',
      descKey: 'studio.audBusinessDesc',
      icon: 'target',
    },
  ];

  protected readonly localeOptions = computed(() =>
    this.languageStore.instructionLocales().map((value) => ({
      value,
      label: new Intl.DisplayNames([value], { type: 'language' }).of(value) ?? value,
    })),
  );

  protected readonly levelOptions = this.languageStore.levelOptions;

  protected readonly styleOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'playful', label: this.i18n.translate('editor.playful') },
    { value: 'practical', label: this.i18n.translate('editor.practical') },
    { value: 'travel-culture', label: this.i18n.translate('editor.travel') },
    { value: 'academic', label: this.i18n.translate('editor.academic') },
  ]);

  protected readonly languageOptions = computed<readonly UiSelectOption[]>(() => {
    const langs = this.languageStore.languages();
    return langs.map((l) => ({ value: l.code, label: `${l.nativeName} (${l.code})` }));
  });

  // Step 1 signals
  protected readonly sourceTitle = signal('');
  protected readonly sourceText = signal('');
  protected readonly targetLanguage = this.languageStore.languageSelection();
  protected readonly instructionLocale = signal<string>(this.i18n.locale());
  protected readonly levelCode = this.languageStore.levelSelection();
  protected readonly targetAudience = signal('adults');
  protected readonly pedagogicalStyle = signal('practical');
  protected readonly desiredModules = signal('');
  protected readonly lessonsPerModule = signal('');
  protected readonly additionalInstructions = signal('');

  protected readonly draggingOver = signal(false);
  protected readonly extracting = signal(false);
  protected readonly extractedInfo = signal<ExtractSourceResponseDto | null>(null);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly validCounts = computed(() =>
    [this.desiredModules(), this.lessonsPerModule()].every(
      (value) => value === '' || (/^[1-9]\d*$/.test(value) && Number.isSafeInteger(Number(value))),
    ),
  );
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  readonly generating = input.required<boolean>();
  readonly generate = output<GenerateCourseBlueprintRequestDto>();

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.draggingOver.set(true);
  }

  protected onFileDrop(event: DragEvent): void {
    event.preventDefault();
    this.draggingOver.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file) {
      void this.handleFileUpload(file);
    }
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) {
      void this.handleFileUpload(file);
    }
    input.value = '';
  }

  private async handleFileUpload(file: File): Promise<void> {
    if (this.extracting() || this.generating()) return;
    this.extracting.set(true);
    this.feedback.set(null);
    try {
      const res = await firstValueFrom(
        this.courseStudioApi.extractStudioSource(file).pipe(takeUntilDestroyed(this.destroyRef)),
        { defaultValue: null },
      );
      if (!res || this.destroyRef.destroyed) return;
      this.extractedInfo.set(res);
      this.sourceText.set(res.extractedText);
      if (!this.sourceTitle().trim()) {
        this.sourceTitle.set(file.name.replace(/\.[^.]+$/, '').replace(/[_-]+/g, ' '));
      }
      this.feedbackTone.set('success');
      this.feedback.set(
        this.i18n.translate('notices.processed', {
          name: res.fileName,
          count: res.unitCount,
          unit: res.unitLabel,
        }),
      );
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.extracting.set(false);
    }
  }

  protected generateBlueprint() {
    if (this.generating() || this.extracting() || !this.validCounts()) return;
    this.generate.emit({
      sourceTitle: this.sourceTitle().trim(),
      sourceText: this.sourceText().trim(),
      targetLanguage: this.targetLanguage(),
      instructionLocale: this.instructionLocale(),
      levelCode: this.levelCode(),
      targetAudience: this.targetAudience(),
      pedagogicalStyle: this.pedagogicalStyle(),
      outlineOnly: true,
      desiredModulesCount: Number(this.desiredModules()),
      lessonsPerModule: Number(this.lessonsPerModule()),
      additionalInstructions: this.additionalInstructions().trim() || null,
    });
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
  }
}
