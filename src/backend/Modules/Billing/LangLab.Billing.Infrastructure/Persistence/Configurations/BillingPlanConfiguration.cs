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
    private const string FreeFeatures = """["courses.all_levels","practice.unlimited","vocab.tap_translate","srs.fsrs5","streak.1_freeze"]""";

    private static readonly Guid ProId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private const int ProMonthlyCents = 999;
    private const int ProAnnualCents = 9588;
    private const int ProDisplayOrder = 2;
    private const string ProFeatures = """["courses.all_levels","practice.unlimited","vocab.tap_translate","srs.fsrs5","speech.neural_tts","ai.all_tools","analytics.advanced","mobile.offline","streak.2_freezes"]""";

    private static readonly Guid UltraId = Guid.Parse("20000000-0000-0000-0000-000000000004");
    private const int UltraMonthlyCents = 1999;
    private const int UltraAnnualCents = 19188;
    private const int UltraDisplayOrder = 3;
    private const string UltraFeatures = """["courses.all_levels","practice.unlimited","vocab.tap_translate","srs.fsrs5","speech.neural_tts","ai.all_tools","ai.extended_quota","analytics.advanced","mobile.offline","streak.2_freezes"]""";

    private static readonly Guid TeamId = Guid.Parse("20000000-0000-0000-0000-000000000003");
    private const int TeamMonthlyCents = 0;
    private const int TeamAnnualCents = 0;
    private const int TeamDisplayOrder = 4;
    private const string TeamFeatures = """["courses.all_levels","practice.unlimited","vocab.tap_translate","srs.fsrs5","speech.neural_tts","ai.all_tools","ai.extended_quota","analytics.advanced","mobile.offline","streak.2_freezes","team.reports"]""";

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
            BillingPlan.Create(ProId, PlanCodes.Pro, PlanCodes.GetDisplayName(PlanCodes.Pro),
                ProMonthlyCents, ProAnnualCents, ProFeatures, ProDisplayOrder),
            BillingPlan.Create(UltraId, PlanCodes.Ultra, PlanCodes.GetDisplayName(PlanCodes.Ultra),
                UltraMonthlyCents, UltraAnnualCents, UltraFeatures, UltraDisplayOrder),
            BillingPlan.Create(TeamId, PlanCodes.Team, PlanCodes.GetDisplayName(PlanCodes.Team),
                TeamMonthlyCents, TeamAnnualCents, TeamFeatures, TeamDisplayOrder));
    }
}
