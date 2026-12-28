using LangLab.Notifications.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Notifications.Infrastructure.Persistence.Configurations;

internal sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    private const int EndpointMaxLength = 1024;
    private const int P256dhMaxLength = 256;
    private const int AuthMaxLength = 128;
    private const int UserAgentMaxLength = 256;
    private const string TableName = "PushSubscriptions";

    public void Configure(EntityTypeBuilder<PushSubscription> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Endpoint).HasMaxLength(EndpointMaxLength).IsRequired();
        entity.Property(x => x.P256dh).HasMaxLength(P256dhMaxLength).IsRequired();
        entity.Property(x => x.Auth).HasMaxLength(AuthMaxLength).IsRequired();
        entity.Property(x => x.UserAgent).HasMaxLength(UserAgentMaxLength);
        entity.HasIndex(x => x.UserId);
    }
}
