import type { HandbookBlock, HandbookSection } from './handbook.models';

export function sectionSurfaceClass(sec: HandbookSection): string {
  const surface = sec.layout?.surface ?? 'card';
  const spacing = sec.layout?.spacing ?? 'normal';
  const pad =
    spacing === 'compact'
      ? 'p-3 sm:p-5 space-y-3.5'
      : spacing === 'relaxed'
        ? 'p-5 sm:p-9 space-y-7'
        : 'p-3.5 sm:p-7 space-y-5';

  if (surface === 'flat') {
    return `scroll-mt-24 ${spacing === 'compact' ? 'space-y-3.5' : spacing === 'relaxed' ? 'space-y-7' : 'space-y-5'}`;
  }
  if (surface === 'highlighted') {
    return `scroll-mt-24 rounded-3xl border border-[var(--color-primary)]/30 bg-gradient-to-br from-[var(--color-pastel-lavender)]/45 via-[var(--color-surface-card)] to-[var(--color-surface-card)] shadow-xs ${pad}`;
  }
  return `scroll-mt-24 rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] shadow-2xs ${pad}`;
}

export function sectionBlocksGridClass(sec: HandbookSection): string {
  const cols = sec.layout?.columns ?? 1;
  const spacing = sec.layout?.spacing ?? 'normal';
  const gap = spacing === 'compact' ? 'gap-3' : spacing === 'relaxed' ? 'gap-7' : 'gap-5';
  if (cols === 3) return `grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 ${gap} items-start`;
  if (cols === 2) return `grid grid-cols-1 md:grid-cols-2 ${gap} items-start`;
  return `grid grid-cols-1 ${gap}`;
}

export function blockGridSpanClass(block: HandbookBlock, sectionColumns: 1 | 2 | 3 = 1): string {
  if (sectionColumns === 1) return 'col-span-1';
  const span = block.layout?.colSpan ?? 'full';
  if (span === 'full') return sectionColumns === 3 ? 'md:col-span-2 lg:col-span-3' : 'md:col-span-2';
  if (span === 3) return sectionColumns === 3 ? 'md:col-span-2 lg:col-span-3' : 'md:col-span-2';
  if (span === 2) return 'md:col-span-2';
  return 'col-span-1';
}
