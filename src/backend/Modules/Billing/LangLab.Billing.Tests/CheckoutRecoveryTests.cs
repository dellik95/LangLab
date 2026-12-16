using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Domain.Tax;
using Xunit;

namespace LangLab.Billing.Tests;

public sealed class CheckoutRecoveryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void InterruptedRequest_ResumesAfterDeadline_ThenBindsOnceAndHonorsStripeExpiry()
    {
        var intent = NewIntent();
        var version = intent.Version;
        Assert.False(intent.TryResume(Now));
        Assert.True(intent.TryResume(intent.AttemptUntilUtc!.Value));
        Assert.NotEqual(version, intent.Version);
        var expires = Now.AddMinutes(30);
        var consent = intent.AttachSession("cs_first", "https://checkout.example.invalid/session", expires);
        Assert.NotNull(consent);
        Assert.Equal(Now, consent.AcceptedAtUtc);
        Assert.Null(intent.MaskedIp);
        Assert.Null(intent.AttemptUntilUtc);
        Assert.Null(intent.AttachSession("cs_first"));
        Assert.Throws<InvalidOperationException>(() => intent.AttachSession("cs_other"));
        Assert.False(intent.TryResume(Now.AddMinutes(5)));
        Assert.True(intent.CanReplay(expires.AddTicks(-1)));
        Assert.False(intent.CanReplay(expires));
        intent.ForgetTransientData();
        Assert.Null(intent.CheckoutUrl);
        Assert.Equal("cs_first", intent.Subscription.CheckoutSessionId);
    }

    [Fact]
    public void DeletionRequest_PreventsReopeningAnInterruptedSession()
    {
        var intent = NewIntent();
        intent.Subscription.RequestCancellationForDeletion(Guid.NewGuid(), Now);
        intent.ForgetTransientData();
        Assert.False(intent.TryResume(Now.AddMinutes(5)));
        Assert.False(intent.CanReplay(Now));
        Assert.Null(intent.MaskedIp);
    }

    [Fact]
    public void UnresolvedEvent_BacksOffAcrossAttempts_ThenRequiresReviewUntilResolved()
    {
        var receipt = BillingWebhookEvent.Create(BillingProviders.Stripe, "evt_pending", "invoice.paid", "hash", Now);
        var now = Now;
        Assert.False(receipt.TryScheduleReconciliation(now));
        for (var attempt = 1; attempt <= 16; attempt++)
        {
            Assert.True(receipt.NextReconciliationAtUtc > now);
            now = receipt.NextReconciliationAtUtc.Value;
            Assert.True(receipt.TryScheduleReconciliation(now));
            Assert.Equal(attempt, receipt.ReconciliationAttempts);
            Assert.False(receipt.TryScheduleReconciliation(now));
        }
        Assert.True(receipt.RequiresReview);
        Assert.Null(receipt.NextReconciliationAtUtc);
        Assert.False(receipt.TryScheduleReconciliation(now.AddDays(1)));
        receipt.MarkProcessed(now);
        Assert.False(receipt.RequiresReview);
        Assert.False(receipt.TryScheduleReconciliation(now.AddDays(1)));
    }

    private static CheckoutIntent NewIntent() =>
        CheckoutIntent.Start(Guid.NewGuid(), "key-hash", "body-hash", "premium", BillingCycle.Monthly,
            BillingProviders.Stripe, EuVatCalculator.CalculateFromGrossCents(999, "DE", null), "127.0.0.0", Now);
}
