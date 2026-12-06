import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';

export interface SeoPageConfig {
  readonly title: string;
  readonly description: string;
  readonly canonicalPath: string;
  readonly ogType?: string;
}

@Injectable({ providedIn: 'root' })
export class SeoMetaService {
  private readonly title = inject(Title);
  private readonly meta = inject(Meta);
  private readonly document = inject(DOCUMENT);

  apply(config: SeoPageConfig): void {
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
