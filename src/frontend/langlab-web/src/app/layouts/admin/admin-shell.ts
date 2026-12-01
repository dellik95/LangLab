import { Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';

@Component({
  selector: 'll-admin-shell',
  imports: [RouterLink, RouterOutlet],
  template: `
    <div class="min-h-screen flex bg-[var(--color-surface-canvas)] text-[var(--color-text-primary)]">
      <aside class="w-64 shrink-0 bg-[var(--color-admin-sidebar)] text-white p-4">
        <a routerLink="/admin" class="block text-lg font-bold mb-6">LangLab Admin</a>
        <nav aria-label="Admin navigation" class="space-y-1 text-sm font-medium">
          <a routerLink="/admin" class="block px-3 py-2 rounded-lg hover:bg-[var(--color-admin-sidebar-active)]">Overview</a>
          <a routerLink="/admin/courses" class="block px-3 py-2 rounded-lg hover:bg-[var(--color-admin-sidebar-active)]">Courses</a>
          <a routerLink="/admin/users" class="block px-3 py-2 rounded-lg hover:bg-[var(--color-admin-sidebar-active)]">Users</a>
        </nav>
      </aside>
      <main id="main-content" class="flex-1 p-6">
        <router-outlet />
      </main>
    </div>
  `,
})
export class AdminShell {}
