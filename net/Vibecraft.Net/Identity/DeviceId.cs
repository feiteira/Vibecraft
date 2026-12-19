using System.Security.Cryptography;
using System.Text;

namespace Vibecraft.Net.Identity;

/// <summary>
/// Syncthing-style cryptographic device identifier codec. A device id is the
/// SHA-256 of a self-signed X.509 certificate's DER bytes, Base32 encoded,
/// salted with a Luhn-mod-32 check character per 13-character chunk and
/// formatted as 8 hyphenated groups of 7 characters.
/// </summary>
public static class DeviceId
{
    public const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>Number of characters in the un-hyphenated device id.</summary>
    public const int RawLength = 56;

    public static string FromCertificateDer(ReadOnlySpan<byte> derBytes)
    {
        var hash = SHA256.HashData(derBytes.ToArray());
        var raw = Base32Encode(hash);
        var builder = new StringBuilder(RawLength);
        for (var chunk = 0; chunk < 4; chunk++)
        {
            var slice = raw.Substring(chunk * 13, 13);
            builder.Append(slice);
            builder.Append(CheckChar(slice));
        }

        return Format(builder.ToString());
    }

    public static bool TryNormalize(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var clean = new StringBuilder(RawLength);
        foreach (var ch in raw)
        {
            if (char.IsWhiteSpace(ch) || ch == '-')
            {
                continue;
            }

            clean.Append(char.ToUpperInvariant(ch));
        }

        if (clean.Length != RawLength)
        {
            return false;
        }

        var candidate = clean.ToString();
        foreach (var ch in candidate)
        {
            if (Alphabet.IndexOf(ch) < 0)
            {
                return false;
            }
        }

        for (var chunk = 0; chunk < 4; chunk++)
        {
            var slice = candidate.Substring(chunk * 14, 13);
            if (CheckChar(slice) != candidate[chunk * 14 + 13])
            {
                return false;
            }
        }

        normalized = Format(candidate);
        return true;
    }

    public static bool IsValid(string? raw) => TryNormalize(raw, out _);

    /// <summary>First 7 characters of the normalized id, the human-friendly prefix.</summary>
    public static string ShortId(string? deviceId)
    {
        if (deviceId is null)
        {
            return string.Empty;
        }

        var clean = new StringBuilder(7);
        foreach (var ch in deviceId)
        {
            if (char.IsWhiteSpace(ch) || ch == '-')
            {
                continue;
            }

            clean.Append(char.ToUpperInvariant(ch));
            if (clean.Length == 7)
            {
                break;
            }
        }

        return clean.ToString();
    }

    public static bool MatchesPrefix(string? deviceId, string? prefix)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || string.IsNullOrWhiteSpace(prefix))
        {
            return false;
        }

        var normalizedPrefix = new string(prefix
            .Where(ch => !char.IsWhiteSpace(ch) && ch != '-')
            .Select(char.ToUpperInvariant)
            .ToArray());
        var normalizedId = new string(deviceId
            .Where(ch => !char.IsWhiteSpace(ch) && ch != '-')
            .Select(char.ToUpperInvariant)
            .ToArray());
        return normalizedId.StartsWith(normalizedPrefix, StringComparison.Ordinal);
    }

    private static string Format(string raw56)
    {
        var groups = new string[8];
        for (var group = 0; group < 8; group++)
        {
            groups[group] = raw56.Substring(group * 7, 7);
        }

        return string.Join('-', groups);
    }

    private static string Base32Encode(ReadOnlySpan<byte> data)
    {
        var builder = new StringBuilder((data.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsLeft = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                builder.Append(Alphabet[(buffer >> (bitsLeft - 5)) & 31]);
                bitsLeft -= 5;
            }
        }

        if (bitsLeft > 0)
        {
            builder.Append(Alphabet[(buffer << (5 - bitsLeft)) & 31]);
        }

        return builder.ToString();
    }

    private static char CheckChar(string chunk)
    {
        var factor = 1;
        var sum = 0;
        foreach (var ch in chunk)
        {
            var n = Alphabet.IndexOf(ch);
            if (n < 0)
            {
                return '?';
            }

            var addend = factor * n;
            factor = factor == 1 ? 2 : 1;
            addend = (addend / 32) + (addend % 32);
            sum += addend;
        }

        return Alphabet[(32 - (sum % 32)) % 32];
    }
}
