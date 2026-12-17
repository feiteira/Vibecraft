using Vibecraft.Sim;
using Vibecraft.Sim.Commands;

namespace Vibecraft.Sim.Tests;

public class PlayerCommandTests
{
    [Fact]
    public void MoveUnitsCommand_CopiesUnitIdsAndKeepsPlayer()
    {
        var ids = new List<int> { 4, 7 };
        var command = new MoveUnitsCommand(2, ids, new Vec2(8.5f, 4.0f));
        ids.Add(9);

        Assert.Equal(2, command.PlayerId);
        Assert.Equal(new[] { 4, 7 }, command.UnitIds);
        Assert.Equal(new Vec2(8.5f, 4.0f), command.Target);
    }

    [Fact]
    public void MoveUnitsCommand_RejectsInvalidInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MoveUnitsCommand(-1, new[] { 1 }, Vec2.Zero));
        Assert.Throws<ArgumentException>(() =>
            new MoveUnitsCommand(0, Array.Empty<int>(), Vec2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MoveUnitsCommand(0, new[] { 1, -1 }, Vec2.Zero));
        Assert.Throws<ArgumentException>(() =>
            new MoveUnitsCommand(0, new[] { 1, 1 }, Vec2.Zero));
        Assert.Throws<ArgumentException>(() =>
            new MoveUnitsCommand(0, new[] { 1 }, new Vec2(float.NaN, 0f)));
    }

    [Fact]
    public void StopUnitsCommand_RequiresAtLeastOneUnit()
    {
        Assert.Throws<ArgumentException>(() => new StopUnitsCommand(0, Array.Empty<int>()));
        var command = new StopUnitsCommand(1, new[] { 3, 2 });
        Assert.Equal(new[] { 3, 2 }, command.UnitIds);
    }

    [Fact]
    public void PlayerCommandQueue_PreservesOrderAndDrains()
    {
        var queue = new PlayerCommandQueue();
        var move = new MoveUnitsCommand(0, new[] { 1 }, new Vec2(3f, 4f));
        var stop = new StopUnitsCommand(0, new[] { 1 });

        queue.Submit(move);
        queue.Submit(stop);
        Assert.Equal(2, queue.Count);

        var commands = queue.Drain();
        Assert.Equal(2, commands.Count);
        Assert.Same(move, commands[0]);
        Assert.Same(stop, commands[1]);
        Assert.Equal(0, queue.Count);
        Assert.Empty(queue.Drain());
    }

    [Fact]
    public void PlayerCommandQueue_TryDequeueAndClear()
    {
        var queue = new PlayerCommandQueue();
        var move = new MoveUnitsCommand(0, new[] { 1 }, new Vec2(3f, 4f));
        queue.Submit(move);

        Assert.True(queue.TryDequeue(out var command));
        Assert.Same(move, command);
        Assert.False(queue.TryDequeue(out _));

        queue.Submit(move);
        queue.Clear();
        Assert.Equal(0, queue.Count);
    }
}
