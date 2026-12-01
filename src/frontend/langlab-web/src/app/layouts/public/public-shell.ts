import { Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';

@Component({
  selector: 'll-public-shell',
  imports: [RouterLink, RouterOutlet],
  template: `
    <div class="min-h-screen flex flex-col bg-[var(--color-surface-canvas)] text-[var(--color-text-primary)]">
      <header class="border-b border-[var(--color-border)] bg-[var(--color-surface-card)]">
        <div class="max-w-6xl mx-auto px-4 h-16 flex items-center justify-between gap-4">
          <a routerLink="/" class="text-lg font-bold tracking-tight text-[var(--color-primary)]">LangLab</a>
          <nav aria-label="Main navigation" class="flex items-center gap-4 text-sm font-medium">
            <a routerLink="/courses" class="hover:text-[var(--color-primary)]">Courses</a>
            <a routerLink="/auth/login" class="hover:text-[var(--color-primary)]">Sign in</a>
            <a
              routerLink="/auth/register"
              class="px-4 py-2 rounded-lg bg-[var(--color-primary)] text-white hover:bg-[var(--color-primary-hover)] transition-colors"
            >
              Get started
            </a>
          </nav>
        </div>
      </header>
      <main id="main-content" class="flex-1">
        <router-outlet />
      </main>
    </div>
  `,
})
export class PublicShell {}
