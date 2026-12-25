using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace LangLab.Identity.Application.Features.Security;

/// <summary>
/// Pure RFC 6238 TOTP (HMAC-SHA1, 6-digit, 30s time step, ±1 window tolerance) with RFC 4648 Base32 encoding.
/// </summary>
public static class TotpHelper
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    public const int StepSeconds = 30;
    public const int Digits = 6;

    public static string GenerateSecretBase32(int numBytes = 20)
    {
        var bytes = RandomNumberGenerator.GetBytes(numBytes);
        return EncodeBase32(bytes);
    }

    public static string BuildOtpAuthUri(string issuer, string accountEmail, string secretBase32)
    {
        var label = Uri.EscapeDataString($"{issuer}:{accountEmail}");
        var escIssuer = Uri.EscapeDataString(issuer);
        return $"otpauth://totp/{label}?secret={secretBase32}&issuer={escIssuer}&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
    }

    public static string ComputeCode(string secretBase32, DateTimeOffset timestampUtc, int stepOffset = 0)
    {
        var key = DecodeBase32(secretBase32);
        var counter = (timestampUtc.ToUnixTimeSeconds() / StepSeconds) + stepOffset;

        Span<byte> counterBytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(key, counterBytes, hash);

        var offset = hash[19] & 0x0F;
        var binaryCode =
            ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];

        var otp = binaryCode % 1_000_000;
        return otp.ToString("D6");
    }

    public static bool VerifyCode(string secretBase32, string code, DateTimeOffset timestampUtc, int allowedDriftSteps = 1)
    {
        var normalized = (code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty).Trim();
        if (normalized.Length != Digits || !normalized.All(char.IsDigit))
        {
            return false;
        }

        for (var offset = -allowedDriftSteps; offset <= allowedDriftSteps; offset++)
        {
            var expected = ComputeCode(secretBase32, timestampUtc, offset);
            if (CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(expected),
                    Encoding.ASCII.GetBytes(normalized)))
            {
                return true;
            }
        }

        return false;
    }

    public static string EncodeBase32(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return string.Empty;

        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                bitsLeft -= 5;
                sb.Append(Base32Alphabet[(buffer >> bitsLeft) & 0x1F]);
            }
        }

        if (bitsLeft > 0)
        {
            sb.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);
        }

        return sb.ToString();
    }

    public static byte[] DecodeBase32(string base32)
    {
        var cleaned = (base32 ?? string.Empty).Trim().Replace("=", string.Empty).Replace(" ", string.Empty).ToUpperInvariant();
        if (cleaned.Length == 0) return [];

        var output = new List<byte>(cleaned.Length * 5 / 8);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var c in cleaned)
        {
            var val = Base32Alphabet.IndexOf(c);
            if (val < 0)
            {
                throw new FormatException($"Invalid Base32 character '{c}'.");
            }

            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                output.Add((byte)((buffer >> bitsLeft) & 0xFF));
            }
        }

        return output.ToArray();
    }
}
