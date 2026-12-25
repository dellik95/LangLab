using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Knowledge.Contracts;
using LangLab.Knowledge.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Knowledge.Application.Features.Retrieval;

public sealed record KnowledgeIndexStatsDto(
    int TotalActiveChunks,
    int TotalInactiveChunks,
    int DistinctLessons,
    DateTimeOffset? LastIndexedAtUtc);
