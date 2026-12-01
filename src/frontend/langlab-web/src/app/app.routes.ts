import { Routes } from '@angular/router';
import { APP_ROUTES } from './core/constants/app.constants';

export const routes: Routes = [
  {
    path: APP_ROUTES.app,
    loadChildren: () => import('./layouts/student/student.routes').then((m) => m.STUDENT_ROUTES),
  },
  {
    path: APP_ROUTES.admin,
    loadChildren: () => import('./layouts/admin/admin.routes').then((m) => m.ADMIN_ROUTES),
  },
  {
    path: APP_ROUTES.root,
    loadChildren: () => import('./layouts/public/public.routes').then((m) => m.PUBLIC_ROUTES),
  },
  {
    path: '**',
    redirectTo: APP_ROUTES.root,
  },
];
