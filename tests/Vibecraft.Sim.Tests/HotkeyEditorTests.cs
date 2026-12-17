using Vibecraft.Sim.Input;

namespace Vibecraft.Sim.Tests;

public class HotkeyEditorTests
{
    [Fact]
    public void TrySetBinding_RebindsActionAndResolverHonorsNewKey()
    {
        var catalog = TestData.LoadActionCatalog();
        var profile = TestData.LoadClassicProfile();

        var result = HotkeyProfileEditor.TrySetBinding(profile, catalog, "order.attack_move", 0, "q");

        Assert.True(result.Success, result.Error);
        Assert.NotSame(profile, result.Profile);
        Assert.Equal(new[] { "Q" }, result.Profile.GetBindingStrings("order.attack_move"));
        Assert.Equal(new[] { "A" }, profile.GetBindingStrings("order.attack_move"));

        var resolver = HotkeyResolver.Compile(result.Profile, catalog);
        Assert.True(resolver.TryGetAction("Q", out var rebound));
        Assert.Equal("order.attack_move", rebound);
        Assert.False(resolver.TryGetAction("A", out _));
        Assert.Empty(HotkeyProfileValidator.Validate(result.Profile, catalog));
    }

    [Fact]
    public void TrySetBinding_RejectsConflictReservedParseAndUnsupportedSlot()
    {
        var catalog = TestData.LoadActionCatalog();
        var profile = TestData.LoadClassicProfile();

        var conflict = HotkeyProfileEditor.TrySetBinding(profile, catalog, "order.patrol", 0, "A");
        Assert.False(conflict.Success);
        Assert.Contains("order.attack_move", conflict.Error);
        Assert.Same(profile, conflict.Profile);
        Assert.Equal(new[] { "P" }, conflict.Profile.GetBindingStrings("order.patrol"));

        var reserved = HotkeyProfileEditor.TrySetBinding(profile, catalog, "order.patrol", 0, "Alt+F4");
        Assert.False(reserved.Success);
        Assert.Contains("reserved", reserved.Error, StringComparison.OrdinalIgnoreCase);

        var invalid = HotkeyProfileEditor.TrySetBinding(profile, catalog, "order.patrol", 0, "Ctrl+");
        Assert.False(invalid.Success);
        Assert.Contains("not valid", invalid.Error, StringComparison.OrdinalIgnoreCase);

        var unknown = HotkeyProfileEditor.TrySetBinding(profile, catalog, "no.such.action", 0, "K");
        Assert.False(unknown.Success);
        Assert.Contains("Unknown", unknown.Error);

        var badSlot = HotkeyProfileEditor.TrySetBinding(profile, catalog, "order.patrol", 2, "K");
        Assert.False(badSlot.Success);
        Assert.Contains("slot", badSlot.Error, StringComparison.OrdinalIgnoreCase);

        var noStopBinding = HotkeyProfileEditor.TryClearBinding(profile, catalog, "order.stop", 0).Profile;
        var secondWithoutFirst = HotkeyProfileEditor.TrySetBinding(noStopBinding, catalog, "order.stop", 1, "K");
        Assert.False(secondWithoutFirst.Success);
        Assert.Contains("slot 1", secondWithoutFirst.Error, StringComparison.OrdinalIgnoreCase);

        var duplicateSlot = HotkeyProfileEditor.TrySetBinding(profile, catalog, "order.attack_move", 0, "A");
        Assert.False(duplicateSlot.Success);
    }

    [Fact]
    public void TrySetBinding_SupportsSecondBindingAndClearPromotesOrRemoves()
    {
        var catalog = TestData.LoadActionCatalog();
        var profile = TestData.LoadClassicProfile();

        var second = HotkeyProfileEditor.TrySetBinding(profile, catalog, "order.hold_position", 1, "J");
        Assert.True(second.Success, second.Error);
        Assert.Equal(new[] { "H", "J" }, second.Profile.GetBindingStrings("order.hold_position"));
        var resolver = HotkeyResolver.Compile(second.Profile, catalog);
        Assert.True(resolver.TryGetAction("H", out var firstAction));
        Assert.True(resolver.TryGetAction("J", out var secondAction));
        Assert.Equal("order.hold_position", firstAction);
        Assert.Equal("order.hold_position", secondAction);

        var clearSecond = HotkeyProfileEditor.TryClearBinding(second.Profile, catalog, "order.hold_position", 1);
        Assert.True(clearSecond.Success, clearSecond.Error);
        Assert.Equal(new[] { "H" }, clearSecond.Profile.GetBindingStrings("order.hold_position"));

        var withTwo = second.Profile;
        var clearFirst = HotkeyProfileEditor.TryClearBinding(withTwo, catalog, "order.hold_position", 0);
        Assert.True(clearFirst.Success, clearFirst.Error);
        Assert.Equal(new[] { "J" }, clearFirst.Profile.GetBindingStrings("order.hold_position"));

        var clearLast = HotkeyProfileEditor.TryClearBinding(clearFirst.Profile, catalog, "order.hold_position", 0);
        Assert.True(clearLast.Success, clearLast.Error);
        Assert.Empty(clearLast.Profile.GetBindingStrings("order.hold_position"));
        Assert.Contains(
            HotkeyProfileValidator.Validate(clearLast.Profile, catalog),
            issue => issue.Code == HotkeyIssueCodes.UnboundAction && issue.ActionId == "order.hold_position");
    }

    [Fact]
    public void ResetFromClassic_RestoresAllBindings()
    {
        var catalog = TestData.LoadActionCatalog();
        var classic = TestData.LoadClassicProfile();
        var edited = HotkeyProfileEditor.TrySetBinding(classic, catalog, "order.attack_move", 0, "Q").Profile;

        var reset = HotkeyProfileEditor.ResetFrom(classic, "custom", "Custom");

        Assert.True(reset.Success);
        Assert.Equal("custom", reset.Profile.Id);
        Assert.Equal("Custom", reset.Profile.Name);
        Assert.Equal(new[] { "A" }, reset.Profile.GetBindingStrings("order.attack_move"));
        Assert.NotEqual(
            edited.GetBindingStrings("order.attack_move"),
            reset.Profile.GetBindingStrings("order.attack_move"));
        Assert.Empty(HotkeyProfileValidator.Validate(reset.Profile, catalog));
    }
}
