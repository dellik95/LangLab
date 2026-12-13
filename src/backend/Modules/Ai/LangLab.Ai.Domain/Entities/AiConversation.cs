using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

/// <summary>
/// Persistent AI Tutor conversation owned by a single student (#40 [A03]).
/// Preserves targetLanguage, instructionLocale, CEFR level, mode, and ordered message sequence.
/// </summary>
public sealed class AiConversation : Entity<Guid>
{
    private readonly List<AiMessage> _messages = [];

    private AiConversation() { }

    public Guid OwnerId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A2";
    public string Mode { get; private set; } = "practice";
    public string Title { get; private set; } = string.Empty;
    public string? LastMessagePreview { get; private set; }
    public int MessageCount { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<AiMessage> Messages => _messages.AsReadOnly();

    public static AiConversation Create(
        Guid ownerId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string mode,
        string title,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OwnerId = ownerId,
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            Mode = mode.Trim().ToLowerInvariant(),
            Title = title.Trim(),
            MessageCount = 0,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

    public void UpdateSummary(string? titleIfDefault, string preview, int totalMessages, DateTimeOffset nowUtc)
    {
        if (!string.IsNullOrWhiteSpace(titleIfDefault))
        {
            Title = titleIfDefault.Trim();
        }

        LastMessagePreview = preview.Length > 180 ? preview[..180] : preview;
        MessageCount = totalMessages;
        UpdatedAtUtc = nowUtc;
    }
}
