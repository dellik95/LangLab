using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Events;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Translation.Domain.Entities;

public sealed class TranslationEntry : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string SourceLanguage { get; private set; } = string.Empty;
    public string TargetLanguage { get; private set; } = string.Empty;
    public string InstructionLocale { get; private set; } = string.Empty;
    public string LevelCode { get; private set; } = string.Empty;
    public string SourceText { get; private set; } = string.Empty;
    public string TranslatedText { get; private set; } = string.Empty;
    public string ExplanationJson { get; private set; } = "{}";
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public string? Operation { get; private set; }
    public string QualityStatus { get; private set; } = "verified";
    public string? IdentityKey { get; private set; }
    public string ContentType { get; private set; } = "";
    public string Context { get; private set; } = "";
    public string Provider { get; private set; } = "";
    public string Model { get; private set; } = "";
    public string PromptVersion { get; private set; } = "";
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public bool IsManual { get; private set; }
    public Guid Revision { get; private set; }

    public void SetOrigin(string identity, string context, string provider, string model, string promptVersion, string? operation = null, string qualityStatus = "verified")
    {
        ContentType = SourceText.Contains('\n') ? TranslationContentTypes.Block
            : SourceText.EndsWith('.') || SourceText.EndsWith('?') || SourceText.EndsWith('!') ? TranslationContentTypes.Sentence
            : SourceText.Any(char.IsWhiteSpace) ? TranslationContentTypes.Phrase : TranslationContentTypes.Word;
        IdentityKey = identity;
        Operation = operation;
        QualityStatus = qualityStatus;
        Context = context;
        Provider = provider;
        Model = model;
        PromptVersion = promptVersion;
        Revision = Guid.NewGuid();
        UpdatedAtUtc = CreatedAtUtc;
    }

    public decimal GenerationCostUsd { get; private set; }

    public void SetCost(decimal usd) => GenerationCostUsd = usd;

    public string ChangeHistoryJson { get; private set; } = "[]";

    public void RecordRevision(Guid actor, DateTimeOffset now)
    {
        var history = System.Text.Json.Nodes.JsonNode.Parse(ChangeHistoryJson)!.AsArray();
        history.Add(System.Text.Json.JsonSerializer.SerializeToNode(new { actor, at = now, text = TranslatedText, Provider, Model, IsManual }));
        ChangeHistoryJson = history.ToJsonString();
    }

    public void Replace(TranslationEntry candidate, DateTimeOffset now)
    {
        TranslatedText = candidate.TranslatedText;
        ExplanationJson = candidate.ExplanationJson;
        GenerationCostUsd = candidate.GenerationCostUsd;
        Provider = candidate.Provider;
        Model = candidate.Model;
        PromptVersion = candidate.PromptVersion;
        TraceId = candidate.TraceId;
        IsManual = false;
        QualityStatus = candidate.QualityStatus;
        Revision = Guid.NewGuid();
        UpdatedAtUtc = now;
        RaiseDomainEvent(new TranslationRevisionChangedDomainEvent(Guid.CreateVersion7(), Id, Revision, IsManual, now));
    }

    public void Edit(string translation, DateTimeOffset now)
    {
        TranslatedText = translation.Trim();
        ExplanationJson = "{}";
        IsManual = true;
        QualityStatus = "verified";
        Revision = Guid.NewGuid();
        UpdatedAtUtc = now;
        RaiseDomainEvent(new TranslationRevisionChangedDomainEvent(Guid.CreateVersion7(), Id, Revision, IsManual, now));
    }

    private TranslationEntry() { }

    public static TranslationEntry Create(
        Guid userId,
        string requestId,
        string sourceLanguage,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string sourceText,
        string translatedText,
        string explanationJson,
        string traceId,
        DateTimeOffset createdAtUtc)
    {
        return new TranslationEntry
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RequestId = requestId.Trim(),
            SourceLanguage = sourceLanguage.Trim().ToLowerInvariant(),
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            SourceText = sourceText.Trim(),
            TranslatedText = translatedText.Trim(),
            ExplanationJson = explanationJson,
            TraceId = traceId.Trim(),
            CreatedAtUtc = createdAtUtc
        };
    }
}
