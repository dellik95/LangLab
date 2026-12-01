import { Component } from '@angular/core';
import { Routes } from '@angular/router';
import { APP_ROUTES } from '../../core/constants/app.constants';
import { OnboardingPage } from '../../features/onboarding/onboarding-page';
import { ProfilePage } from '../../features/profile/profile-page';
import { StudentShell } from './student-shell';

@Component({
  selector: 'll-student-home-placeholder',
  template: `
    <section>
      <h1 class="text-2xl font-bold">Student Workspace</h1>
    </section>
  `,
})
class StudentHomePlaceholder {}

export const STUDENT_ROUTES: Routes = [
  {
    path: APP_ROUTES.root,
    component: StudentShell,
    children: [
      {
        path: APP_ROUTES.root,
        component: StudentHomePlaceholder,
      },
      {
        path: APP_ROUTES.onboarding,
        component: OnboardingPage,
      },
      {
        path: APP_ROUTES.profile,
        component: ProfilePage,
      },
    ],
  },
];
