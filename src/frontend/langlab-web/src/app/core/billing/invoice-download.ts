import { DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { BillingApiService, type InvoiceDto } from './billing-api.service';

export class InvoiceDownload {
  private readonly api = inject(BillingApiService);
  private readonly destroy = inject(DestroyRef);
  readonly busy = signal<string | null>(null);
  readonly failed = signal(false);

  save(invoice: InvoiceDto) {
    if (this.busy()) return;
    this.failed.set(false);
    this.busy.set(invoice.id);
    this.api.downloadInvoicePdf(invoice.id).pipe(
      takeUntilDestroyed(this.destroy),
      finalize(() => this.busy.set(null)),
    ).subscribe({
      next: blob => {
        if (!blob?.size || blob.type !== 'application/pdf') {
          this.failed.set(true);
          return;
        }
        const url = URL.createObjectURL(blob);
        try {
          const link = document.createElement('a');
          link.href = url;
          link.download = invoice.invoiceNumber + '.pdf';
          link.click();
        } finally {
          setTimeout(() => URL.revokeObjectURL(url));
        }
      },
      error: () => this.failed.set(true),
    });
  }
}
