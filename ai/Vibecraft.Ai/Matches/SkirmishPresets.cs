using Vibecraft.Ai.Bot;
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
    public const int MinAiVsAiCount = 2;
    public const int MaxAiVsAiCount = 9;

    /// <summary>
    /// Selects <paramref name="count"/> distinct start slots for a match. When
    /// <paramref name="random"/> is supplied, slots are sampled and ordered
    /// randomly; otherwise the lowest-numbered slots are returned in order.
    /// </summary>
    public static int[] PickStartSlots(MatchScenario scenario, int count, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Start slot count cannot be negative.");
        }

        var slots = scenario.Starts
            .OrderBy(start => start.Slot)
            .Select(start => start.Slot)
            .ToArray();
        if (count > slots.Length)
        {
            throw new ArgumentException(
                $"Scenario '{scenario.Id}' has {slots.Length} start slots but {count} are needed.",
                nameof(scenario));
        }

        if (random is null)
        {
            return slots.Take(count).ToArray();
        }

        for (var index = 0; index < count; index++)
        {
            var swapIndex = random.Next(index, slots.Length);
            (slots[index], slots[swapIndex]) = (slots[swapIndex], slots[index]);
        }

        return slots.AsSpan(0, count).ToArray();
    }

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
        return AiVsAi(
            scenario,
            2,
            index => index == 0 ? firstAiRace : secondAiRace);
    }

    /// <summary>
    /// Creates an AI-only spectator preset with 2-9 independent AIs on separate
    /// teams (free-for-all). Each AI can have its own race and difficulty.
    /// </summary>
    public static SkirmishParticipant[] AiVsAi(
        MatchScenario scenario,
        int aiCount,
        Func<int, string> aiRaceForIndex,
        Func<int, BotDifficulty>? aiDifficultyForIndex = null,
        Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(aiRaceForIndex);
        if (aiCount < MinAiVsAiCount || aiCount > MaxAiVsAiCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(aiCount),
                $"AI vs AI presets support between {MinAiVsAiCount} and {MaxAiVsAiCount} AIs.");
        }

        var startSlots = PickStartSlots(scenario, aiCount, random);
        var participants = new SkirmishParticipant[aiCount];
        for (var index = 0; index < aiCount; index++)
        {
            var race = aiRaceForIndex(index);
            if (string.IsNullOrWhiteSpace(race))
            {
                throw new ArgumentException(
                    $"AI race selector returned an empty race for AI {index + 1}.",
                    nameof(aiRaceForIndex));
            }

            var difficulty = aiDifficultyForIndex is null
                ? BotDifficulty.Normal
                : aiDifficultyForIndex(index);
            if (!Enum.IsDefined(difficulty))
            {
                throw new ArgumentException(
                    $"AI difficulty selector returned an unknown difficulty for AI {index + 1}.",
                    nameof(aiDifficultyForIndex));
            }

            participants[index] = new SkirmishParticipant(
                index,
                race,
                startSlots[index],
                index,
                IsHuman: false,
                Difficulty: difficulty);
        }

        return participants;
    }

    /// <summary>
    /// Creates a 1vN preset: player 0 on team 0, and N allied AIs on team 1.
    /// Slots use the scenario's start locations, optionally randomized when
    /// <paramref name="random"/> is supplied.
    /// </summary>
    public static SkirmishParticipant[] OneVsMany(
        MatchScenario scenario,
        int alliedAiCount,
        string humanRace,
        string aiRace,
        Func<int, string>? aiRaceForSlot = null,
        bool humanIsAi = false,
        Random? random = null)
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
        var startSlots = PickStartSlots(scenario, total, random);

        var participants = new SkirmishParticipant[total];
        participants[0] = new SkirmishParticipant(
            0,
            humanRace,
            startSlots[0],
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
                startSlots[slot],
                1);
        }

        return participants;
    }
}
