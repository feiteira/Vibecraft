using Vibecraft.Sim.Input;

namespace Vibecraft.Sim.Tests;

public class HotkeyTests
{
    [Fact]
    public void ClassicProfile_ValidatesWithNoIssues()
    {
        var catalog = TestData.LoadActionCatalog();
        var profile = TestData.LoadClassicProfile();

        var issues = HotkeyProfileValidator.Validate(profile, catalog);

        Assert.True(
            issues.Count == 0,
            string.Join(Environment.NewLine, issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}")));
    }

    [Fact]
    public void ActionCatalog_ExpandsExplicitActionsAndFamilies()
    {
        var catalog = TestData.LoadActionCatalog();

        Assert.Equal(88, catalog.Count);
        Assert.True(catalog.TryGetAction("group.recall_10", out var recallTen));
        Assert.Equal("Recall Control Group 10", recallTen.Name);
        Assert.Equal("Control Groups", recallTen.Category);
        Assert.True(catalog.TryGetAction("camera.goto_8", out var gotoEight));
        Assert.Equal("Jump to Camera Location 8", gotoEight.Name);
        Assert.False(catalog.TryGetAction("group.recall_11", out _));
    }

    [Theory]
    [InlineData("A", "order.attack_move")]
    [InlineData("M", "order.move")]
    [InlineData("S", "order.stop")]
    [InlineData("H", "order.hold_position")]
    [InlineData("P", "order.patrol")]
    [InlineData("1", "group.recall_1")]
    [InlineData("0", "group.recall_10")]
    [InlineData("Ctrl+1", "group.create_1")]
    [InlineData("Shift+2", "group.add_2")]
    [InlineData("Alt+3", "group.steal_3")]
    [InlineData("Ctrl+Shift+0", "group.remove_10")]
    [InlineData("F1", "selection.idle_worker")]
    [InlineData("F2", "selection.army")]
    [InlineData("Tab", "selection.next_subgroup")]
    [InlineData("Shift+Tab", "selection.previous_subgroup")]
    [InlineData("Space", "camera.center_on_selection")]
    [InlineData("Backspace", "camera.base_cycle")]
    [InlineData("Shift+Backspace", "camera.base_cycle_reverse")]
    [InlineData("Shift+F1", "camera.goto_1")]
    [InlineData("Ctrl+Shift+F8", "camera.save_8")]
    [InlineData("ArrowLeft", "camera.pan_left")]
    [InlineData("WheelUp", "camera.zoom_in")]
    [InlineData("Mouse1", "selection.click")]
    [InlineData("Mouse2", "order.smart_command")]
    [InlineData("Escape", "ui.menu")]
    [InlineData("Enter", "ui.chat")]
    public void ClassicProfile_ResolvesExpectedActions(string input, string expectedAction)
    {
        var resolver = HotkeyResolver.Compile(TestData.LoadClassicProfile(), TestData.LoadActionCatalog());

        Assert.True(resolver.TryGetAction(input, out var actionId), $"Expected '{input}' to resolve.");
        Assert.Equal(expectedAction, actionId);
    }

    [Fact]
    public void ClassicProfile_ResolvesAllCameraBookmarkSaveAndGotoBindings()
    {
        var resolver = HotkeyResolver.Compile(TestData.LoadClassicProfile(), TestData.LoadActionCatalog());
        for (var location = 1; location <= 8; location++)
        {
            Assert.True(resolver.TryGetAction($"Ctrl+Shift+F{location}", out var saveAction));
            Assert.Equal($"camera.save_{location}", saveAction);
            Assert.True(resolver.TryGetAction($"Shift+F{location}", out var gotoAction));
            Assert.Equal($"camera.goto_{location}", gotoAction);
            Assert.False(resolver.TryGetAction($"Ctrl+F{location}", out _));
        }
    }

    [Fact]
    public void BindingParser_NormalizesModifiersAndAliases()
    {
        Assert.Equal("Ctrl+Shift+F1", KeyBinding.Parse("control+shift+f1").ToString());
        Assert.Equal("Alt+2", KeyBinding.Parse("option+2").ToString());
        Assert.Equal("Meta+Space", KeyBinding.Parse("cmd+space").ToString());
        Assert.Equal("Escape", KeyBinding.Parse("esc").ToString());
        Assert.Equal("Enter", KeyBinding.Parse("return").ToString());
        Assert.Equal("Mouse1", KeyBinding.Parse("mouseleft").ToString());
        Assert.Equal("A", KeyBinding.Parse("a").Code);

        Assert.Equal(KeyBinding.Parse("ctrl+shift+f1"), KeyBinding.Parse("Ctrl+Shift+F1"));
        Assert.Equal(new KeyBinding("f1", KeyModifiers.Ctrl | KeyModifiers.Shift), KeyBinding.Parse("Shift+Ctrl+F1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl+")]
    [InlineData("+A")]
    [InlineData("Ctrl++A")]
    [InlineData("Ctrl+Ctrl+A")]
    [InlineData("Ctrl+Shift")]
    [InlineData("NotAKey")]
    [InlineData("Ctrl+NotAKey")]
    public void BindingParser_RejectsMalformedBindings(string? text)
    {
        Assert.False(KeyBinding.TryParse(text, out _));
        Assert.Throws<FormatException>(() => KeyBinding.Parse(text!));
    }

    [Fact]
    public void KeyBinding_Constructor_NormalizesAndValidatesCode()
    {
        var binding = new KeyBinding("a", KeyModifiers.Ctrl);
        Assert.Equal("A", binding.Code);
        Assert.Equal("Ctrl+A", binding.ToString());

        Assert.Throws<ArgumentException>(() => new KeyBinding("NotAKey"));
    }

    [Fact]
    public void ReservedChords_AreReportedAndNotResolved()
    {
        var catalog = TestData.LoadActionCatalog();
        var profile = TestData.LoadClassicProfile().Clone("reserved", "Reserved Test");
        profile.SetBindings("order.attack_move", new[] { "Alt+F4" });

        var issues = HotkeyProfileValidator.Validate(profile, catalog);
        var reserved = issues.Where(issue => issue.Code == HotkeyIssueCodes.ReservedChord).ToArray();

        var issue = Assert.Single(reserved);
        Assert.Equal(HotkeyIssueSeverity.Error, issue.Severity);
        Assert.Equal("order.attack_move", issue.ActionId);
        Assert.Equal(KeyBinding.Parse("Alt+F4"), issue.Binding);

        var resolver = HotkeyResolver.Compile(profile, catalog);
        Assert.False(resolver.TryGetAction("Alt+F4", out _));
    }

    [Fact]
    public void Conflicts_AreScopedByConflictGroup()
    {
        const string catalogJson = """
        {
          "actions": [
            { "id": "card.u1.ability", "name": "U1 Ability", "category": "Card", "conflictGroup": "card:u1" },
            { "id": "card.u2.ability", "name": "U2 Ability", "category": "Card", "conflictGroup": "card:u2" },
            { "id": "g.a", "name": "Global A", "category": "Global", "conflictGroup": "global" },
            { "id": "g.b", "name": "Global B", "category": "Global", "conflictGroup": "global" }
          ]
        }
        """;

        var catalog = HotkeyActionCatalog.ParseJson(catalogJson);
        var profile = new HotkeyProfile("test", "Test");
        profile.SetBindings("g.a", new[] { "Q" });
        profile.SetBindings("g.b", new[] { "Q" });
        profile.SetBindings("card.u1.ability", new[] { "Q" });
        profile.SetBindings("card.u2.ability", new[] { "Q" });

        var issues = HotkeyProfileValidator.Validate(profile, catalog);
        var conflict = Assert.Single(issues);
        Assert.Equal(HotkeyIssueCodes.Conflict, conflict.Code);
        Assert.Equal(HotkeyIssueSeverity.Error, conflict.Severity);
        Assert.Equal("g.b", conflict.ActionId);
        Assert.Equal(KeyBinding.Parse("Q"), conflict.Binding);
        Assert.Contains("g.a", conflict.Message);
        Assert.Contains("g.b", conflict.Message);

        // Malformed profiles still compile for the editor; catalog order wins.
        var resolver = HotkeyResolver.Compile(profile, catalog);
        Assert.True(resolver.TryGetAction("Q", out var resolved));
        Assert.Equal("card.u1.ability", resolved);
    }

    [Fact]
    public void UnknownActionsAndParseErrors_AreReportedWithoutThrowingOnLoad()
    {
        var catalog = TestData.LoadActionCatalog();
        var profile = new HotkeyProfile("broken", "Broken");
        profile.SetBindings("mystery.action", new[] { "X" });
        profile.SetBindings("order.stop", new[] { "Ctrl+" });

        var issues = HotkeyProfileValidator.Validate(profile, catalog);

        Assert.Contains(issues, issue => issue.Code == HotkeyIssueCodes.UnknownAction && issue.ActionId == "mystery.action");
        Assert.Contains(issues, issue => issue.Code == HotkeyIssueCodes.ParseError && issue.ActionId == "order.stop");
        Assert.Contains(issues, issue =>
            issue.Code == HotkeyIssueCodes.UnboundAction &&
            issue.ActionId == "order.stop" &&
            issue.Severity == HotkeyIssueSeverity.Warning);

        var resolver = HotkeyResolver.Compile(profile, catalog);
        Assert.False(resolver.TryGetAction("X", out _));
        Assert.False(resolver.TryGetAction("Ctrl+", out _));
    }

    [Fact]
    public void Profile_CloneIsIndependent_AndSaveLoadRoundTrips()
    {
        var catalog = TestData.LoadActionCatalog();
        var original = TestData.LoadClassicProfile();
        var clone = original.Clone("custom", "Custom Profile");
        clone.SetBindings("order.attack_move", new[] { "Q", "Ctrl+Q" });

        Assert.Equal(new[] { "A" }, original.GetBindingStrings("order.attack_move"));
        Assert.Equal(new[] { "Q", "Ctrl+Q" }, clone.GetBindingStrings("order.attack_move"));

        var tempPath = Path.Combine(Path.GetTempPath(), $"vibecraft-hotkeys-{Guid.NewGuid():N}.json");
        try
        {
            clone.SaveToFile(tempPath);
            var loaded = HotkeyProfile.LoadFromFile(tempPath);

            Assert.Equal("custom", loaded.Id);
            Assert.Equal("Custom Profile", loaded.Name);
            Assert.Equal(new[] { "Q", "Ctrl+Q" }, loaded.GetBindingStrings("order.attack_move"));
            Assert.Equal(clone.ToJson(), loaded.ToJson());
            Assert.Empty(HotkeyProfileValidator.Validate(loaded, catalog));
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void Profile_LoadRejectsUnsupportedSchemaVersion()
    {
        const string json = """
        {
          "schemaVersion": 99,
          "id": "future",
          "name": "Future"
        }
        """;

        Assert.Throws<NotSupportedException>(() => HotkeyProfile.LoadFromJson(json));
    }

    [Fact]
    public void TooManyBindings_AndDuplicateBindings_AreWarnings()
    {
        var catalog = TestData.LoadActionCatalog();

        var tooMany = TestData.LoadClassicProfile().Clone("many", "Many");
        tooMany.SetBindings("order.attack_move", new[] { "A", "B", "C" });
        var tooManyIssues = HotkeyProfileValidator.Validate(tooMany, catalog);
        Assert.Contains(tooManyIssues, issue =>
            issue.Code == HotkeyIssueCodes.TooManyBindings && issue.ActionId == "order.attack_move");
        Assert.DoesNotContain(tooManyIssues, issue => issue.Severity == HotkeyIssueSeverity.Error);

        var duplicate = TestData.LoadClassicProfile().Clone("duplicate", "Duplicate");
        duplicate.SetBindings("order.attack_move", new[] { "A", "a" });
        var duplicateIssues = HotkeyProfileValidator.Validate(duplicate, catalog);
        Assert.Contains(duplicateIssues, issue =>
            issue.Code == HotkeyIssueCodes.DuplicateBinding && issue.ActionId == "order.attack_move");
        Assert.DoesNotContain(duplicateIssues, issue => issue.Severity == HotkeyIssueSeverity.Error);
    }

    [Fact]
    public void UnboundAction_IsAWarning_AndDoesNotResolve()
    {
        var catalog = TestData.LoadActionCatalog();
        var profile = TestData.LoadClassicProfile().Clone("unbound", "Unbound");
        profile.ClearBindings("order.stop");

        var issues = HotkeyProfileValidator.Validate(profile, catalog);
        Assert.Contains(issues, issue =>
            issue.Code == HotkeyIssueCodes.UnboundAction &&
            issue.ActionId == "order.stop" &&
            issue.Severity == HotkeyIssueSeverity.Warning);

        var resolver = HotkeyResolver.Compile(profile, catalog);
        Assert.False(resolver.TryGetAction("S", out _));
    }
}
