using LangLab.Community.Domain.Teams;

namespace LangLab.Community.Application.Features.Teams;

public sealed record CreateTeamRequest(
    string Name,
    string TargetLanguage = "es",
    int SeatLimit = 10);
public sealed record CreateTeamInviteRequest(
    string Email,
    int ExpiresInHours = 72);
public sealed record AcceptTeamInviteRequest(string Token);
public sealed record AssignTeamCourseRequest(
    Guid CourseId,
    DateTimeOffset? DueAtUtc = null);
public sealed record TeamSummaryDto(
    Guid Id,
    string Name,
    string TargetLanguage,
    int SeatLimit,
    int ActiveMemberCount,
    string MyRole,
    DateTimeOffset CreatedAtUtc);
public sealed record TeamMemberDto(
    Guid UserId,
    string DisplayName,
    string Email,
    string Role,
    DateTimeOffset JoinedAtUtc,
    int PeriodXp,
    int CompletedLessons);
public sealed record TeamInviteCreatedDto(
    Guid InvitationId,
    Guid TeamId,
    string Email,
    string RawToken,
    DateTimeOffset ExpiresAtUtc);
public sealed record TeamAssignmentDto(
    Guid Id,
    Guid CourseId,
    string CourseTitle,
    string LevelCode,
    DateTimeOffset? DueAtUtc,
    int AssignedMembersCompleted,
    int TotalActiveMembers);
public sealed record TeamProgressDto(
    TeamSummaryDto Team,
    IReadOnlyList<TeamMemberDto> Members,
    IReadOnlyList<TeamAssignmentDto> Assignments,
    int TotalPeriodXp,
    int TotalCompletedLessons,
    bool IsReadOnly);
public sealed record MemberActivitySlice(
    Guid UserId,
    int PeriodXp,
    int CompletedLessons);
public sealed record CourseBasicInfo(Guid Id, string Title, string LevelCode);
