using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed record CreateModuleRequest(string Title, string Summary);

public sealed record UpdateModuleRequest(
    string Title,
    string Summary,
    PublicationStatus Status,
    int ExpectedVersion);

public sealed record ReorderModulesRequest(IReadOnlyList<Guid> OrderedModuleIds);
