namespace Vibecraft.Sim.Commands;

public abstract record PlayerCommand
{
    protected PlayerCommand(int playerId)
    {
        if (playerId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(playerId), "Player id must be non-negative.");
        }

        PlayerId = playerId;
    }

    public int PlayerId { get; }
}
