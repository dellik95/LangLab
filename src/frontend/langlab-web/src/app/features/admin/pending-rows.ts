import { signal } from '@angular/core';

export class PendingRows {
  private readonly rows = signal<ReadonlySet<string>>(new Set());

  has(id: string) {
    return this.rows().has(id);
  }

  start(id: string) {
    if (this.has(id)) return false;
    this.rows.update((rows) => new Set(rows).add(id));
    return true;
  }

  finish(id: string) {
    this.rows.update((rows) => {
      const next = new Set(rows);
      next.delete(id);
      return next;
    });
  }
}
