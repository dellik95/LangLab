namespace LangLab.BuildingBlocks.Application.Abstractions;

public sealed record TransactionalEmailMessage(
    string ToEmail,
    string Subject,
    string HtmlBody,
    string TextBody,
    IReadOnlyDictionary<string, string>? CustomHeaders = null,
    string? MessageId = null);

public interface IEmailSender
{
    Task SendAsync(TransactionalEmailMessage message, CancellationToken cancellationToken = default);
}
