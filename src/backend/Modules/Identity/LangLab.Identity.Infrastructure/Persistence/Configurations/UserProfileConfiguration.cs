using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    private const int ThemeMaxLength = 32;
    private const string TableName = "UserProfiles";

    public void Configure(EntityTypeBuilder<UserProfile> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.UserId);
        entity.Property(x => x.DisplayName).HasMaxLength(ValidationLimits.DisplayNameMaxLength).IsRequired();
        entity.Property(x => x.UiLocale).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.NativeLanguage).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.Timezone).HasMaxLength(IdentityLimits.TimezoneMaxLength).IsRequired();
        entity.Property(x => x.Theme).HasConversion<string>().HasMaxLength(ThemeMaxLength).IsRequired();
        entity.Property(x => x.ActiveTargetLanguage).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.RowVersion).IsRowVersion();
    }
}
