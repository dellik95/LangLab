using LangLab.Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class BillingPlanStateConfiguration : IEntityTypeConfiguration<BillingPlanState>
{
    private const string TableName = "PlanStates";

    public void Configure(EntityTypeBuilder<BillingPlanState> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.UserId);
        entity.Property(x => x.UserId).ValueGeneratedNever();
        entity.Property(x => x.Revision).IsConcurrencyToken();
    }
}
