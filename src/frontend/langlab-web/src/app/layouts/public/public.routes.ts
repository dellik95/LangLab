import { Component } from '@angular/core';
import { Routes } from '@angular/router';
import { PublicShell } from './public-shell';

@Component({
  selector: 'll-public-home-placeholder',
  template: `
    <section class="max-w-4xl mx-auto px-4 py-16">
      <h1 class="text-3xl font-bold tracking-tight">LangLab</h1>
      <p class="mt-3 text-[var(--color-text-secondary)]">Multi-language learning platform.</p>
    </section>
  `,
})
class PublicHomePlaceholder {}

export const PUBLIC_ROUTES: Routes = [
  {
    path: '',
    component: PublicShell,
    children: [
      {
        path: '',
        component: PublicHomePlaceholder,
      },
    ],
  },
];
