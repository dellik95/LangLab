import { Component, computed, inject, resource, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiBadge, UiCard, UiStateBox } from '../../shared/ui';
import { CatalogApiService } from './catalog-api.service';

@Component({
  selector: 'll-course-detail-page',
  imports: [RouterLink, TranslatePipe, UiBadge, UiCard, UiStateBox],
  templateUrl: './course-detail-page.html',
})
export class CourseDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(CatalogApiService);
  protected readonly session = inject(SessionStore);

  protected readonly slug = signal(this.route.snapshot.paramMap.get('slug') ?? '');

  protected readonly courseResource = resource({
    params: () => this.slug(),
    loader: ({ params }) => firstValueFrom(this.api.getCourseBySlug(params)),
  });

  protected readonly course = computed(() => this.courseResource.value() ?? null);
}
