using LangLab.BuildingBlocks.Infrastructure.Caching;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class IdentityCacheOptions : RedisGenerationOptions
{
    public const string SectionName = "IdentityCache";
    public override string Prefix { get; set; } = "langlab:identity:v1";
}
