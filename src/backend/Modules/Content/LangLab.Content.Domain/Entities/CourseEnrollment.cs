using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Domain.Entities;

public sealed class CourseEnrollment : Entity<Guid>
{
    private CourseEnrollment() { }

    public Guid UserId { get; private set; }
    public Guid CourseId { get; private set; }
    public DateTimeOffset StartedAtUtc { get; private set; }

    public static CourseEnrollment Create(Guid userId, Guid courseId, DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        CourseId = courseId,
        StartedAtUtc = nowUtc
    };
}
