import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { ForgotPasswordPage } from '../../features/auth/forgot-password/forgot-password-page';
import { LoginPage } from '../../features/auth/login/login-page';
import { RegisterPage } from '../../features/auth/register/register-page';
import { ResetPasswordPage } from '../../features/auth/reset-password/reset-password-page';
import { VerifyEmailPage } from '../../features/auth/verify-email/verify-email-page';
import { CatalogPage } from '../../features/catalog/catalog-page';
import { CourseDetailPage } from '../../features/catalog/course-detail-page';
import { LandingPage } from '../../features/landing/landing-page';
import { LegalPage } from '../../features/legal/legal-page';
import { ComingSoonPage, ComingSoonRouteData } from '../../shared/ui';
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
        path: APP_ROUTES.courses,
        component: CatalogPage,
        data: { publicPreview: true },
      },
      {
        path: `${APP_ROUTES.courses}/:slug`,
        component: CourseDetailPage,
      },
      {
        path: 'pricing',
        component: ComingSoonPage,
        data: {
          titleKey: 'nav.pricing',
          subtitleKey: 'placeholder.pricingDesc',
          icon: '💎',
          ctaRoute: '/auth/register',
          ctaLabelKey: 'landing.primaryCta',
        } satisfies ComingSoonRouteData,
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.login}`,
        component: LoginPage,
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.register}`,
        component: RegisterPage,
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.verifyEmail}`,
        component: VerifyEmailPage,
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.forgotPassword}`,
        component: ForgotPasswordPage,
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.resetPassword}`,
        component: ResetPasswordPage,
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
