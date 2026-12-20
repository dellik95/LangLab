namespace LangLab.BuildingBlocks.Application.Configuration;

public sealed class PublicAppOptions
{
    public const string SectionName = "PublicApp";
    public string BaseUrl { get; init; } = "http://localhost:4200";
}
