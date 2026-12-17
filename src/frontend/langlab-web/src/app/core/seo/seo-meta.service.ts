import { DOCUMENT } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { I18nStore, isUiLocale } from '../i18n/i18n.store';
import { effect, inject, Service, signal } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';

export interface SeoPageConfig {
  readonly title: string;
  readonly description: string;
  readonly canonicalPath: string;
  readonly ogType?: string;
}

const pageTitles: Readonly<Record<string, string>> = {
  '/': 'seo.title', '/courses': 'nav.courses', '/pricing': 'nav.pricing',
  '/auth/login': 'auth.loginTitle', '/auth/register': 'auth.registerTitle',
  '/auth/verify-email': 'seo.verify', '/auth/forgot-password': 'seo.reset', '/auth/reset-password': 'seo.reset',
  '/legal/privacy': 'nav.privacy', '/legal/terms': 'nav.terms',
  '/app': 'nav.dashboard', '/app/profile': 'nav.profile', '/app/onboarding': 'seo.onboarding',
  '/app/vocabulary': 'nav.vocabulary', '/app/progress': 'nav.progress', '/app/practice': 'nav.practice',
  '/app/ai-tutor': 'nav.aiTutor', '/app/grammar': 'nav.grammar', '/app/learning-path': 'nav.learningPath',
  '/admin': 'nav.adminConsole', '/admin/ai': 'nav.adminAi', '/admin/courses': 'nav.adminCourses',
  '/admin/users': 'nav.adminUsers', '/admin/roles': 'nav.adminRoles', '/admin/settings': 'nav.adminSettings',
};

@Service()
export class SeoMetaService {
  private readonly title = inject(Title);
  private readonly meta = inject(Meta);
  private readonly document = inject(DOCUMENT);

  private readonly i18n = inject(I18nStore);
  private readonly path = signal('/');
  readonly demo = signal<{ slug: string; language: string } | null>(null);

  bind(): void {
    const router = inject(Router);
    const update = (url: string) => {
      const tree = router.parseUrl(url);
      const path = '/' + (tree.root.children['primary']?.segments ?? []).map(segment => encodeURIComponent(segment.path)).join('/');
      const locale = tree.queryParamMap.get('lang');
      if (!/^\/(app|admin)(?:\/|$)/.test(path) && locale && isUiLocale(locale))
        this.i18n.setLocale(locale);
      this.path.set(path);
    };
    update(router.url);
    router.events.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event instanceof NavigationEnd) update(event.urlAfterRedirects);
    });
    effect(() => {
      const path = this.path();
      const demo = this.demo();
      const language = demo && path === '/learn/' + encodeURIComponent(demo.slug) ? demo.language : null;
      const key = pageTitles[path] ?? pageTitles[path.split('/').slice(0, 3).join('/')]
        ?? pageTitles['/' + path.split('/')[1]] ?? 'seo.title';
      const heading = language ? this.i18n.translate('seo.learn', { language }) : this.i18n.translate(key);
      this.apply({
        title: heading + ' — LangLab', canonicalPath: path,
        description: language ? this.i18n.translate('seo.demo', { language }) : this.i18n.translate('seo.description'),
      });
    });
  }

  private apply(config: SeoPageConfig): void {
    this.title.setTitle(config.title);
    this.meta.updateTag({ name: 'description', content: config.description });
    this.meta.updateTag({ property: 'og:title', content: config.title });
    this.meta.updateTag({ property: 'og:description', content: config.description });
    this.meta.updateTag({ property: 'og:type', content: config.ogType ?? 'website' });

    const origin = this.document.location?.origin || 'https://langlab.eu';
    const canonicalUrl = `${origin}${config.canonicalPath}`;
    this.upsertLink('canonical', canonicalUrl);
    this.upsertAlternate('uk', `${canonicalUrl}?lang=uk`);
    this.upsertAlternate('en', `${canonicalUrl}?lang=en`);
    this.upsertAlternate('x-default', canonicalUrl);
  }

  private upsertLink(rel: string, href: string): void {
    let el = this.document.querySelector<HTMLLinkElement>(`link[rel="${rel}"]`);
    if (!el) {
      el = this.document.createElement('link');
      el.setAttribute('rel', rel);
      this.document.head.appendChild(el);
    }
    el.setAttribute('href', href);
  }

  private upsertAlternate(hreflang: string, href: string): void {
    let el = this.document.querySelector<HTMLLinkElement>(
      `link[rel="alternate"][hreflang="${hreflang}"]`,
    );
    if (!el) {
      el = this.document.createElement('link');
      el.setAttribute('rel', 'alternate');
      el.setAttribute('hreflang', hreflang);
      this.document.head.appendChild(el);
    }
    el.setAttribute('href', href);
  }
}
