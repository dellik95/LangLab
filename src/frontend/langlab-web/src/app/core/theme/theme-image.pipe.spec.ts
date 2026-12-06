import { describe, expect, it } from 'vitest';
import { resolveThemeImageUrl } from './theme-image.pipe';

describe('resolveThemeImageUrl (Day / Night Theme Artwork)', () => {
  it('returns daytime illustration URLs in light theme', () => {
    expect(resolveThemeImageUrl('/images/hero-spain.jpg', false)).toBe('/images/hero-spain.jpg');
    expect(resolveThemeImageUrl('/images/auth-tower.jpg', false)).toBe('/images/auth-tower.jpg');
    expect(resolveThemeImageUrl('/images/course-cover-spain.jpg', false)).toBe('/images/course-cover-spain.jpg');
    expect(resolveThemeImageUrl('/images/onboarding-arch.jpg', false)).toBe('/images/onboarding-arch.jpg');
  });

  it('switches to matching nighttime watercolor URLs in dark theme', () => {
    expect(resolveThemeImageUrl('/images/hero-spain.jpg', true)).toBe('/images/hero-spain-night.jpg');
    expect(resolveThemeImageUrl('/images/auth-tower.jpg', true)).toBe('/images/auth-tower-night.jpg');
    expect(resolveThemeImageUrl('/images/course-cover-spain.jpg', true)).toBe('/images/course-cover-spain-night.jpg');
    expect(resolveThemeImageUrl('/images/onboarding-arch.jpg', true)).toBe('/images/onboarding-arch-night.jpg');
  });

  it('preserves custom external or uploaded cover URLs untouched in dark theme', () => {
    expect(resolveThemeImageUrl('https://cdn.example.com/custom-cover.jpg', true)).toBe(
      'https://cdn.example.com/custom-cover.jpg',
    );
  });
});
