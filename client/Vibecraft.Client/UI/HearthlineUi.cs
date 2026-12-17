using Godot;

namespace Vibecraft.Client.UI;

public sealed record UiPalette(
    Color Canvas,
    Color Panel,
    Color PanelSolid,
    Color PanelBorder,
    Color Gold,
    Color GoldBright,
    Color Text,
    Color Muted,
    Color Jade,
    Color Lumen,
    Color Danger,
    Color Teal,
    Color Plum,
    bool HighContrast)
{
    public static UiPalette Create(bool highContrast)
    {
        if (highContrast)
        {
            return new UiPalette(
                new Color("000000"),
                new Color(0f, 0f, 0f, 0.98f),
                new Color("000000"),
                Colors.White,
                new Color("ffff66"),
                new Color("ffff99"),
                Colors.White,
                new Color("d9e2ec"),
                new Color("b7f08d"),
                new Color("ffe680"),
                new Color("ff8d7e"),
                new Color("8fe8ff"),
                new Color("d6b8ff"),
                true);
        }

        return new UiPalette(
            new Color("0A0F16"),
            new Color(0.055f, 0.082f, 0.122f, 0.90f),
            new Color("0E151F"),
            new Color("2B3948"),
            new Color("E6B85C"),
            new Color("F7D68A"),
            new Color("EAECEF"),
            new Color("93A4B8"),
            new Color("9AD47A"),
            new Color("FFE28A"),
            new Color("FF7B6E"),
            new Color("5AD2E6"),
            new Color("B89CFF"),
            false);
    }
}

public sealed class GameFonts
{
    public Font? Display { get; private set; }
    public Font? Body { get; private set; }
    public Font? Mono { get; private set; }

    public static GameFonts Load(string assetsRoot)
    {
        var fonts = new GameFonts();
        fonts.Display = LoadFont(Path.Combine(assetsRoot, "fonts", "Cinzel.ttf"));
        fonts.Body = LoadFont(Path.Combine(assetsRoot, "fonts", "PlusJakartaSans.ttf"), weight: 500, spacingSpace: 1);
        fonts.Mono = LoadFont(Path.Combine(assetsRoot, "fonts", "JetBrainsMono.ttf"));
        return fonts;
    }

    private static Font? LoadFont(string path, int weight = 0, int spacingSpace = 0)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            // Subpixel positioning + 2x oversampling keeps word spacing crisp at small
            // UI sizes (eliminates the cramped "A mythic"/"one AI" spacing artifact).
            var font = new FontFile
            {
                Antialiasing = TextServer.FontAntialiasing.Gray,
                SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
                Oversampling = 2.0f,
                Hinting = TextServer.Hinting.None,
                ForceAutohinter = false
            };
            font.LoadDynamicFont(path);
            if (weight > 0 || spacingSpace != 0)
            {
                var variation = new FontVariation { BaseFont = font };
                if (weight > 0)
                {
                    variation.VariationOpentype = new Godot.Collections.Dictionary
                    {
                        { "wght", weight }
                    };
                }

                if (spacingSpace != 0)
                {
                    variation.SpacingSpace = spacingSpace;
                }

                return variation;
            }

            return font;
        }
        catch
        {
            return null;
        }
    }
}

public static class HearthlineUi
{
    public static StyleBoxFlat PanelStyle(UiPalette p, Color fill, Color border, int borderWidth = 1, int radius = 8)
    {
        var style = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = border,
            AntiAliasing = true
        };
        style.SetBorderWidthAll(borderWidth);
        style.SetCornerRadiusAll(radius);
        style.ContentMarginLeft = 14f;
        style.ContentMarginRight = 14f;
        style.ContentMarginTop = 10f;
        style.ContentMarginBottom = 10f;
        return style;
    }

    public static PanelContainer Panel(UiPalette p, Color? fill = null, Color? border = null, int borderWidth = 1, int radius = 8)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", PanelStyle(p, fill ?? p.Panel, border ?? p.PanelBorder, borderWidth, radius));
        return panel;
    }

    public static Label Label(UiPalette p, GameFonts fonts, string text, int size, Color? color = null, bool display = false, bool mono = false, bool wrap = false)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (wrap)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }

        var font = display ? fonts.Display : mono ? fonts.Mono : fonts.Body;
        if (font is not null)
        {
            label.AddThemeFontOverride("font", font);
        }

        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? p.Text);
        return label;
    }

    public static Button Button(UiPalette p, GameFonts fonts, string text, Action onPressed, bool primary = false, bool danger = false, int fontSize = 14, bool displayFont = false, bool selected = false)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            Alignment = HorizontalAlignment.Center,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        button.Pressed += onPressed;
        StyleButton(button, p, fonts, primary, danger, fontSize, displayFont, selected);
        return button;
    }

    public static void StyleButton(Button button, UiPalette p, GameFonts fonts, bool primary = false, bool danger = false, int fontSize = 14, bool displayFont = false, bool selected = false)
    {
        var accent = danger ? p.Danger : primary || selected ? p.Gold : p.Teal;
        var baseFill = selected
            ? new Color(accent.R * 0.26f, accent.G * 0.26f, accent.B * 0.26f, 0.96f)
            : primary
                ? new Color(0.18f, 0.14f, 0.07f, 0.96f)
                : new Color(0.075f, 0.11f, 0.155f, 0.94f);
        var normal = PanelStyle(p, baseFill, new Color(accent, selected || primary ? 0.95f : 0.55f), selected ? 2 : 1, 6);
        normal.ContentMarginLeft = 12f;
        normal.ContentMarginRight = 12f;
        normal.ContentMarginTop = 6f;
        normal.ContentMarginBottom = 6f;
        var hover = PanelStyle(p, new Color(accent.R * 0.30f, accent.G * 0.30f, accent.B * 0.30f, 0.98f), p.GoldBright, selected || primary ? 2 : 1, 6);
        hover.ContentMarginLeft = 12f;
        hover.ContentMarginRight = 12f;
        hover.ContentMarginTop = 6f;
        hover.ContentMarginBottom = 6f;
        var pressed = PanelStyle(p, new Color(accent.R * 0.36f, accent.G * 0.36f, accent.B * 0.36f, 1f), p.GoldBright, selected || primary ? 2 : 1, 6);
        pressed.ContentMarginLeft = 12f;
        pressed.ContentMarginRight = 12f;
        pressed.ContentMarginTop = 6f;
        pressed.ContentMarginBottom = 6f;
        var disabled = PanelStyle(p, new Color(0.06f, 0.075f, 0.095f, 0.85f), new Color(p.PanelBorder, 0.55f), 1, 6);
        disabled.ContentMarginLeft = 12f;
        disabled.ContentMarginRight = 12f;
        disabled.ContentMarginTop = 6f;
        disabled.ContentMarginBottom = 6f;
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("disabled", disabled);
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        var font = displayFont ? fonts.Display : fonts.Body;
        if (font is not null)
        {
            button.AddThemeFontOverride("font", font);
        }

        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", p.Text);
        button.AddThemeColorOverride("font_hover_color", p.GoldBright);
        button.AddThemeColorOverride("font_pressed_color", p.GoldBright);
        button.AddThemeColorOverride("font_focus_color", p.Text);
        button.AddThemeColorOverride("font_disabled_color", new Color(p.Muted, 0.55f));
    }

    public static TextureRect TextureRectFull(Texture2D? texture, float width, float height)
    {
        var rect = new TextureRect
        {
            Texture = texture,
            Position = Vector2.Zero,
            Size = new Vector2(width, height),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        return rect;
    }

    public static ColorRect Rect(Color color, float x, float y, float width, float height, Control.MouseFilterEnum mouse = Control.MouseFilterEnum.Ignore)
    {
        return new ColorRect
        {
            Color = color,
            Position = new Vector2(x, y),
            Size = new Vector2(width, height),
            MouseFilter = mouse
        };
    }

    public static void ClearChildren(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
