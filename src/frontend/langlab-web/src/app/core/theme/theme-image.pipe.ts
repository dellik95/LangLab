import { inject, Pipe, PipeTransform } from '@angular/core';
import { ThemeService } from './theme.service';

const DAY_TO_NIGHT_IMAGES: Readonly<Record<string, string>> = {
  '/images/hero-spain.jpg': '/images/hero-spain-night.jpg',
  '/images/auth-tower.jpg': '/images/auth-tower-night.jpg',
  '/images/course-cover-spain.jpg': '/images/course-cover-spain-night.jpg',
  '/images/onboarding-arch.jpg': '/images/onboarding-arch-night.jpg',
};

export function resolveThemeImageUrl(url: string | null | undefined, isDark: boolean): string {
  const normalized = (url ?? '').trim() || '/images/course-cover-spain.jpg';
  if (!isDark) {
    return normalized;
  }
  return DAY_TO_NIGHT_IMAGES[normalized] ?? normalized;
}

@Pipe({
  name: 'themeImg',
  pure: false,
})
export class ThemeImagePipe implements PipeTransform {
  private readonly themeService = inject(ThemeService);

  transform(url: string | null | undefined): string {
    return resolveThemeImageUrl(url, this.themeService.isDark());
  }
}
