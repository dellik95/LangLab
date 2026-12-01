import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { LandingPage } from '../../features/landing/landing-page';
import { LegalPage } from '../../features/legal/legal-page';
import { PublicShell } from './public-shell';

export const PUBLIC_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: PublicShell,
    children: [
      {
        path: APP_ROUTES.root,
        component: LandingPage,
      },
      {
        path: `${APP_ROUTES.legal}/${APP_ROUTES.privacy}`,
        component: LegalPage,
        data: { documentType: 'privacy' },
      },
      {
        path: `${APP_ROUTES.legal}/${APP_ROUTES.terms}`,
        component: LegalPage,
        data: { documentType: 'terms' },
      },
    ],
  },
];
