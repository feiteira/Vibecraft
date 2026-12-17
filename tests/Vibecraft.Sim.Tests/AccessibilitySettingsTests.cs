using Vibecraft.Sim.Input;

namespace Vibecraft.Sim.Tests;

public class AccessibilitySettingsTests
{
    [Fact]
    public void DefaultsAndNormalization_ClampScaleAndCycleSteps()
    {
        var defaults = AccessibilitySettings.Default;
        Assert.Equal(1.0f, defaults.UiScale);
        Assert.False(defaults.HighContrast);
        Assert.False(defaults.ShowCommandLog);

        Assert.Equal(AccessibilitySettings.MinUiScale, AccessibilitySettings.ClampUiScale(0.1f));
        Assert.Equal(AccessibilitySettings.MaxUiScale, AccessibilitySettings.ClampUiScale(4f));
        Assert.Equal(1.0f, AccessibilitySettings.ClampUiScale(float.NaN));
        Assert.Equal(AccessibilitySettings.MaxUiScale, (AccessibilitySettings.Default with { UiScale = 9f }).Normalize().UiScale);

        Assert.Equal(0.85f, AccessibilitySettings.NextUiScale(0.75f));
        Assert.Equal(1.0f, AccessibilitySettings.NextUiScale(0.85f));
        Assert.Equal(1.1f, AccessibilitySettings.NextUiScale(1.0f));
        Assert.Equal(1.25f, AccessibilitySettings.NextUiScale(1.1f));
        Assert.Equal(1.5f, AccessibilitySettings.NextUiScale(1.25f));
        Assert.Equal(0.75f, AccessibilitySettings.NextUiScale(1.5f));
        Assert.Equal(0.75f, AccessibilitySettings.NextUiScale(99f));
    }

    [Fact]
    public void SaveLoad_RoundTripsAndMissingFileReturnsDefaults()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"vibecraft_access_missing_{Guid.NewGuid():N}.json");
        var missing = AccessibilitySettings.LoadFromFile(missingPath);
        Assert.Equal(AccessibilitySettings.Default, missing);

        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_access_{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AccessibilitySettings
            {
                UiScale = 1.25f,
                HighContrast = true,
                ShowCommandLog = false
            };
            settings.SaveToFile(path);
            var json = File.ReadAllText(path);
            Assert.Contains("\"uiScale\": 1.25", json);
            Assert.Contains("\"highContrast\": true", json);
            Assert.Contains("\"showCommandLog\": false", json);

            var loaded = AccessibilitySettings.LoadFromFile(path);
            Assert.Equal(settings, loaded);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void LoadFromJson_ClampsOutOfRangeScaleAndRejectsWrongTypes()
    {
        var clamped = AccessibilitySettings.LoadFromJson("{\"uiScale\": 9.0, \"highContrast\": true}");
        Assert.Equal(AccessibilitySettings.MaxUiScale, clamped.UiScale);
        Assert.True(clamped.HighContrast);
        Assert.False(clamped.ShowCommandLog);

        var pascalCase = AccessibilitySettings.LoadFromJson("{\"UiScale\": 0.85, \"HighContrast\": true, \"ShowCommandLog\": false}");
        Assert.Equal(0.85f, pascalCase.UiScale);
        Assert.True(pascalCase.HighContrast);
        Assert.False(pascalCase.ShowCommandLog);

        Assert.Throws<FormatException>(() => AccessibilitySettings.LoadFromJson("{\"uiScale\": \"big\"}"));
        Assert.Throws<FormatException>(() => AccessibilitySettings.LoadFromJson("{\"highContrast\": 1}"));
        Assert.Throws<FormatException>(() => AccessibilitySettings.LoadFromJson("[]"));
    }
}
