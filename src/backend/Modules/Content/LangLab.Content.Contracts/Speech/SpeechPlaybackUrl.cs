namespace LangLab.Content.Contracts;

public sealed record SpeechPlaybackUrl(Uri Url, DateTimeOffset ExpiresAt);
