using System.Security.Cryptography;
using System.Text;
using LangLab.Identity.Application.Common.Abstractions;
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
