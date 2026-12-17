namespace Vibecraft.Sim.Commands;

public sealed record SandboxGrantCommand : PlayerCommand
{
    public SandboxGrantCommand(int playerId, int loam, int lumen)
        : base(playerId)
    {
        if (loam < 0 || lumen < 0 || loam > 100000 || lumen > 100000)
        {
            throw new ArgumentOutOfRangeException(nameof(loam), "Sandbox grant amounts must be between 0 and 100000.");
        }

        Loam = loam;
        Lumen = lumen;
    }

    public int Loam { get; }

    public int Lumen { get; }
}
