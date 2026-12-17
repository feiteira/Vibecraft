using Vibecraft.Sim;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Matches;

/// <summary>
/// Builds fair, deterministic participant presets for skirmish modes. Shared by
/// tests and the client setup menu so 1vN team wiring stays in one place.
/// </summary>
public static class SkirmishPresets
{
    public const int MinAlliedAiCount = 1;
    public const int MaxAlliedAiCount = 8;

    /// <summary>
    /// Creates a 1v1 spectator preset where both players are AI-controlled.
    /// </summary>
    public static SkirmishParticipant[] AiVsAi(
        MatchScenario scenario,
        string firstAiRace,
        string secondAiRace)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstAiRace);
        ArgumentException.ThrowIfNullOrWhiteSpace(secondAiRace);
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(2).ToArray();
        if (starts.Length < 2)
        {
            throw new ArgumentException(
                $"Scenario '{scenario.Id}' has {starts.Length} start slots but AI vs AI needs 2.",
                nameof(scenario));
        }

        return
        [
            new SkirmishParticipant(0, firstAiRace, starts[0].Slot, 0, IsHuman: false),
            new SkirmishParticipant(1, secondAiRace, starts[1].Slot, 1, IsHuman: false)
        ];
    }

    /// <summary>
    /// Creates a 1vN preset: player 0 on team 0, and N allied AIs on team 1.
    /// Slots use the scenario's start locations ordered by slot id.
    /// </summary>
    public static SkirmishParticipant[] OneVsMany(
        MatchScenario scenario,
        int alliedAiCount,
        string humanRace,
        string aiRace,
        Func<int, string>? aiRaceForSlot = null,
        bool humanIsAi = false)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        if (alliedAiCount < MinAlliedAiCount || alliedAiCount > MaxAlliedAiCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(alliedAiCount),
                $"1vN presets support between {MinAlliedAiCount} and {MaxAlliedAiCount} allied AIs.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(humanRace);
        ArgumentException.ThrowIfNullOrWhiteSpace(aiRace);
        var total = 1 + alliedAiCount;
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(total).ToArray();
        if (starts.Length < total)
        {
            throw new ArgumentException(
                $"Scenario '{scenario.Id}' has {starts.Length} start slots but 1v{alliedAiCount} needs {total}.",
                nameof(scenario));
        }

        var participants = new SkirmishParticipant[total];
        participants[0] = new SkirmishParticipant(
            0,
            humanRace,
            starts[0].Slot,
            0,
            IsHuman: !humanIsAi);
        for (var slot = 1; slot < total; slot++)
        {
            var race = aiRaceForSlot is null ? aiRace : aiRaceForSlot(slot);
            if (string.IsNullOrWhiteSpace(race))
            {
                throw new ArgumentException(
                    $"AI race selector returned an empty race for slot {slot}.",
                    nameof(aiRaceForSlot));
            }

            participants[slot] = new SkirmishParticipant(
                slot,
                race,
                starts[slot].Slot,
                1);
        }

        return participants;
    }
}
