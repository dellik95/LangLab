
namespace LangLab.Identity.Application.Features.AdminUsers;

public sealed class GetRolesOverviewQueryHandler(IAdminUserRepository repository)
{
    public async Task<AdminRolesOverviewDto> HandleAsync(
        string? roleCode = null,
        CancellationToken cancellationToken = default)
    {
        var roles = await repository.GetAllRolesAsync(cancellationToken);
        var assignments = await repository.GetAllRoleAssignmentsAsync(roleCode, cancellationToken);
        return new AdminRolesOverviewDto(
            roles.OrderBy(r => r.Code).Select(r => new RoleDefinitionDto(r.Id, r.Code, r.Name)).ToArray(),
            assignments);
    }
}
