import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, linkedSignal, resource, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiBadge, UiCard, UiLink, UiStateBox } from '../../shared/ui';
import { CatalogApiService } from './catalog-api.service';

@Component({
  selector: 'll-course-detail-page',
  imports: [NgOptimizedImage, TranslatePipe, UiBadge, UiCard, UiLink, UiStateBox],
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

  protected readonly progressResource = resource({
    params: () => (this.session.isAuthenticated() ? this.slug() : ''),
    loader: async ({ params }) => {
      if (!params) return null;
      try {
        return await firstValueFrom(this.api.getCourseProgress(params));
      } catch {
        return null;
      }
    },
  });

  protected readonly course = computed(() => this.courseResource.value() ?? null);
  protected readonly courseProgress = computed(() => this.progressResource.value() ?? null);
  protected readonly completedIds = computed(
    () => new Set<string>(this.courseProgress()?.completedLessonIds ?? []),
  );
  protected readonly totalLessons = computed(() =>
    (this.course()?.modules ?? []).reduce((acc, m) => acc + m.lessons.length, 0),
  );

  protected isLessonCompleted(lessonId: string): boolean {
    return this.completedIds().has(lessonId);
  }

  protected readonly selectedModuleId = linkedSignal<string | null>(
    () => this.course()?.modules[0]?.id ?? null,
  );

  protected readonly selectedModule = computed(() => {
    const modules = this.course()?.modules ?? [];
    const activeId = this.selectedModuleId();
    return modules.find((m) => m.id === activeId) ?? modules[0] ?? null;
  });
}
