namespace LangLab.BuildingBlocks.Domain.Compliance;

public static class EuDataResidencyValidator
{
    private static readonly HashSet<string> ApprovedEuRegions = new(StringComparer.OrdinalIgnoreCase)
    {
        "swedencentral",
        "francecentral",
        "westeurope",
        "northeurope",
        "germanywestcentral",
        "italynorth",
        "spaincentral",
        "polandcentral",
        "norwayeast",
        "switzerlandnorth"
    };

    public static bool IsApprovedEuRegion(string? region) =>
        !string.IsNullOrWhiteSpace(region) && ApprovedEuRegions.Contains(region.Trim());
}
