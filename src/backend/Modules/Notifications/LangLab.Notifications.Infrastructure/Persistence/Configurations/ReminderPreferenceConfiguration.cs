using LangLab.Notifications.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Notifications.Infrastructure.Persistence.Configurations;

internal sealed class ReminderPreferenceConfiguration : IEntityTypeConfiguration<ReminderPreference>
{
    private const int PreferredLocalTimeMaxLength = 8;
    private const int TimezoneMaxLength = 64;
    private const int DaysOfWeekCsvMaxLength = 64;
    private const int QuietHoursStartMaxLength = 8;
    private const int QuietHoursEndMaxLength = 8;
    private const int UnsubscribeTokenMaxLength = 128;
    private const string TableName = "ReminderPreferences";

    public void Configure(EntityTypeBuilder<ReminderPreference> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.PreferredLocalTime).HasMaxLength(PreferredLocalTimeMaxLength).IsRequired();
        entity.Property(x => x.Timezone).HasMaxLength(TimezoneMaxLength).IsRequired();
        entity.Property(x => x.DaysOfWeekCsv).HasMaxLength(DaysOfWeekCsvMaxLength).IsRequired();
        entity.Property(x => x.QuietHoursStart).HasMaxLength(QuietHoursStartMaxLength).IsRequired();
        entity.Property(x => x.QuietHoursEnd).HasMaxLength(QuietHoursEndMaxLength).IsRequired();
        entity.Property(x => x.UnsubscribeToken).HasMaxLength(UnsubscribeTokenMaxLength).IsRequired();
        entity.HasIndex(x => x.UserId).IsUnique();
        entity.HasIndex(x => x.UnsubscribeToken).IsUnique();
    }
}
