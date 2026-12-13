namespace LangLab.Identity.Application.Abstractions;

public interface ICryptoTokenService
{
    string GenerateOpaqueToken();
    string ComputeSha256Hex(string rawValue);
}
