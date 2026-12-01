import { Component, computed, inject, resource } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom, map } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { LessonReader, UiCard, UiStateBox } from '../../shared/ui';
import { CatalogApiService } from '../catalog/catalog-api.service';

@Component({
  selector: 'll-lesson-player-page',
  imports: [LessonReader, RouterLink, TranslatePipe, UiCard, UiStateBox],
  templateUrl: './lesson-player-page.html',
})
export class LessonPlayerPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(CatalogApiService);

  protected readonly lessonId = toSignal(
    this.route.paramMap.pipe(map((params) => params.get('id') ?? '')),
    { initialValue: this.route.snapshot.paramMap.get('id') ?? '' },
  );

  protected readonly lessonResource = resource({
    params: () => this.lessonId(),
    loader: ({ params }) => firstValueFrom(this.api.getLesson(params)),
  });

  protected readonly lesson = computed(() => this.lessonResource.value() ?? null);
}
