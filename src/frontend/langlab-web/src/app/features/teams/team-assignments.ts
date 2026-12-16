import { Component, computed, inject, linkedSignal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiSelect, UiStateBox } from '../../shared/ui';
import { TeamPanel } from './team-panel';
import { rxResource } from '@angular/core/rxjs-interop';
import { TeamCourses } from '../../core/teams/team-courses';
import type { UiSelectOption } from '../../shared/ui';
@Component({
  selector: 'll-team-assignments',
  imports: [TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiSelect, UiStateBox],
  host: { class: 'contents' },
  templateUrl: './team-assignments.html',
})
export class TeamAssignments extends TeamPanel {
  private readonly teamCourses = inject(TeamCourses);
  protected readonly selectedCourseId = linkedSignal({ source: () => this.progress().team.id, computation: () => '' });

  protected readonly coursesResource = rxResource({
    params: () => this.canManage() ? this.progress().team.targetLanguage : undefined,
    stream: ({ params }) => this.teamCourses.forLanguage(params),
  });
  protected readonly courseOptions = computed<readonly UiSelectOption[]>(() =>
    (this.coursesResource.hasValue() ? this.coursesResource.value() : []).map((c) => ({
      value: c.id,
      label: c.title,
      badge: c.levelCode,
    })),
  );

  protected assignCourse() {
    const id = this.selectedCourseId();
    if (!this.courseOptions().some(item => item.value === id)) return;
    return this.run(team => firstValueFrom(this.teamsApi.assignCourse(team, id)), () => {
      this.selectedCourseId.set('');
      this.changed.emit();
      return this.i18n.translate('notices.assigned');
    });
  }
}
