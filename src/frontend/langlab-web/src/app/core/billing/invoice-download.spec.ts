import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { BillingApiService, type InvoiceDto } from './billing-api.service';
import { InvoiceDownload } from './invoice-download';

it('allows retry after a missing invoice and releases the successful PDF URL', async () => {
  const api = vi.fn().mockReturnValueOnce(throwError(() => ({ status: 404 })))
    .mockReturnValue(of(new Blob(['%PDF'], { type: 'application/pdf' })));
  TestBed.configureTestingModule({ providers: [{ provide: BillingApiService, useValue: { downloadInvoicePdf: api } }] });
  const action = TestBed.runInInjectionContext(() => new InvoiceDownload());
  const invoice = { id: 'one', invoiceNumber: 'test' } as InvoiceDto;
  const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});
  const revokeObjectURL = vi.fn();
  vi.stubGlobal('URL', class extends URL {
    static override createObjectURL = () => 'blob:invoice';
    static override revokeObjectURL = revokeObjectURL;
  });
  try {
    action.save(invoice);
    expect(action.failed()).toBe(true);
    expect(click).not.toHaveBeenCalled();
    action.save(invoice);
    expect(action.failed()).toBe(false);
    expect(click).toHaveBeenCalledOnce();
    await vi.waitFor(() => expect(revokeObjectURL).toHaveBeenCalledWith('blob:invoice'));
  } finally {
    vi.unstubAllGlobals();
    click.mockRestore();
  }
});
