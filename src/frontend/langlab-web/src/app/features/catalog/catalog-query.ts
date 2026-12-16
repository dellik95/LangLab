import { PublishedCoursesApiService, CatalogCoursesQueryDto, PagedPublicCatalogDto } from '../../core/content/published-courses-api.service';
import { ParamMap } from '@angular/router';
import { firstValueFrom, fromEvent, Observable, takeUntil } from 'rxjs';
import { normalizeHttpError } from '../../core/api/api-error.model';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';

const CATALOG_PAGE_SIZE = 12;

export function decodeCatalogQuery(params: ParamMap, levels: readonly string[]) {
  const page = Number(params.get('page'));
  const level = params.get('level')?.trim().toUpperCase();
  const language = params.get('language')?.trim().toLowerCase() ?? '';
  return {
    q: params.get('q')?.trim() ?? '',
    level: levels.find(value => value.toUpperCase() === level) ?? '',
    language: /^[a-z]{2,3}(-[a-z0-9]+)*$/.test(language) ? language : '',
    program: params.get('program')?.trim() ?? '',
    page: Number.isSafeInteger(page) && page > 0 ? page : 1,
  };
}

export type CatalogFilters = ReturnType<typeof decodeCatalogQuery>;

interface CatalogRequest {
  readonly filters: CatalogFilters;
  readonly isOnline: boolean;
  readonly offlineOwner?: string;
}

export async function readCatalogResponse<T>(request: Observable<T>, signal: AbortSignal): Promise<T> {
  signal.throwIfAborted();
  try {
    return await firstValueFrom(request.pipe(takeUntil(fromEvent(signal, 'abort'))));
  } finally {
    signal.throwIfAborted();
  }
}

export function canUseOfflineFallback(error: unknown): boolean {
  const { status } = normalizeHttpError(error);
  return status === 0 || status >= 500;
}

export async function loadCatalog(api: PublishedCoursesApiService, offline: OfflineStorageService,
                                  params: CatalogRequest, signal: AbortSignal) {
  const { q, level, language, program, page } = params.filters;
  const query: CatalogCoursesQueryDto = {
    search: q || null, targetLanguage: language || null, instructionLocale: null, levelCode: level || null,
    program: program || null, page, pageSize: CATALOG_PAGE_SIZE,
  };
  const cached = async (): Promise<PagedPublicCatalogDto | null> => {
    if (!params.offlineOwner) return null;
    const packages = await offline.listPackagesForUser(params.offlineOwner);
    signal.throwIfAborted();
    if (params.isOnline && !packages.length) return null;
    const items = offline.buildCatalogCardsFromPackages(packages).filter(course =>
      (!q || [course.title, course.summary, course.program].some(value => value?.toLowerCase().includes(q.toLowerCase()))) &&
      (!level || course.levelCode.toUpperCase() === level.toUpperCase()) &&
      (!language || course.targetLanguage.toLowerCase() === language) &&
      (!program || course.program?.toLowerCase() === program.toLowerCase()));
    return { items, page: 1, totalPages: 1, totalCount: items.length, pageSize: CATALOG_PAGE_SIZE };
  };

  if (!params.isOnline) {
    const data = await cached();
    if (data) return { ...params, data, cached: true };
  }

  signal.throwIfAborted();
  try {
    const data = await readCatalogResponse(api.queryCourses(query), signal);
    return { ...params, data, cached: false };
  } catch (error) {
    signal.throwIfAborted();
    if (!canUseOfflineFallback(error)) throw error;
    const data = await cached();
    if (!data) throw error;
    return { ...params, data, cached: true };
  }
}
