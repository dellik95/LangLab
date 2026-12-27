import { Component, computed, inject, ViewEncapsulation } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { filter, map, startWith } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiAppShell } from '../../shared/ui/shell';
import { UiIcon, type UiIconName, UiLink } from '../../shared/ui';

interface AdminRouteContext {
  readonly sectionKey: string;
  readonly pageKey: string;
  readonly icon: UiIconName;
}

function resolveAdminRouteContext(url: string): AdminRouteContext {
  const path = url.split(/[?#]/)[0];

  if (path.startsWith('/admin/analytics')) {
    return { sectionKey: 'nav.adminSectionInsights', pageKey: 'nav.adminAnalytics', icon: 'bar-chart' };
  }
  if (path.startsWith('/admin/courses/ai-studio')) {
    return { sectionKey: 'nav.adminSectionContent', pageKey: 'nav.adminAiCourseStudio', icon: 'sparkles' };
  }
  if (path.startsWith('/admin/courses') || path.startsWith('/admin/lessons')) {
    return { sectionKey: 'nav.adminSectionContent', pageKey: 'nav.adminCourses', icon: 'book-open' };
  }
  if (path.startsWith('/admin/exercises')) {
    return { sectionKey: 'nav.adminSectionContent', pageKey: 'nav.adminExercises', icon: 'target' };
  }
  if (path.startsWith('/admin/media')) {
    return { sectionKey: 'nav.adminSectionContent', pageKey: 'nav.adminMedia', icon: 'image' };
  }
  if (path.startsWith('/admin/content-ops')) {
    return { sectionKey: 'nav.adminSectionContent', pageKey: 'nav.adminContentOps', icon: 'folder' };
  }
  if (path.startsWith('/admin/users')) {
    return { sectionKey: 'nav.adminSectionPeople', pageKey: 'nav.adminUsers', icon: 'users' };
  }
  if (path.startsWith('/admin/roles')) {
    return { sectionKey: 'nav.adminSectionPeople', pageKey: 'nav.adminRoles', icon: 'shield' };
  }
  if (path.startsWith('/admin/ai')) {
    return { sectionKey: 'nav.adminSectionPlatform', pageKey: 'nav.adminAi', icon: 'bot' };
  }
  if (path.startsWith('/admin/system')) {
    return { sectionKey: 'nav.adminSectionPlatform', pageKey: 'nav.adminSystemOps', icon: 'activity' };
  }
  if (path.startsWith('/admin/settings')) {
    return { sectionKey: 'nav.adminSectionPlatform', pageKey: 'nav.adminSettings', icon: 'settings' };
  }
  return { sectionKey: 'nav.adminSectionInsights', pageKey: 'nav.adminOverview', icon: 'home' };
}

@Component({
  selector: 'll-admin-shell',
  styleUrl: './admin-tables.css',
  encapsulation: ViewEncapsulation.None,
  imports: [RouterLink, TranslatePipe, UiAppShell, UiIcon, UiLink],
  templateUrl: './admin-shell.html',
})
export class AdminShell {
  protected readonly sessionStore = inject(SessionStore);
  private readonly router = inject(Router);

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
      startWith(this.router.url),
    ),
    { initialValue: this.router.url },
  );

  protected readonly routeContext = computed(() => resolveAdminRouteContext(this.currentUrl()));
}
