import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAppShell, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-student-shell',
  imports: [RouterLink, TranslatePipe, UiAppShell, UiLink],
  templateUrl: './student-shell.html',
})
export class StudentShell {
  private readonly router = inject(Router);
  protected readonly searchQuery = signal('');

  protected onSearchInput(event: Event): void {
    this.searchQuery.set((event.target as HTMLInputElement).value);
  }

  protected clearSearch(): void {
    this.searchQuery.set('');
  }

  protected onSearchSubmit(event: Event): void {
    event.preventDefault();
    const query = this.searchQuery().trim();
    void this.router.navigate(['/app/courses'], {
      queryParams: { q: query || null },
    });
  }
}
