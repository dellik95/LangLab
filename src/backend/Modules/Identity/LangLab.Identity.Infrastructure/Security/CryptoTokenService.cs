using System.Security.Cryptography;
using System.Text;
using LangLab.Identity.Application.Common.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace LangLab.Identity.Infrastructure.Security;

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
