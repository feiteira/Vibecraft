namespace Vibecraft.Sim.Commands;

public sealed record ChooseStoryOptionCommand : PlayerCommand
{
    public ChooseStoryOptionCommand(int playerId, string optionId) : base(playerId)
    {
        OptionId = CommandValidation.ValidateTypeId(optionId, nameof(optionId));
    }

    public string OptionId { get; }
}
