using System.Globalization;

namespace Vibecraft.Net.Updates;

/// <summary>
/// Numeric game release version used for update comparisons. Release tags are
/// <c>vMAJOR.MINOR.PATCH</c>; 1-4 numeric components are accepted so future
/// build-number components remain comparable.
/// </summary>
public readonly record struct GameVersion(int Major, int Minor, int Patch, int Revision) : IComparable<GameVersion>
{
    public static bool TryParse(string? value, out GameVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var text = value.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        // Development builds carry a suffix such as 0.1.1-dev-12; compare the
        // numeric release core.
        var suffix = text.IndexOfAny(new[] { '-', '+' });
        if (suffix >= 0)
        {
            text = text[..suffix];
        }

        return TryParseNumeric(text, out version);
    }

    public static bool TryParseReleaseTag(string? tag, out GameVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        var text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        // Release tags must be strictly numeric; this rejects rolling tags such
        // as "nightly" and any pre-release suffix.
        return TryParseNumeric(text, out version);
    }

    private static bool TryParseNumeric(string text, out GameVersion version)
    {
        version = default;
        if (text.Length == 0)
        {
            return false;
        }

        var parts = text.Split('.');
        if (parts.Length is < 1 or > 4)
        {
            return false;
        }

        Span<int> numbers = stackalloc int[4];
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0 ||
                !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                return false;
            }

            numbers[i] = number;
        }

        version = new GameVersion(numbers[0], numbers[1], numbers[2], numbers[3]);
        return true;
    }

    public int CompareTo(GameVersion other)
    {
        var major = Major.CompareTo(other.Major);
        if (major != 0)
        {
            return major;
        }

        var minor = Minor.CompareTo(other.Minor);
        if (minor != 0)
        {
            return minor;
        }

        var patch = Patch.CompareTo(other.Patch);
        return patch != 0 ? patch : Revision.CompareTo(other.Revision);
    }

    public static bool operator <(GameVersion left, GameVersion right) => left.CompareTo(right) < 0;
    public static bool operator >(GameVersion left, GameVersion right) => left.CompareTo(right) > 0;
    public static bool operator <=(GameVersion left, GameVersion right) => left.CompareTo(right) <= 0;
    public static bool operator >=(GameVersion left, GameVersion right) => left.CompareTo(right) >= 0;

    public string ToDisplayString() =>
        Revision > 0 ? $"{Major}.{Minor}.{Patch}.{Revision}" : $"{Major}.{Minor}.{Patch}";

    public override string ToString() => ToDisplayString();
}
