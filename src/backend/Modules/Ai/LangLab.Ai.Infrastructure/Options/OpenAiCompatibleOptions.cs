namespace LangLab.Ai.Infrastructure.Options;

public sealed class OpenAiCompatibleOptions
{
    public string Endpoint { get; set; } = string.Empty;
    public string Model { get; set; } = "qwen2.5:1.5b";
    public string? ApiKey { get; set; }
    public string? EmbeddingModel { get; set; }
}
