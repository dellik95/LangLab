using Microsoft.AspNetCore.Routing;

namespace LangLab.BuildingBlocks.Presentation.Endpoints;

/// <summary>
/// Vertical slice HTTP endpoint contract implemented by feature slices inside each module.
/// </summary>
public interface IEndpoint
{
    int Order => 0;
    void MapEndpoint(IEndpointRouteBuilder app);
}
