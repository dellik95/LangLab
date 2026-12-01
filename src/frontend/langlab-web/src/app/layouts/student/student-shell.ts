import { Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';

@Component({
  selector: 'll-student-shell',
  imports: [RouterLink, RouterOutlet],
  template: `
    <div class="min-h-screen flex bg-[var(--color-surface-canvas)] text-[var(--color-text-primary)]">
      <aside class="w-64 shrink-0 border-r border-[var(--color-border)] bg-[var(--color-surface-card)] p-4">
        <a routerLink="/app" class="block text-lg font-bold text-[var(--color-primary)] mb-6">LangLab</a>
        <nav aria-label="Student navigation" class="space-y-1 text-sm font-medium">
          <a routerLink="/app" class="block px-3 py-2 rounded-lg hover:bg-[var(--color-primary-soft)]">Dashboard</a>
          <a routerLink="/courses" class="block px-3 py-2 rounded-lg hover:bg-[var(--color-primary-soft)]">Courses</a>
        </nav>
      </aside>
      <main id="main-content" class="flex-1 p-6">
        <router-outlet />
      </main>
    </div>
  `,
})
export class StudentShell {}
