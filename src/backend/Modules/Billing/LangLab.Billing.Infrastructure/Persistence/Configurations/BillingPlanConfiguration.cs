using LangLab.Billing.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class BillingPlanConfiguration : IEntityTypeConfiguration<BillingPlan>
{
    private const int CodeMaxLength = 32;
    private const int NameMaxLength = 100;
    private const int CurrencyMaxLength = 8;
    private const int StripeMonthlyPriceIdMaxLength = 128;
    private const int StripeAnnualPriceIdMaxLength = 128;
    private const string TableName = "Plans";

    private static readonly Guid FreeId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private const int FreeMonthlyCents = 0;
    private const int FreeAnnualCents = 0;
    private const int FreeDisplayOrder = 1;
    private const string FreeFeatures = """["courses.a1_a2","practice.basic","vocab.basic","streak.1_freeze"]""";

    private static readonly Guid PremiumId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private const int PremiumMonthlyCents = 999;
    private const int PremiumAnnualCents = 9588;
    private const int PremiumDisplayOrder = 2;
    private const string PremiumFeatures = """["courses.all_levels","practice.unlimited","srs.fsrs5","ai.all_tools","streak.2_freezes"]""";

    private static readonly Guid TeamId = Guid.Parse("20000000-0000-0000-0000-000000000003");
    private const int TeamMonthlyCents = 1999;
    private const int TeamAnnualCents = 19188;
    private const int TeamDisplayOrder = 3;
    private const string TeamFeatures = """["courses.all_levels","practice.unlimited","srs.fsrs5","ai.extended_quota","team.reports"]""";

    public void Configure(EntityTypeBuilder<BillingPlan> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Code).HasMaxLength(CodeMaxLength).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(NameMaxLength).IsRequired();
        entity.Property(x => x.Currency).HasMaxLength(CurrencyMaxLength).IsRequired();
        entity.Property(x => x.StripeMonthlyPriceId).HasMaxLength(StripeMonthlyPriceIdMaxLength);
        entity.Property(x => x.StripeAnnualPriceId).HasMaxLength(StripeAnnualPriceIdMaxLength);
        entity.Property(x => x.FeaturesJson).IsRequired();
        entity.HasIndex(x => x.Code).IsUnique();

        entity.HasData(
            BillingPlan.Create(FreeId, PlanCodes.Free, PlanCodes.GetDisplayName(PlanCodes.Free),
                FreeMonthlyCents, FreeAnnualCents, FreeFeatures, FreeDisplayOrder),
            BillingPlan.Create(PremiumId, PlanCodes.Premium, PlanCodes.GetDisplayName(PlanCodes.Premium),
                PremiumMonthlyCents, PremiumAnnualCents, PremiumFeatures, PremiumDisplayOrder),
            BillingPlan.Create(TeamId, PlanCodes.Team, PlanCodes.GetDisplayName(PlanCodes.Team),
                TeamMonthlyCents, TeamAnnualCents, TeamFeatures, TeamDisplayOrder));
    }
}
