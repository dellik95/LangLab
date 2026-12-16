import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';

export interface ExtractSourceResponseDto {
  readonly fileName: string;
  readonly sourceFormat: string;
  readonly unitCount: number;
  readonly unitLabel: string;
  readonly extractedText: string;
  readonly characterCount: number;
  readonly wasTruncated: boolean;
  readonly warnings: readonly string[];
}

export interface GenerateCourseBlueprintRequestDto {
  readonly sourceTitle: string;
  readonly sourceText: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly targetAudience: string;
  readonly pedagogicalStyle: string;
  readonly outlineOnly?: boolean;
  readonly desiredModulesCount: number;
  readonly lessonsPerModule: number;
  readonly additionalInstructions: string | null;
}

export interface BlueprintLessonDto {
  readonly title: string;
  readonly summary: string;
  readonly contentJson: string;
  readonly theoryText: string;
  readonly examplesText: string;
}

export interface BlueprintModuleDto {
  readonly title: string;
  readonly summary: string;
  readonly lessons: readonly BlueprintLessonDto[];
}

export interface CourseBlueprintResponseDto {
  readonly title: string;
  readonly slug: string;
  readonly summary: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly targetAudience: string;
  readonly pedagogicalStyle: string;
  readonly modules: readonly BlueprintModuleDto[];
  readonly providerName: string;
  readonly modelName: string;
  readonly inputTokens: number;
  readonly outputTokens: number;
}

export interface CommitCourseBlueprintRequestDto {
  readonly title: string;
  readonly slug: string | null;
  readonly summary: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly targetAudience: string | null;
  readonly pedagogicalStyle: string | null;
  readonly modules: readonly BlueprintModuleDto[];
}

export interface CommitCourseBlueprintResponseDto {
  readonly courseId: string;
  readonly slug: string;
  readonly title: string;
  readonly modulesCreated: number;
  readonly lessonsCreated: number;
}

export interface GenerateLessonBlocksRequestDto {
  readonly topicOrTitle: string;
  readonly sourceText: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelCode: string;
  readonly targetAudience: string;
  readonly pedagogicalStyle: string;
  readonly moduleTitle?: string;
  readonly lessonFocus?: string;
  readonly existingHandbookJson: string | null;
}

export interface GenerateLessonBlocksResponseDto {
  readonly title: string;
  readonly summary: string;
  readonly contentJson: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly providerName: string;
  readonly modelName: string;
}

export interface CustomBlockTemplateDto {
  readonly id: string;
  readonly name: string;
  readonly description: string;
  readonly category: string;
  readonly iconName: string;
  readonly targetLanguage: string | null;
  readonly blockJson: string;
  readonly createdAtUtc: string;
  readonly updatedAtUtc: string;
}

export interface SaveCustomBlockTemplateRequestDto {
  readonly name: string;
  readonly description: string | null;
  readonly category: string | null;
  readonly iconName: string | null;
  readonly targetLanguage: string | null;
  readonly blockJson: string;
}

@Service()
export class CourseStudioApiService {
  private readonly http = inject(HttpClient);

  extractStudioSource(file: File): Observable<ExtractSourceResponseDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<ExtractSourceResponseDto>('/api/admin/cms/studio/extract-source', formData);
  }

  generateCourseBlueprint(payload: GenerateCourseBlueprintRequestDto): Observable<CourseBlueprintResponseDto> {
    return this.http.post<CourseBlueprintResponseDto>('/api/admin/cms/studio/generate-course-blueprint', payload);
  }

  commitCourseBlueprint(payload: CommitCourseBlueprintRequestDto): Observable<CommitCourseBlueprintResponseDto> {
    return this.http.post<CommitCourseBlueprintResponseDto>('/api/admin/cms/studio/commit-course-blueprint', payload);
  }

  generateLessonBlocks(payload: GenerateLessonBlocksRequestDto): Observable<GenerateLessonBlocksResponseDto> {
    return this.http.post<GenerateLessonBlocksResponseDto>('/api/admin/cms/studio/generate-lesson-blocks', payload);
  }

  listBlockTemplates(targetLanguage?: string): Observable<readonly CustomBlockTemplateDto[]> {
    let params = new HttpParams();
    if (targetLanguage) params = params.set('targetLanguage', targetLanguage);
    return this.http.get<readonly CustomBlockTemplateDto[]>('/api/admin/cms/block-templates', { params });
  }

  createBlockTemplate(payload: SaveCustomBlockTemplateRequestDto): Observable<CustomBlockTemplateDto> {
    return this.http.post<CustomBlockTemplateDto>('/api/admin/cms/block-templates', payload);
  }

  deleteBlockTemplate(id: string): Observable<void> {
    return this.http.delete<void>(`/api/admin/cms/block-templates/${encodeURIComponent(id)}`);
  }
}
