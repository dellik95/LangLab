namespace LangLab.Identity.Application.Common.Abstractions;

public interface ICryptoTokenService
{
    string GenerateOpaqueToken();
    string ComputeSha256Hex(string rawValue);
}
