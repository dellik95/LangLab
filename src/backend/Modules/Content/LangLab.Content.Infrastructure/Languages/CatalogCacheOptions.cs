using LangLab.BuildingBlocks.Infrastructure.Caching;

namespace LangLab.Content.Infrastructure.Languages;

public sealed class CatalogCacheOptions : RedisGenerationOptions
{
    public const string SectionName = "CatalogCache";
    public override string Prefix { get; set; } = "langlab:content:v2";
}
