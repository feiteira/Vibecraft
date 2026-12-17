using System.Text;

namespace Vibecraft.Sim;

internal static class EnumParsing
{
    /// <summary>Parses PascalCase enum names from lower_snake_case data tokens.</summary>
    public static T ParseSnake<T>(string value) where T : struct, Enum
    {
        var normalized = value
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .Replace(" ", string.Empty);

        if (Enum.TryParse<T>(normalized, ignoreCase: true, out var result) && Enum.IsDefined(result))
        {
            return result;
        }

        throw new FormatException($"Unknown {typeof(T).Name} value '{value}'.");
    }

    /// <summary>Formats PascalCase enum names as lower_snake_case tokens.</summary>
    public static string ToSnake<T>(T value) where T : struct, Enum
    {
        var name = value.ToString();
        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(name[i]));
        }

        return builder.ToString();
    }
}
