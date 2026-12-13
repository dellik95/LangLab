using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Retrieval;

public sealed record KnowledgeIndexStatsDto(
    int TotalActiveChunks,
    int TotalInactiveChunks,
    int DistinctLessons,
    DateTimeOffset? LastIndexedAtUtc);
