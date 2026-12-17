namespace Vibecraft.Sim.Commands;

public sealed record CastAbilityCommand : PlayerCommand
{
    public CastAbilityCommand(
        int playerId,
        int casterUnitId,
        string abilityId,
        int targetEntityId = -1)
        : base(playerId)
    {
        CasterUnitId = CommandValidation.ValidateEntityId(casterUnitId, nameof(casterUnitId));
        AbilityId = CommandValidation.ValidateTypeId(abilityId, nameof(abilityId));
        if (targetEntityId < -1)
        {
            throw new ArgumentOutOfRangeException(nameof(targetEntityId), "Target entity id must be -1 or non-negative.");
        }

        TargetEntityId = targetEntityId;
    }

    public int CasterUnitId { get; }

    public string AbilityId { get; }

    public int TargetEntityId { get; }
}
