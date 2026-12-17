using Vibecraft.Sim.Input;

namespace Vibecraft.Sim.Tests;

public class ControlGroupTests
{
    [Fact]
    public void CreateAddRemoveAndSteal_UpdateGroupsAsDocumented()
    {
        var selection = new SelectionState();
        var groups = new ControlGroupController(selection);

        selection.Select(new[] { 1, 2 });
        groups.CreateFromSelection(0);
        Assert.Equal(new[] { 1, 2 }, groups.GetGroup(0));

        selection.Select(new[] { 2, 3 });
        groups.AddSelectionToGroup(0);
        Assert.Equal(new[] { 1, 2, 3 }, groups.GetGroup(0));

        selection.Select(new[] { 2 });
        groups.RemoveSelectionFromGroup(0);
        Assert.Equal(new[] { 1, 3 }, groups.GetGroup(0));

        selection.Select(new[] { 1, 3, 4 });
        groups.CreateFromSelection(1);
        Assert.Equal(new[] { 1, 3, 4 }, groups.GetGroup(1));

        selection.Select(new[] { 1, 4 });
        groups.StealSelectionToGroup(2);

        Assert.Equal(new[] { 3 }, groups.GetGroup(0));
        Assert.Equal(new[] { 3 }, groups.GetGroup(1));
        Assert.Equal(new[] { 1, 4 }, groups.GetGroup(2));
        Assert.Equal(new[] { 1, 4 }, selection.UnitIds);
    }

    [Fact]
    public void AddingSelection_IsDuplicateFree()
    {
        var selection = new SelectionState();
        var groups = new ControlGroupController(selection);

        selection.Select(new[] { 1, 1, 2, 2 });
        groups.CreateFromSelection(0);
        groups.AddSelectionToGroup(0);

        Assert.Equal(new[] { 1, 2 }, groups.GetGroup(0));
        Assert.Equal(2, selection.Count);
    }

    [Fact]
    public void CreateFromSelection_WithEmptySelection_IsNoOp()
    {
        var selection = new SelectionState();
        var groups = new ControlGroupController(selection);

        selection.Select(new[] { 5, 6 });
        groups.CreateFromSelection(3);
        selection.Clear();
        groups.CreateFromSelection(3);

        Assert.Equal(new[] { 5, 6 }, groups.GetGroup(3));
    }

    [Fact]
    public void StealSelection_AddsToNewGroupAndRemovesFromOthers()
    {
        var selection = new SelectionState();
        var groups = new ControlGroupController(selection);

        selection.Select(new[] { 1, 2 });
        groups.CreateFromSelection(0);

        selection.Select(new[] { 9 });
        groups.AddSelectionToGroup(1);

        selection.Select(new[] { 2 });
        groups.StealSelectionToGroup(1);

        Assert.Equal(new[] { 1 }, groups.GetGroup(0));
        Assert.Equal(new[] { 9, 2 }, groups.GetGroup(1));
    }

    [Fact]
    public void RecallGroup_PrunesDead_AndSelectsSurvivors()
    {
        var selection = new SelectionState();
        var groups = new ControlGroupController(selection);

        selection.Select(new[] { 1, 2, 3 });
        groups.CreateFromSelection(0);

        selection.Select(new[] { 9 });
        var recalled = groups.RecallGroup(0, unitId => unitId != 1);

        Assert.Equal(new[] { 2, 3 }, recalled);
        Assert.Equal(new[] { 2, 3 }, groups.GetGroup(0));
        Assert.Equal(new[] { 2, 3 }, selection.UnitIds);
    }

    [Fact]
    public void RecallEmptyOrAllDeadGroup_DoesNotClearSelection()
    {
        var selection = new SelectionState();
        var groups = new ControlGroupController(selection);

        selection.Select(new[] { 7 });
        var emptyRecall = groups.RecallGroup(4);
        Assert.Empty(emptyRecall);
        Assert.Equal(new[] { 7 }, selection.UnitIds);

        groups.CreateFromSelection(5);
        var deadRecall = groups.RecallGroup(5, _ => false);
        Assert.Empty(deadRecall);
        Assert.Empty(groups.GetGroup(5));
        Assert.Equal(new[] { 7 }, selection.UnitIds);
    }

    [Fact]
    public void PruneDead_RemovesDeadUnitsFromEveryGroup()
    {
        var selection = new SelectionState();
        var groups = new ControlGroupController(selection);

        selection.Select(new[] { 1, 2, 3 });
        groups.CreateFromSelection(0);
        groups.CreateFromSelection(1);
        selection.Select(new[] { 3, 4 });
        groups.CreateFromSelection(2);
        selection.Select(new[] { 10 });

        groups.PruneDead(unitId => unitId is 2 or 4 or 10);

        Assert.Equal(new[] { 2 }, groups.GetGroup(0));
        Assert.Equal(new[] { 2 }, groups.GetGroup(1));
        Assert.Equal(new[] { 4 }, groups.GetGroup(2));
        Assert.Equal(new[] { 10 }, selection.UnitIds);
    }

    [Fact]
    public void GroupIndex_IsValidated()
    {
        var groups = new ControlGroupController();

        Assert.Equal(ControlGroupController.DefaultGroupCount, groups.GroupCount);
        Assert.Equal(0, groups.GetGroupSize(9));

        Assert.Throws<ArgumentOutOfRangeException>(() => groups.GetGroup(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => groups.GetGroup(10));
        Assert.Throws<ArgumentOutOfRangeException>(() => groups.CreateFromSelection(10));
        Assert.Throws<ArgumentOutOfRangeException>(() => groups.RecallGroup(10));
    }

    [Fact]
    public void SelectionState_AddRemoveAndClear_AreDuplicateFree()
    {
        var selection = new SelectionState();

        selection.Add(new[] { 3, 4, 3 });
        selection.Add(new[] { 4, 5 });
        Assert.Equal(new[] { 3, 4, 5 }, selection.UnitIds);

        selection.Remove(new[] { 4, 99 });
        Assert.Equal(new[] { 3, 5 }, selection.UnitIds);
        Assert.False(selection.Contains(4));
        Assert.True(selection.Contains(5));

        selection.Clear();
        Assert.Empty(selection.UnitIds);
    }
}
