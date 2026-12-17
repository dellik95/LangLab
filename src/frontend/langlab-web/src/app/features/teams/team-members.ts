import { Component } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiCard, UiButton, UiIcon } from '../../shared/ui';
import { TeamPanel } from './team-panel';
import { DatePipe } from '@angular/common';
import { TeamInvite } from './team-invite';
@Component({
  selector: 'll-team-members',
  imports: [TranslatePipe, TeamInvite, DatePipe, UiAlert, UiBadge, UiCard, UiButton, UiIcon],
  host: { class: 'contents' },
  templateUrl: './team-members.html',
})
export class TeamMembers extends TeamPanel {
  protected readonly formatLocale = this.i18n.intlLocale;
  protected removeMember(userId: string) {
    if (!this.progress().members.some(member => member.userId === userId && member.role !== 'Owner')) return;
    return this.run(team => firstValueFrom(this.teamsApi.removeMember(team, userId)), () => {
      this.changed.emit();
      return null;
    });
  }
}
