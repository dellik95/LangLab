import { Component } from '@angular/core';
import { Routes } from '@angular/router';
import { AdminShell } from './admin-shell';

@Component({
  selector: 'll-admin-home-placeholder',
  template: `
    <section>
      <h1 class="text-2xl font-bold">Admin Console</h1>
    </section>
  `,
})
class AdminHomePlaceholder {}

export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    component: AdminShell,
    children: [
      {
        path: '',
        component: AdminHomePlaceholder,
      },
    ],
  },
];
