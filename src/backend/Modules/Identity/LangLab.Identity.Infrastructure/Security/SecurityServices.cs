using System.Security.Cryptography;
using System.Text;
using LangLab.Identity.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class AspNetPasswordHasherService : IPasswordHasherService
{
    private static readonly object MarkerUser = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string HashPassword(string password) =>
        _hasher.HashPassword(MarkerUser, password);

    public bool VerifyPassword(string passwordHash, string providedPassword)
    {
        var result = _hasher.VerifyHashedPassword(MarkerUser, passwordHash, providedPassword);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}

public sealed class CryptoTokenService : ICryptoTokenService
{
    private const int TokenByteLength = 32;

    public string GenerateOpaqueToken()
    {
        Span<byte> bytes = stackalloc byte[TokenByteLength];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public string ComputeSha256Hex(string rawValue)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawValue));
        return Convert.ToHexStringLower(hash);
    }
}
