using System.Diagnostics;
using System.Net.Sockets;
using LangLab.Ai.Contracts;
using LangLab.Content.Contracts;
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Api.Health;

public sealed record DependencyHealthDto(
    string Name,
    string Status, // Healthy | Degraded | Unavailable
    long LatencyMs,
    string Detail);
public sealed record SystemHealthSnapshotDto(
    string OverallStatus,
    DateTimeOffset CheckedAtUtc,
    IReadOnlyList<DependencyHealthDto> Dependencies);
public sealed record SystemStorageSnapshotDto(
    long MediaBytes,
    int MediaFilesCount,
    int UsersCount,
    int CoursesCount,
    int LessonsCount,
    int KnowledgeChunksCount,
    int AuditEntriesCount);
