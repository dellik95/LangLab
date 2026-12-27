import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { PublicShell } from './public-shell';

export const PUBLIC_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: PublicShell,
    children: [
      {
        path: APP_ROUTES.root,
        loadComponent: () =>
          import('../../features/landing/landing-page').then((m) => m.LandingPage),
      },
      {
        path: APP_ROUTES.courses,
        loadComponent: () =>
          import('../../features/catalog/catalog-page').then((m) => m.CatalogPage),
        data: { publicPreview: true },
      },
      {
        path: `${APP_ROUTES.courses}/:slug`,
        loadComponent: () =>
          import('../../features/catalog/course-detail-page').then((m) => m.CourseDetailPage),
      },
      {
        path: 'learn/:languageSlug',
        loadComponent: () =>
          import('../../features/landing/language-landing-page').then((m) => m.LanguageLandingPage),
      },
      {
        path: 'pricing',
        loadComponent: () =>
          import('../../features/pricing/pricing-page').then((m) => m.PricingPage),
      },
      {
        path: 'pricing/success',
        loadComponent: () =>
          import('../../features/pricing/pricing-result-page').then((m) => m.PricingResultPage),
        data: { mode: 'success' },
      },
      {
        path: 'pricing/cancel',
        loadComponent: () =>
          import('../../features/pricing/pricing-result-page').then((m) => m.PricingResultPage),
        data: { mode: 'cancel' },
      },
      {
        path: 'unsubscribe',
        loadComponent: () =>
          import('../../features/public/unsubscribe-page').then((m) => m.UnsubscribePage),
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.login}`,
        loadComponent: () =>
          import('../../features/auth/login/login-page').then((m) => m.LoginPage),
      },
      {
        path: `${APP_ROUTES.auth}/oidc-callback`,
        loadComponent: () =>
          import('../../features/auth/oidc-callback/oidc-callback-page').then(
            (m) => m.OidcCallbackPage,
          ),
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.register}`,
        loadComponent: () =>
          import('../../features/auth/register/register-page').then((m) => m.RegisterPage),
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.verifyEmail}`,
        loadComponent: () =>
          import('../../features/auth/verify-email/verify-email-page').then(
            (m) => m.VerifyEmailPage,
          ),
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.forgotPassword}`,
        loadComponent: () =>
          import('../../features/auth/forgot-password/forgot-password-page').then(
            (m) => m.ForgotPasswordPage,
          ),
      },
      {
        path: `${APP_ROUTES.auth}/${APP_ROUTES.resetPassword}`,
        loadComponent: () =>
          import('../../features/auth/reset-password/reset-password-page').then(
            (m) => m.ResetPasswordPage,
          ),
      },
      {
        path: `${APP_ROUTES.legal}/${APP_ROUTES.privacy}`,
        title: 'legal.privacyTitle',
        loadComponent: () =>
          import('../../features/legal/legal-page').then((m) => m.LegalPage),
        data: { documentType: 'privacy' },
      },
      {
        path: `${APP_ROUTES.legal}/${APP_ROUTES.terms}`,
        title: 'legal.termsTitle',
        loadComponent: () =>
          import('../../features/legal/legal-page').then((m) => m.LegalPage),
        data: { documentType: 'terms' },
      },
      {
        path: `${APP_ROUTES.legal}/cookies`,
        redirectTo: `${APP_ROUTES.legal}/${APP_ROUTES.privacy}`,
        pathMatch: 'full',
      },
    ],
  },
];
