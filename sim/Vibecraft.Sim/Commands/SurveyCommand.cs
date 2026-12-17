namespace Vibecraft.Sim.Commands;

public sealed record SurveyCommand : PlayerCommand
{
    public SurveyCommand(int playerId, Vec2 target)
        : base(playerId)
    {
        Target = CommandValidation.ValidatePoint(target, nameof(target));
    }

    public Vec2 Target { get; }
}
