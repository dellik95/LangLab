using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface IInvoicePdfRenderer
{
    byte[] Generate(Invoice invoice);
}
