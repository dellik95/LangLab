import { Routes } from '@angular/router';
import { APP_ROUTES } from './core/constants/app.constants';
import { adminGuard, authGuard } from './core/guards/auth.guards';

export const routes: Routes = [
  {
    path: APP_ROUTES.app,
    canActivate: [authGuard],
    loadChildren: () => import('./layouts/student/student.routes').then((m) => m.STUDENT_ROUTES),
  },
  {
    path: APP_ROUTES.admin,
    canActivate: [adminGuard],
    loadChildren: () => import('./layouts/admin/admin.routes').then((m) => m.ADMIN_ROUTES),
  },
  {
    path: APP_ROUTES.root,
    loadChildren: () => import('./layouts/public/public.routes').then((m) => m.PUBLIC_ROUTES),
  },
  {
    path: '**',
    title: 'common.notFoundTitle',
    loadComponent: () =>
      import('./features/public/not-found-page').then((m) => m.NotFoundPage),
  },
];
