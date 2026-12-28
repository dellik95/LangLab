using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Notifications.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Notifications.Infrastructure.Persistence.Configurations;

internal sealed class ReminderDeliveryConfiguration : IEntityTypeConfiguration<ReminderDelivery>
{
    private const int ReminderTypeMaxLength = 32;
    private const int LocalDateMaxLength = 16;
    private const int ChannelMaxLength = 16;
    private const string TableName = "ReminderDeliveries";

    public void Configure(EntityTypeBuilder<ReminderDelivery> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ReminderType).HasMaxLength(ReminderTypeMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LocalDate).HasMaxLength(LocalDateMaxLength).IsRequired();
        entity.Property(x => x.Channel).HasMaxLength(ChannelMaxLength).IsRequired();
        entity.HasIndex(x => new { x.UserId, x.ReminderType, x.TargetLanguage, x.LocalDate }).IsUnique();
    }
}
