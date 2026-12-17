using System.Globalization;
using System.Text.Json;

namespace Vibecraft.Sim.Input;

public sealed record HotkeyAction(
    string Id,
    string Name,
    string Category,
    string ConflictGroup,
    string Description);

/// <summary>
/// Catalog of bindable actions. Supports explicit actions plus numbered families
/// (control groups, camera locations) expanded from /data/input/hotkey_actions.json.
/// </summary>
public sealed class HotkeyActionCatalog
{
    private readonly Dictionary<string, HotkeyAction> _byId;

    private HotkeyActionCatalog(List<HotkeyAction> actions, Dictionary<string, HotkeyAction> byId)
    {
        Actions = actions;
        _byId = byId;
    }

    public IReadOnlyList<HotkeyAction> Actions { get; }

    public int Count => Actions.Count;

    public static HotkeyActionCatalog LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return ParseJson(File.ReadAllText(path));
    }

    public static HotkeyActionCatalog ParseJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        using var document = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Hotkey action catalog root must be a JSON object.");
        }

        var actions = new List<HotkeyAction>();
        var byId = new Dictionary<string, HotkeyAction>(StringComparer.Ordinal);

        if (root.TryGetProperty("actions", out var actionsElement))
        {
            if (actionsElement.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("'actions' must be an array.");
            }

            foreach (var element in actionsElement.EnumerateArray())
            {
                var action = ReadAction(element);
                AddAction(actions, byId, action);
            }
        }

        if (root.TryGetProperty("families", out var familiesElement))
        {
            if (familiesElement.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("'families' must be an array.");
            }

            foreach (var family in familiesElement.EnumerateArray())
            {
                foreach (var action in ExpandFamily(family))
                {
                    AddAction(actions, byId, action);
                }
            }
        }

        if (actions.Count == 0)
        {
            throw new FormatException("Hotkey action catalog contains no actions.");
        }

        return new HotkeyActionCatalog(actions, byId);
    }

    public bool TryGetAction(string id, out HotkeyAction action)
    {
        if (id is null)
        {
            action = null!;
            return false;
        }

        return _byId.TryGetValue(id, out action!);
    }

    public HotkeyAction GetAction(string id)
    {
        if (!TryGetAction(id, out var action))
        {
            throw new KeyNotFoundException($"Unknown hotkey action '{id}'.");
        }

        return action;
    }

    private static void AddAction(List<HotkeyAction> actions, Dictionary<string, HotkeyAction> byId, HotkeyAction action)
    {
        if (!byId.TryAdd(action.Id, action))
        {
            throw new FormatException($"Duplicate hotkey action id '{action.Id}'.");
        }

        actions.Add(action);
    }

    private static HotkeyAction ReadAction(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Each action must be a JSON object.");
        }

        var id = RequiredString(element, "id");
        var name = RequiredString(element, "name");
        var category = RequiredString(element, "category");
        var conflictGroup = OptionalString(element, "conflictGroup") ?? "global";
        var description = OptionalString(element, "description") ?? string.Empty;

        return new HotkeyAction(id, name, category, conflictGroup, description);
    }

    private static IEnumerable<HotkeyAction> ExpandFamily(JsonElement family)
    {
        if (family.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Each family must be a JSON object.");
        }

        var idTemplate = RequiredString(family, "idTemplate");
        var nameTemplate = RequiredString(family, "nameTemplate");
        var category = RequiredString(family, "category");
        var conflictGroup = OptionalString(family, "conflictGroup") ?? "global";
        var descriptionTemplate = OptionalString(family, "descriptionTemplate") ?? string.Empty;

        if (!family.TryGetProperty("n", out var rangeElement) ||
            rangeElement.ValueKind != JsonValueKind.Array ||
            rangeElement.GetArrayLength() != 2)
        {
            throw new FormatException("Family 'n' must be an array of two integers: [start, end].");
        }

        var start = rangeElement[0].GetInt32();
        var end = rangeElement[1].GetInt32();
        if (end < start)
        {
            throw new FormatException($"Family range [{start}, {end}] is descending.");
        }

        if (end - start > 99)
        {
            throw new FormatException($"Family range [{start}, {end}] is unreasonably large.");
        }

        for (var n = start; n <= end; n++)
        {
            var token = n.ToString(CultureInfo.InvariantCulture);
            yield return new HotkeyAction(
                idTemplate.Replace("{n}", token, StringComparison.Ordinal),
                nameTemplate.Replace("{n}", token, StringComparison.Ordinal),
                category,
                conflictGroup,
                descriptionTemplate.Replace("{n}", token, StringComparison.Ordinal));
        }
    }

    private static string RequiredString(JsonElement element, string propertyName)
    {
        var value = OptionalString(element, propertyName);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException($"Missing required string property '{propertyName}'.");
        }

        return value;
    }

    private static string? OptionalString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) ||
            property.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Property '{propertyName}' must be a string.");
        }

        return property.GetString();
    }
}
