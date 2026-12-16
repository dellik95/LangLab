import { Component, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiButton, UiIcon, UiInput, UiAlert } from '../../shared/ui';
import { TeamPanel } from './team-panel';
import type { TeamInviteCreatedDto } from '../../core/teams/teams-api.service';
@Component({
  selector: 'll-team-invite',
  imports: [TranslatePipe, UiButton, UiIcon, UiInput, UiAlert],
  host: { class: 'contents' },
  templateUrl: './team-invite.html',
})
export class TeamInvite extends TeamPanel {
  protected readonly inviteEmail = signal('');
  protected readonly createdInvite = signal<TeamInviteCreatedDto | null>(null);
  protected sendInvite() {
    const email = this.inviteEmail().trim();
    if (!email.includes('@')) return;
    this.createdInvite.set(null);
    return this.run(team => firstValueFrom(this.teamsApi.createInvite(team, email)), created => {
      this.createdInvite.set(created);
      this.inviteEmail.set('');
      return this.i18n.translate('notices.invite', { email: created.email });
    });
  }
}
