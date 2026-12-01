import { Component } from '@angular/core';
import { Routes } from '@angular/router';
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
    path: '',
    component: StudentShell,
    children: [
      {
        path: '',
        component: StudentHomePlaceholder,
      },
    ],
  },
];
