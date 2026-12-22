using Godot;
using Vibecraft.Sim.Match;

namespace Vibecraft.Client.UI;

/// <summary>A single marker rendered on the multi-track Story Studio timeline.</summary>
public sealed record StoryTimelineEntry(
    int Track,
    int Tick,
    int DurationTicks,
    string Label,
    Color Color,
    bool Selected = false);

/// <summary>Data snapshot consumed by <see cref="StoryTimelineControl"/>.</summary>
public sealed record StoryTimelineSnapshot(
    int TotalTicks,
    int PlayheadTick,
    string SequenceLabel,
    IReadOnlyList<StoryTimelineEntry> Entries)
{
    public static readonly string[] TrackNames =
    {
        "Dialogue",
        "Choices",
        "Camera",
        "Choreography",
        "Audio/FX",
        "Objectives/World"
    };
}

/// <summary>
/// Multi-track sequence timeline with a draggable <c>StoryTick</c> playhead.
/// Tracks: Dialogue, Choices, Camera Splines, Choreography, Audio/Atmosphere,
/// Objectives/World.
/// </summary>
public partial class StoryTimelineControl : Control
{
    private StoryTimelineSnapshot _snapshot = new(200, 0, "(no sequence)", Array.Empty<StoryTimelineEntry>());

    public Action<int>? OnScrubTick { get; set; }

    public Action<string>? OnEntrySelected { get; set; }

    public void UpdateSnapshot(StoryTimelineSnapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    public int TotalTicks => _snapshot.TotalTicks;

    public int PlayheadTick => _snapshot.PlayheadTick;

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.035f, 0.05f, 0.07f, 0.94f));
        var labelWidth = 112f;
        var trackHeight = MathF.Max(16f, (size.Y - 22f) / 6f);
        var trackTop = 18f;
        var laneWidth = MathF.Max(40f, size.X - labelWidth - 10f);
        var font = ThemeDB.FallbackFont;
        var total = Math.Max(1, _snapshot.TotalTicks);

        DrawString(font, new Vector2(8, 13), $"SEQUENCE: {_snapshot.SequenceLabel}", HorizontalAlignment.Left, -1, 10, new Color("d6b56d"));
        DrawString(font, new Vector2(size.X - 150, 13), $"StoryTick {_snapshot.PlayheadTick}/{total}", HorizontalAlignment.Left, -1, 10, new Color("9fb5c8"));

        for (var i = 0; i < StoryTimelineSnapshot.TrackNames.Length; i++)
        {
            var y = trackTop + i * trackHeight;
            var lane = new Rect2(labelWidth, y, laneWidth, trackHeight - 2f);
            DrawRect(lane, i % 2 == 0 ? new Color(0.06f, 0.09f, 0.12f) : new Color(0.045f, 0.07f, 0.095f));
            DrawString(font, new Vector2(6, y + trackHeight * 0.66f), StoryTimelineSnapshot.TrackNames[i], HorizontalAlignment.Left, labelWidth - 8, 9, new Color("8ea6ba"));
            DrawLine(new Vector2(labelWidth, y + trackHeight - 1), new Vector2(labelWidth + laneWidth, y + trackHeight - 1), new Color(0.2f, 0.28f, 0.36f, 0.5f), 1f);
        }

        // Tick grid.
        var step = total > 800 ? 200 : total > 400 ? 100 : 50;
        for (var tick = 0; tick <= total; tick += step)
        {
            var x = labelWidth + laneWidth * tick / total;
            DrawLine(new Vector2(x, trackTop), new Vector2(x, trackTop + trackHeight * 6f), new Color(0.3f, 0.4f, 0.5f, 0.18f), 1f);
        }

        foreach (var entry in _snapshot.Entries)
        {
            var track = Math.Clamp(entry.Track, 0, 5);
            var y = trackTop + track * trackHeight;
            var x = labelWidth + laneWidth * Math.Clamp(entry.Tick, 0, total) / total;
            var duration = Math.Max(entry.DurationTicks, Math.Max(12, total / 40));
            var width = MathF.Max(4f, laneWidth * duration / total);
            var rect = new Rect2(x, y + 2f, MathF.Min(width, labelWidth + laneWidth - x), trackHeight - 6f);
            DrawRect(rect, new Color(entry.Color, entry.Selected ? 0.92f : 0.66f));
            DrawRect(rect, new Color(1f, 1f, 1f, entry.Selected ? 0.9f : 0.25f), false, entry.Selected ? 1.6f : 1f);
            if (rect.Size.X > 20f)
            {
                DrawString(font, new Vector2(rect.Position.X + 3f, rect.Position.Y + rect.Size.Y * 0.72f), entry.Label, HorizontalAlignment.Left, rect.Size.X - 5f, 8, new Color(0.05f, 0.07f, 0.09f));
            }
        }

        var playheadX = labelWidth + laneWidth * Math.Clamp(_snapshot.PlayheadTick, 0, total) / total;
        DrawLine(new Vector2(playheadX, trackTop - 2f), new Vector2(playheadX, trackTop + trackHeight * 6f), new Color("ffd166"), 2f);
        DrawColoredPolygon(
            new[]
            {
                new Vector2(playheadX - 5f, trackTop - 4f),
                new Vector2(playheadX + 5f, trackTop - 4f),
                new Vector2(playheadX, trackTop + 5f)
            },
            new Color("ffd166"));
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
        {
            if (button.Pressed)
            {
                ScrubTo(button.Position.X);
            }

            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0)
        {
            ScrubTo(motion.Position.X);
            AcceptEvent();
        }
    }

    private void ScrubTo(float localX)
    {
        var labelWidth = 112f;
        var laneWidth = MathF.Max(40f, Size.X - labelWidth - 10f);
        var t = Math.Clamp((localX - labelWidth) / laneWidth, 0f, 1f);
        var tick = (int)MathF.Round(t * Math.Max(1, _snapshot.TotalTicks));
        OnScrubTick?.Invoke(tick);
    }
}

/// <summary>Node rendered by the Visual Narrative Node Graph.</summary>
public sealed record StoryGraphNode(
    string Id,
    string Layer,
    string Label,
    string SubLabel,
    Color Color,
    bool Broken = false,
    bool Selected = false);

/// <summary>Directed edge rendered by the Visual Narrative Node Graph.</summary>
public sealed record StoryGraphEdge(string FromId, string ToId, Color Color, bool Broken = false);

/// <summary>Data snapshot consumed by <see cref="StoryNodeGraphControl"/>.</summary>
public sealed record StoryGraphSnapshot(
    IReadOnlyList<StoryGraphNode> Nodes,
    IReadOnlyList<StoryGraphEdge> Edges)
{
    public static readonly string[] Layers = { "Triggers", "Sequences", "Outcomes", "Next Missions" };
}

/// <summary>
/// Visual narrative node graph wiring Triggers → Sequences → Outcomes → Next Missions.
/// Unreachable nodes and broken references are highlighted in red.
/// </summary>
public partial class StoryNodeGraphControl : Control
{
    private StoryGraphSnapshot _snapshot = new(Array.Empty<StoryGraphNode>(), Array.Empty<StoryGraphEdge>());

    public Action<string>? OnNodeSelected { get; set; }

    public void UpdateSnapshot(StoryGraphSnapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    private Rect2 NodeRect(StoryGraphNode node, out int layer)
    {
        layer = Math.Clamp(Array.IndexOf(StoryGraphSnapshot.Layers, node.Layer), 0, 3);
        var columnWidth = MathF.Max(120f, (Size.X - 24f) / 4f);
        var nodesInLayer = _snapshot.Nodes.Count(candidate => candidate.Layer == node.Layer);
        var index = _snapshot.Nodes.Where(candidate => candidate.Layer == node.Layer).ToList().IndexOf(node);
        var maxY = MathF.Max(18f, Size.Y - 26f);
        var rowHeight = nodesInLayer <= 1 ? maxY : MathF.Min(34f, maxY / nodesInLayer);
        var x = 12f + layer * columnWidth;
        var y = 22f + index * rowHeight;
        return new Rect2(x, y, columnWidth - 16f, MathF.Max(18f, MathF.Min(30f, rowHeight - 5f)));
    }

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.03f, 0.045f, 0.065f, 0.95f));
        var font = ThemeDB.FallbackFont;
        var columnWidth = MathF.Max(120f, (size.X - 24f) / 4f);
        for (var layer = 0; layer < StoryGraphSnapshot.Layers.Length; layer++)
        {
            var x = 12f + layer * columnWidth;
            DrawString(font, new Vector2(x + 4f, 14f), StoryGraphSnapshot.Layers[layer], HorizontalAlignment.Left, columnWidth - 12f, 10, new Color("d6b56d"));
            DrawLine(new Vector2(x + columnWidth - 12f, 18f), new Vector2(x + columnWidth - 12f, size.Y - 6f), new Color(0.25f, 0.33f, 0.42f, 0.4f), 1f);
        }

        var rects = _snapshot.Nodes.ToDictionary(node => node.Id, node => NodeRect(node, out _), StringComparer.Ordinal);
        foreach (var edge in _snapshot.Edges)
        {
            if (!rects.TryGetValue(edge.FromId, out var from) || !rects.TryGetValue(edge.ToId, out var to))
            {
                continue;
            }

            var a = new Vector2(from.End.X, from.Position.Y + from.Size.Y * 0.5f);
            var b = new Vector2(to.Position.X, to.Position.Y + to.Size.Y * 0.5f);
            var mid = (a + b) * 0.5f;
            var color = edge.Broken ? new Color("ff7568") : edge.Color;
            DrawLine(a, new Vector2(mid.X, a.Y), color, edge.Broken ? 2f : 1.2f);
            DrawLine(new Vector2(mid.X, a.Y), new Vector2(mid.X, b.Y), color, edge.Broken ? 2f : 1.2f);
            DrawLine(new Vector2(mid.X, b.Y), b, color, edge.Broken ? 2f : 1.2f);
        }

        foreach (var node in _snapshot.Nodes)
        {
            var rect = rects[node.Id];
            DrawRect(rect, new Color(node.Color, 0.26f));
            DrawRect(rect, node.Broken ? new Color("ff7568") : new Color(node.Color, node.Selected ? 1f : 0.8f), false, node.Selected ? 2f : 1.2f);
            DrawString(font, new Vector2(rect.Position.X + 4f, rect.Position.Y + 12f), node.Label, HorizontalAlignment.Left, rect.Size.X - 8f, 9, new Color("e8eef5"));
            if (!string.IsNullOrWhiteSpace(node.SubLabel) && rect.Size.Y >= 22f)
            {
                DrawString(font, new Vector2(rect.Position.X + 4f, rect.Position.Y + 23f), node.SubLabel, HorizontalAlignment.Left, rect.Size.X - 8f, 8, new Color("93a8bb"));
            }
        }

        if (_snapshot.Nodes.Count == 0)
        {
            DrawString(font, new Vector2(16f, 50f), "No narrative graph yet — add triggers, sequences and story outcomes.", HorizontalAlignment.Left, -1, 11, new Color("8ea6ba"));
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left && button.Pressed)
        {
            foreach (var node in _snapshot.Nodes)
            {
                if (NodeRect(node, out _).HasPoint(button.Position))
                {
                    OnNodeSelected?.Invoke(node.Id);
                    AcceptEvent();
                    return;
                }
            }
        }
    }
}
