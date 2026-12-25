namespace LangLab.Billing.Application;

/// <summary>One scoped implementation shares a unit of work across the billing ports.</summary>
public interface IBillingRepository : IBillingReports, ISubscriptionStore, ICheckoutStore, IPaymentStore;
