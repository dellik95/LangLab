import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { TargetText, UiBadge, UiCard } from '../../shared/ui';

@Component({
  selector: 'll-landing-page',
  imports: [RouterLink, TranslatePipe, UiBadge, UiCard, TargetText],
  templateUrl: './landing-page.html',
})
export class LandingPage {}
