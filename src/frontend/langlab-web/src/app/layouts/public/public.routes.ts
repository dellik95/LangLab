import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { ForgotPasswordPage } from '../../features/auth/forgot-password/forgot-password-page';
import { LoginPage } from '../../features/auth/login/login-page';
import { OidcCallbackPage } from '../../features/auth/oidc-callback/oidc-callback-page';
import { RegisterPage } from '../../features/auth/register/register-page';
import { ResetPasswordPage } from '../../features/auth/reset-password/reset-password-page';
import { VerifyEmailPage } from '../../features/auth/verify-email/verify-email-page';
import { CatalogPage } from '../../features/catalog/catalog-page';
import { CourseDetailPage } from '../../features/catalog/course-detail-page';
import { LandingPage } from '../../features/landing/landing-page';
import { LanguageLandingPage } from '../../features/landing/language-landing-page';
import { LegalPage } from '../../features/legal/legal-page';
import { PricingPage } from '../../features/pricing/pricing-page';
import { PricingResultPage } from '../../features/pricing/pricing-result-page';
import { UnsubscribePage } from '../../features/public/unsubscribe-page';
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
        path: 'learn/:languageSlug',
        component: LanguageLandingPage,
      },
      {
        path: 'pricing',
        component: PricingPage,
      },
      {
        path: 'pricing/success',
        component: PricingResultPage,
        data: { mode: 'success' },
      },
      {
        path: 'pricing/cancel',
        component: PricingResultPage,
        data: { mode: 'cancel' },
      },
      {
        path: 'unsubscribe',
        component: UnsubscribePage,
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.login}`,
        component: LoginPage,
      },
      {
        path: `${APP_ROUTES.auth}/oidc-callback`,
        component: OidcCallbackPage,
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
