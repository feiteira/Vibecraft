namespace Vibecraft.Sim.Commands;

public sealed record SkipStorySequenceCommand : PlayerCommand
{
    public SkipStorySequenceCommand(int playerId, string sequenceId) : base(playerId)
    {
        SequenceId = CommandValidation.ValidateTypeId(sequenceId, nameof(sequenceId));
    }

    public string SequenceId { get; }
}
