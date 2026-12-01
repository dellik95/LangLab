namespace LangLab.Identity.Application.Abstractions;

public interface IPasswordHasherService
{
    string HashPassword(string password);
    bool VerifyPassword(string passwordHash, string providedPassword);
}

public interface ICryptoTokenService
{
    string GenerateOpaqueToken();
    string ComputeSha256Hex(string rawValue);
}

public sealed record TransactionalEmailMessage(
    string ToEmail,
    string Subject,
    string HtmlBody,
    string TextBody);

public interface IEmailSender
{
    Task SendAsync(TransactionalEmailMessage message, CancellationToken cancellationToken = default);
}
