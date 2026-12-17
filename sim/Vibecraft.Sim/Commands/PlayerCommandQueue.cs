namespace Vibecraft.Sim.Commands;

public sealed class PlayerCommandQueue : ICommandSink
{
    private readonly Queue<PlayerCommand> _commands = new();

    public int Count => _commands.Count;

    public void Submit(PlayerCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Enqueue(command);
    }

    public bool TryDequeue(out PlayerCommand? command) => _commands.TryDequeue(out command);

    public IReadOnlyList<PlayerCommand> Drain()
    {
        if (_commands.Count == 0)
        {
            return Array.Empty<PlayerCommand>();
        }

        var commands = _commands.ToArray();
        _commands.Clear();
        return commands;
    }

    public void Clear() => _commands.Clear();
}
