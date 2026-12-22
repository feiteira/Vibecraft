using System.Globalization;
using Godot;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client.UI;

public partial class MapEditorView
{
    private int _storyNewStepKindIndex;
    private float _storySplineSampleT = 0.5f;
    private string _storyAtmosphereBiome = "hearthline_meadow";
    private float _storyAtmosphereQuiet;
    private CampaignDifficulty _storyPlayDifficulty = CampaignDifficulty.Standard;

    // ---------------------------------------------------------------------
    // Shared helpers
    // ---------------------------------------------------------------------

    private StoryMissionDefinition EnsureStory()
    {
        var doc = _session!.Document;
        if (doc.Story is not null)
        {
            return doc.Story;
        }

        var race = ResolveDefaultRace(doc);
        var enemy = race == "earthans" ? "choir" : "earthans";
        return new StoryMissionDefinition(
            doc.Id,
            race,
            "ACT I",
            1,
            doc.Name,
            string.Empty,
            race,
            enemy,
            ParTicks: 1200,
            DifficultyScaling: new CampaignDifficultyScaling(
                new CampaignDifficultyTierScaling(1.25f, 0.75f, 0.75f, 1.25f, 1.25f),
                new CampaignDifficultyTierScaling(1f, 1f, 1f, 1f, 1f),
                new CampaignDifficultyTierScaling(0.85f, 1.2f, 1.2f, 0.85f, 0.85f),
                new CampaignDifficultyTierScaling(0.7f, 1.45f, 1.45f, 0.7f, 0.7f)),
            StartingResources: new StoryStartingResources(200, 0),
            Outcomes: new[]
            {
                new StoryOutcomeDefinition("fallback", "Default Outcome", "Default mission outcome.", Array.Empty<string>())
            },
            Mastery: new StoryMasteryDefinition(1200));
    }

    private static string ResolveDefaultRace(MapDocument doc)
    {
        var first = doc.PlayerSlots.OrderBy(slot => slot.Slot).FirstOrDefault(slot => !string.IsNullOrWhiteSpace(slot.DefaultRace));
        if (first?.DefaultRace is string race && RaceIds.Contains(race))
        {
            return race;
        }

        foreach (var unit in doc.PreplacedUnits)
        {
            var dot = unit.UnitTypeId.IndexOf('.');
            if (dot > 0 && RaceIds.Contains(unit.UnitTypeId[..dot]))
            {
                return unit.UnitTypeId[..dot];
            }
        }

        return "earthans";
    }

    private void CommitStory(Func<StoryMissionDefinition, StoryMissionDefinition> update)
    {
        if (_session is null)
        {
            return;
        }

        var current = EnsureStory();
        _session.SetMissionStory(update(current));
        NotifyDocument(MapEditorChangeKind.Story);
    }

    private string[] CatalogIds(Func<MatchCatalog, IEnumerable<string>> selector)
    {
        if (_catalog is null)
        {
            return Array.Empty<string>();
        }

        return selector(_catalog).OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    private string[] CatalogUnitIds() => CatalogIds(catalog => catalog.Units.Keys);
    private string[] CatalogBuildingIds() => CatalogIds(catalog => catalog.Buildings.Keys);
    private string[] CatalogUpgradeIds() => CatalogIds(catalog => catalog.Upgrades.Keys);
    private string[] CatalogAddonIds() => CatalogIds(catalog => catalog.Addons.Keys);

    private string[] FlipbookIds()
    {
        if (_catalog is null)
        {
            return Array.Empty<string>();
        }

        return _catalog.Units.Keys.Concat(_catalog.Buildings.Keys)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }

    private static string[] WithNone(string[] items) => new[] { "(none)" }.Concat(items).ToArray();

    private static string[] PortraitPickerItems() =>
        WithNone(CanonicalPortraitIds.Concat(RaceFallbackPortraits).ToArray());

    private static string[] FlipbookPickerItems(string[] flipbooks) =>
        new[] { "(auto)" }.Concat(flipbooks).ToArray();

    private string[] AreaPickerItems() =>
        WithNone(_session!.Document.Areas.Select(area => area.Id).ToArray());

    private string[] ObjectivePickerItems() =>
        WithNone(_session!.Document.Objectives.Select(objective => objective.Id).ToArray());

    private string[] ShotPickerItems() =>
        WithNone(_session!.Document.CameraShots.Select(shot => shot.Id).ToArray());

    private string[] SequencePickerItems() =>
        WithNone(_session!.Document.StorySequences.Select(sequence => sequence.Id).ToArray());

    private string[] QuietZonePickerItems() =>
        WithNone(_session!.Document.QuietZones.Select(zone => zone.Id).ToArray());

    private string[] TriggerPickerItems() =>
        WithNone(_session!.Document.Triggers.Select(trigger => trigger.Id).ToArray());

    private string[] PreplacedUnitPickerItems() =>
        WithNone(_session!.Document.PreplacedUnits.Select(unit => unit.Id).ToArray());

    private string[] RacePickerItems(bool includeNone) =>
        (includeNone ? new[] { "(none)" } : Array.Empty<string>())
        .Concat(RaceIds)
        .ToArray();

    private static int IndexOrZero(string? value, string[] items, int fallback = 0)
    {
        if (value is null)
        {
            return fallback;
        }

        var index = Array.IndexOf(items, value);
        return index >= 0 ? index : fallback;
    }

    private static string? ValueOrNull(string[] items, int selected) =>
        selected <= 0 ? null : items[Math.Clamp(selected, 0, items.Length - 1)];

    private void AddLineRow(VBoxContainer root, string label, string initial, Action<string> commit, string placeholder = "")
    {
        root.AddChild(LabeledRow(label, MakeLineEdit(initial, commit, placeholder)));
    }

    private void AddOptionRow(VBoxContainer root, string label, string[] items, int selected, Action<int> commit)
    {
        root.AddChild(LabeledRow(label, MakeOption(items, Math.Clamp(selected, 0, Math.Max(0, items.Length - 1)), commit)));
    }

    private static string UniqueId(string prefix, IEnumerable<string> existing)
    {
        var set = existing.ToHashSet(StringComparer.Ordinal);
        for (var i = 1; i < 10000; i++)
        {
            var candidate = $"{prefix}_{i}";
            if (!set.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{prefix}_{Guid.NewGuid():N}";
    }

    private static string JoinList(IReadOnlyList<string>? items) =>
        items is null || items.Count == 0 ? string.Empty : string.Join(", ", items);

    private static string[] ParseList(string text) =>
        text.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    // ---------------------------------------------------------------------
    // 1) Mission Sheet
    // ---------------------------------------------------------------------

    private void BuildStoryMissionPage(VBoxContainer root)
    {
        var doc = _session!.Document;
        if (doc.Story is null)
        {
            root.AddChild(Hint("No v3 mission story yet. Create one to unlock briefing, cast, scaling and outcomes."));
            var create = GridButton("CREATE MISSION STORY", () =>
            {
                var story = EnsureStory();
                _session.SetMissionStory(story);
                NotifyDocument(MapEditorChangeKind.Story);
            }, height: 28);
            root.AddChild(create);
            return;
        }

        var story = doc.Story;
        root.AddChild(Section("MISSION SHEET"));
        AddLineRow(root, "Mission ID", story.MissionId, value =>
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                CommitStory(s => s with { MissionId = value.Trim() });
            }
        });
        AddLineRow(root, "Title", story.Title, value => CommitStory(s => s with { Title = value.Trim() }));
        AddLineRow(root, "Group", story.CampaignGroup, value => CommitStory(s => s with { CampaignGroup = value.Trim() }));
        AddLineRow(root, "Act", story.Act, value => CommitStory(s => s with { Act = value.Trim() }));
        root.AddChild(LabeledRow("Order", MakeSpin(0, 999, 1, story.Order, value => CommitStory(s => s with { Order = (int)value }))));
        root.AddChild(LabeledRow("Par Ticks", MakeSpin(0, 200000, 50, story.ParTicks ?? 1200, value =>
            CommitStory(s => s with
            {
                ParTicks = (int)value,
                Mastery = (s.Mastery ?? new StoryMasteryDefinition((int)value)) with { ParTicks = (int)value }
            }))));
        AddLineRow(root, "Hinge Event", story.HingeEventId ?? string.Empty, value =>
            CommitStory(s => s with { HingeEventId = NullIfEmpty(value) }), "hinge_event_id");
        AddLineRow(root, "Subtitle", story.Subtitle ?? string.Empty, value => CommitStory(s => s with { Subtitle = NullIfEmpty(value) }));
        AddLineRow(root, "Level Kind", story.LevelKind ?? string.Empty, value => CommitStory(s => s with { LevelKind = NullIfEmpty(value) }));

        root.AddChild(Section("BRIEFING & RECAP"));
        root.AddChild(MakeLineEdit(story.Briefing, value => CommitStory(s => s with { Briefing = value }), "Briefing"));
        root.AddChild(MakeLineEdit(story.StoryRecap ?? string.Empty, value => CommitStory(s => s with { StoryRecap = NullIfEmpty(value) }), "Recap"));

        root.AddChild(Section("FACTIONS & AI"));
        var races = RacePickerItems(false);
        var raceItems = new[] { "(none)" }.Concat(races).ToArray();
        AddOptionRow(root, "Race", raceItems, IndexOrZero(story.Race, raceItems, 1), index =>
        {
            if (index <= 0)
            {
                return;
            }

            CommitStory(s => s with { Race = raceItems[index] });
        });
        AddOptionRow(root, "Enemy", raceItems, IndexOrZero(story.EnemyRace, raceItems, 1), index =>
        {
            if (index <= 0)
            {
                return;
            }

            CommitStory(s => s with { EnemyRace = raceItems[index] });
        });
        var optionalRaces = RacePickerItems(true);
        AddOptionRow(root, "Ally", optionalRaces, IndexOrZero(story.AllyRace, optionalRaces), index =>
            CommitStory(s => s with { AllyRace = ValueOrNull(optionalRaces, index) }));
        AddOptionRow(root, "Enemy 2", optionalRaces, IndexOrZero(story.EnemyRace2, optionalRaces), index =>
            CommitStory(s => s with { EnemyRace2 = ValueOrNull(optionalRaces, index) }));
        AddLineRow(root, "Allied AI", JoinList(story.AlliedAi), value =>
            CommitStory(s => s with { AlliedAi = ParseList(value).Length == 0 ? null : ParseList(value) }), "e.g. ally, slot:2");
        var aiDifficulties = new[] { "easy", "normal", "hard" };
        AddOptionRow(root, "AI Diff", aiDifficulties, IndexOrZero(story.AiDifficulty, aiDifficulties), index =>
            CommitStory(s => s with { AiDifficulty = aiDifficulties[index] }));
        root.AddChild(LabeledRow("AI Count", MakeSpin(1, 8, 1, story.EnemyAiCount, value =>
            CommitStory(s => s with { EnemyAiCount = (int)value }))));
        root.AddChild(MakeCheck("Allow Race Choice", story.AllowRaceChoice, value =>
            CommitStory(s => s with { AllowRaceChoice = value })));
        root.AddChild(MakeCheck("Fail on HQ Loss", story.FailOnHeadquartersLoss, value =>
            CommitStory(s => s with { FailOnHeadquartersLoss = value })));

        root.AddChild(Section("4-TIER DIFFICULTY SCALING"));
        var scaling = story.DifficultyScaling ?? new CampaignDifficultyScaling();
        BuildTierScalingCard(root, "STORY", CampaignDifficulty.Story, scaling.Story);
        BuildTierScalingCard(root, "STANDARD", CampaignDifficulty.Standard, scaling.Standard);
        BuildTierScalingCard(root, "VETERAN", CampaignDifficulty.Veteran, scaling.Veteran);
        BuildTierScalingCard(root, "MASTER", CampaignDifficulty.Master, scaling.Master);

        root.AddChild(Section("STARTING RESOURCES & FORCES"));
        var resources = story.StartingResources ?? new StoryStartingResources();
        root.AddChild(LabeledRow("Loam", MakeSpin(0, 50000, 50, resources.Loam, value =>
            CommitStory(s => s with
            {
                StartingResources = (s.StartingResources ?? new StoryStartingResources()) with { Loam = (int)value }
            }))));
        root.AddChild(LabeledRow("Lumen", MakeSpin(0, 50000, 50, resources.Lumen, value =>
            CommitStory(s => s with
            {
                StartingResources = (s.StartingResources ?? new StoryStartingResources()) with { Lumen = (int)value }
            }))));
        root.AddChild(LabeledRow("Ally Loam", MakeSpin(0, 50000, 50, resources.AllyLoam ?? 0, value =>
            CommitStory(s => s with
            {
                StartingResources = (s.StartingResources ?? new StoryStartingResources()) with { AllyLoam = value > 0 ? (int)value : null }
            }))));
        root.AddChild(LabeledRow("Ally Lumen", MakeSpin(0, 50000, 50, resources.AllyLumen ?? 0, value =>
            CommitStory(s => s with
            {
                StartingResources = (s.StartingResources ?? new StoryStartingResources()) with { AllyLumen = value > 0 ? (int)value : null }
            }))));
        var forces = story.StartingForces ?? new StoryStartingForces();
        AddLineRow(root, "Player", JoinList(forces.Player), value =>
            CommitStory(s => s with
            {
                StartingForces = (s.StartingForces ?? new StoryStartingForces()) with { Player = ParseList(value).Length == 0 ? null : ParseList(value) }
            }));
        AddLineRow(root, "Enemy", JoinList(forces.Enemy), value =>
            CommitStory(s => s with
            {
                StartingForces = (s.StartingForces ?? new StoryStartingForces()) with { Enemy = ParseList(value).Length == 0 ? null : ParseList(value) }
            }));
        AddLineRow(root, "Ally", JoinList(forces.Ally), value =>
            CommitStory(s => s with
            {
                StartingForces = (s.StartingForces ?? new StoryStartingForces()) with { Ally = ParseList(value).Length == 0 ? null : ParseList(value) }
            }));
        AddLineRow(root, "Enemy2", JoinList(forces.Enemy2), value =>
            CommitStory(s => s with
            {
                StartingForces = (s.StartingForces ?? new StoryStartingForces()) with { Enemy2 = ParseList(value).Length == 0 ? null : ParseList(value) }
            }));

        root.AddChild(Section("MASTERY"));
        var mastery = story.Mastery ?? new StoryMasteryDefinition(story.ParTicks ?? 1200);
        root.AddChild(LabeledRow("Par Ticks", MakeSpin(0, 200000, 50, mastery.ParTicks, value =>
            CommitStory(s => s with
            {
                Mastery = (s.Mastery ?? new StoryMasteryDefinition((int)value)) with { ParTicks = (int)value },
                ParTicks = (int)value
            }))));
        var objectiveItems = ObjectivePickerItems();
        AddOptionRow(root, "Unbroken", objectiveItems, IndexOrZero(mastery.UnbrokenObjectiveId, objectiveItems), index =>
            CommitStory(s => s with
            {
                Mastery = (s.Mastery ?? new StoryMasteryDefinition(s.ParTicks ?? 1200)) with
                {
                    UnbrokenObjectiveId = ValueOrNull(objectiveItems, index)
                }
            }));
        root.AddChild(MakeCheck("Ideal requires all bonus", mastery.IdealRequiresAllBonus, value =>
            CommitStory(s => s with
            {
                Mastery = (s.Mastery ?? new StoryMasteryDefinition(s.ParTicks ?? 1200)) with { IdealRequiresAllBonus = value }
            })));

        BuildStoryOutcomesEditor(root, story);
        BuildStoryCastEditor(root, story);
    }

    private void BuildTierScalingCard(
        VBoxContainer root,
        string label,
        CampaignDifficulty difficulty,
        CampaignDifficultyTierScaling? tier)
    {
        var value = tier ?? new CampaignDifficultyTierScaling();
        var card = CardPanel();
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 2);
        card.AddChild(box);
        box.AddChild(HearthlineUi.Label(_palette, _fonts, label, 10, _palette.GoldBright, mono: true));
        void Commit(Func<CampaignDifficultyTierScaling, CampaignDifficultyTierScaling> update)
        {
            CommitStory(story =>
            {
                var current = story.DifficultyScaling ?? new CampaignDifficultyScaling();
                var next = update(current.ForDifficulty(difficulty) ?? new CampaignDifficultyTierScaling());
                var scaling = difficulty switch
                {
                    CampaignDifficulty.Story => current with { Story = next },
                    CampaignDifficulty.Veteran => current with { Veteran = next },
                    CampaignDifficulty.Master => current with { Master = next },
                    _ => current with { Standard = next }
                };
                return story with { DifficultyScaling = scaling };
            });
        }

        box.AddChild(LabeledRow("Wave", MakeSpin(0.1, 5, 0.05, value.WaveIntervalMultiplier, v => Commit(t => t with { WaveIntervalMultiplier = (float)v }))));
        box.AddChild(LabeledRow("E-HP", MakeSpin(0.1, 5, 0.05, value.EnemyHpMultiplier, v => Commit(t => t with { EnemyHpMultiplier = (float)v }))));
        box.AddChild(LabeledRow("E-DMG", MakeSpin(0.1, 5, 0.05, value.EnemyDamageMultiplier, v => Commit(t => t with { EnemyDamageMultiplier = (float)v }))));
        box.AddChild(LabeledRow("Bonus", MakeSpin(0.1, 5, 0.05, value.BonusTimerMultiplier, v => Commit(t => t with { BonusTimerMultiplier = (float)v }))));
        box.AddChild(LabeledRow("Hero", MakeSpin(0.1, 5, 0.05, value.HeroDurabilityMultiplier, v => Commit(t => t with { HeroDurabilityMultiplier = (float)v }))));
        root.AddChild(card);
    }

    private void BuildStoryOutcomesEditor(VBoxContainer root, StoryMissionDefinition story)
    {
        root.AddChild(Section("OUTCOMES & LEDGER FLAGS"));
        var outcomes = story.OutcomeList.ToList();
        for (var i = 0; i < outcomes.Count; i++)
        {
            var index = i;
            var outcome = outcomes[i];
            var card = CardPanel();
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 2);
            card.AddChild(box);
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 4);
            head.AddChild(HearthlineUi.Label(_palette, _fonts, outcome.Id, 10, _palette.GoldBright, mono: true, wrap: false));
            var remove = MakeButton("×", () =>
            {
                CommitStory(s =>
                {
                    var list = s.OutcomeList.ToList();
                    if (index >= 0 && index < list.Count)
                    {
                        list.RemoveAt(index);
                    }

                    return s with { Outcomes = list };
                });
            }, danger: true, fontSize: 11);
            remove.CustomMinimumSize = new Vector2(24, 22);
            head.AddChild(remove);
            box.AddChild(head);
            void CommitOutcome(Func<StoryOutcomeDefinition, StoryOutcomeDefinition> update)
            {
                CommitStory(s =>
                {
                    var list = s.OutcomeList.ToList();
                    if (index >= 0 && index < list.Count)
                    {
                        list[index] = update(list[index]);
                    }

                    return s with { Outcomes = list };
                });
            }

            box.AddChild(MakeLineEdit(outcome.Name, v => CommitOutcome(o => o with { Name = v }), "name"));
            box.AddChild(MakeLineEdit(outcome.Description, v => CommitOutcome(o => o with { Description = v }), "description"));
            box.AddChild(MakeLineEdit(outcome.NextMissionId ?? string.Empty, v => CommitOutcome(o => o with { NextMissionId = NullIfEmpty(v) }), "nextMissionId"));
            box.AddChild(MakeLineEdit(JoinList(outcome.RequiresObjectiveIds), v => CommitOutcome(o => o with { RequiresObjectiveIds = ParseList(v) }), "requires objectives (comma)"));
            box.AddChild(MakeLineEdit(
                outcome.GrantLedgerFlags is null
                    ? string.Empty
                    : string.Join(",", outcome.GrantLedgerFlags.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value}")),
                v => CommitOutcome(o => o with { GrantLedgerFlags = ParseIntMap(v).Count == 0 ? null : ParseIntMap(v) }),
                "grantLedgerFlags: flag=value"));
            root.AddChild(card);
        }

        root.AddChild(GridButton("+ ADD OUTCOME", () =>
        {
            CommitStory(s =>
            {
                var list = s.OutcomeList.ToList();
                var id = UniqueId("outcome", list.Select(item => item.Id));
                list.Add(new StoryOutcomeDefinition(id, id, string.Empty, Array.Empty<string>()));
                return s with { Outcomes = list };
            });
        }, height: 24));
    }

    private void BuildStoryCastEditor(VBoxContainer root, StoryMissionDefinition story)
    {
        root.AddChild(Section("CAST (13 PORTRAITS + 80 FLIPBOOK SPEAKERS)"));
        var flipbooks = FlipbookIds();
        var flipbookItems = FlipbookPickerItems(flipbooks);
        var portraitItems = PortraitPickerItems();
        var cast = story.CastList.ToList();
        for (var i = 0; i < cast.Count; i++)
        {
            var index = i;
            var member = cast[i];
            var card = CardPanel();
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 2);
            card.AddChild(box);
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 4);
            head.AddChild(HearthlineUi.Label(_palette, _fonts, member.Id, 10, _palette.GoldBright, mono: true));
            var remove = MakeButton("×", () =>
            {
                CommitStory(s =>
                {
                    var list = s.CastList.ToList();
                    if (index >= 0 && index < list.Count)
                    {
                        list.RemoveAt(index);
                    }

                    return s with { Cast = list };
                });
            }, danger: true, fontSize: 11);
            remove.CustomMinimumSize = new Vector2(24, 22);
            head.AddChild(remove);
            box.AddChild(head);
            void CommitCast(Func<CampaignStoryCastMember, CampaignStoryCastMember> update)
            {
                CommitStory(s =>
                {
                    var list = s.CastList.ToList();
                    if (index >= 0 && index < list.Count)
                    {
                        list[index] = update(list[index]);
                    }

                    return s with { Cast = list };
                });
            }

            box.AddChild(MakeLineEdit(member.DisplayName, v => CommitCast(c => c with { DisplayName = v }), "displayName"));
            box.AddChild(MakeLineEdit(member.Role ?? string.Empty, v => CommitCast(c => c with { Role = NullIfEmpty(v) }), "role"));
            var portraitItemsForMember = WithNone(new[] { "(custom)" }.Concat(CanonicalPortraitIds.Concat(RaceFallbackPortraits)).ToArray());
            AddOptionRow(box, "Portrait", portraitItemsForMember, IndexOrZero(member.PortraitId, portraitItemsForMember), sel =>
            {
                var value = sel == 1 ? string.Empty : ValueOrNull(portraitItemsForMember, sel);
                CommitCast(c => c with { PortraitId = string.IsNullOrWhiteSpace(value) ? null : value });
            });
            box.AddChild(MakeLineEdit(member.PortraitId ?? string.Empty, v => CommitCast(c => c with { PortraitId = NullIfEmpty(v) }), "portraitId / custom"));
            AddOptionRow(box, "Flipbook", flipbookItems, IndexOrZero(member.FlipbookId, flipbookItems), sel =>
                CommitCast(c => c with { FlipbookId = sel <= 0 ? null : flipbookItems[sel] }));
            box.AddChild(MakeLineEdit(member.FlipbookId ?? string.Empty, v => CommitCast(c => c with { FlipbookId = NullIfEmpty(v) }), "flipbookId"));
            root.AddChild(card);
        }

        root.AddChild(GridButton("+ ADD CAST SPEAKER", () =>
        {
            CommitStory(s =>
            {
                var list = s.CastList.ToList();
                var id = UniqueId("speaker", list.Select(item => item.Id));
                list.Add(new CampaignStoryCastMember(
                    id,
                    id,
                    CanonicalPortraitIds[0],
                    flipbooks.FirstOrDefault(),
                    "Speaker",
                    null));
                return s with { Cast = list };
            });
        }, height: 24));
        root.AddChild(Hint($"{CanonicalPortraitIds.Length} canonical character portraits · {flipbooks.Length} animated flipbook speakers available."));
    }

    // ---------------------------------------------------------------------
    // 2) Objectives (13 kinds)
    // ---------------------------------------------------------------------

    private void BuildStoryObjectivesPage(VBoxContainer root)
    {
        var doc = _session!.Document;
        root.AddChild(Section("OBJECTIVES (13 KINDS)"));
        root.AddChild(GridButton("+ NEW OBJECTIVE", () =>
        {
            var id = UniqueId("objective", doc.Objectives.Select(objective => objective.Id));
            var objective = new StoryObjectiveDefinition(
                id,
                "New objective",
                StoryObjectiveKind.DestroyEnemyHeadquarters,
                Primary: !doc.Objectives.Any(existing => existing.Primary));
            _session.UpsertObjective(objective);
            _storySelection = new StorySelection(StorySelectionKind.Objective, id);
            NotifyDocument(MapEditorChangeKind.Objectives | MapEditorChangeKind.Story);
        }, height: 24));

        if (doc.Objectives.Count == 0)
        {
            root.AddChild(Hint("No objectives yet. Every story mission needs at least one primary objective."));
            return;
        }

        foreach (var objective in doc.Objectives)
        {
            var captured = objective;
            var title = $"{(objective.Primary ? "★" : "◇")} {objective.Id}";
            var selected = _storySelection.Kind == StorySelectionKind.Objective && _storySelection.Key == objective.Id;
            var button = MakeButton($"{title}\n{ObjectiveKindNames[(int)objective.Kind]} — {objective.Description}", () =>
            {
                _storySelection = new StorySelection(StorySelectionKind.Objective, captured.Id);
                RefreshLeftDock();
                RefreshRightDock();
                OnStateChanged?.Invoke();
            }, selected: selected, fontSize: 9);
            button.CustomMinimumSize = new Vector2(0, 34);
            button.Alignment = HorizontalAlignment.Left;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            root.AddChild(button);
        }
    }

    // ---------------------------------------------------------------------
    // 3) Roster & Doctrines
    // ---------------------------------------------------------------------

    private string StorySlotRace(int slot, MapDocument doc) =>
        doc.PlayerSlots.FirstOrDefault(existing => existing.Slot == slot)?.DefaultRace
        ?? doc.Story?.Race
        ?? "earthans";

    private ScenarioRosterRestriction BuildRosterPreset(string raceId, string preset)
    {
        if (_catalog is null || !_catalog.Races.TryGetValue(raceId, out var race))
        {
            return new ScenarioRosterRestriction();
        }

        var units = race.UnitIds.ToArray();
        var buildings = race.BuildingIds.ToArray();
        var upgrades = _catalog.Upgrades.Values.Where(upgrade => upgrade.RaceId == raceId).Select(upgrade => upgrade.Id).OrderBy(id => id).ToArray();
        var addons = _catalog.Addons.Values.Where(addon => addon.RaceId == raceId).Select(addon => addon.Id).OrderBy(id => id).ToArray();
        return preset switch
        {
            "act0" => new ScenarioRosterRestriction(
                Units: new[] { race.WorkerUnitId }.Concat(units.Where(id => id != race.WorkerUnitId).Take(1)).ToArray(),
                Buildings: Array.Empty<string>(),
                Upgrades: Array.Empty<string>(),
                Addons: Array.Empty<string>()),
            "act1" => new ScenarioRosterRestriction(
                Units: units.Take(Math.Min(4, units.Length)).ToArray(),
                Buildings: buildings.Take(Math.Min(3, buildings.Length)).ToArray(),
                Upgrades: upgrades.Take(Math.Min(2, upgrades.Length)).ToArray(),
                Addons: addons.Take(Math.Min(1, addons.Length)).ToArray()),
            "act2" => new ScenarioRosterRestriction(
                Units: units.Take(Math.Min(7, units.Length)).ToArray(),
                Buildings: buildings.ToArray(),
                Upgrades: upgrades.Take(Math.Min(upgrades.Length, Math.Max(1, upgrades.Length / 2))).ToArray(),
                Addons: addons.ToArray()),
            _ => new ScenarioRosterRestriction(units, buildings, upgrades, addons)
        };
    }

    private void BuildStoryRosterPage(VBoxContainer root)
    {
        var doc = _session!.Document;
        var slot = _storyRosterSlot;
        var slotDef = doc.PlayerSlots.FirstOrDefault(existing => existing.Slot == slot);
        var roster = slotDef?.Roster;
        var raceId = StorySlotRace(slot, doc);
        root.AddChild(Section("ROSTER ALLOWLIST"));
        root.AddChild(LabeledRow("Slot", MakeSpin(0, 8, 1, slot, value =>
        {
            _storyRosterSlot = Math.Clamp((int)value, 0, 8);
            RefreshLeftDock();
            RefreshRightDock();
        })));
        root.AddChild(Hint($"Slot {slot} · race {raceId} · {(roster is null ? "Unrestricted" : "Restricted")}"));
        root.AddChild(MakeCheck("Unrestricted", roster is null, value =>
        {
            if (value)
            {
                _session.SetPlayerRoster(slot, null);
            }
            else
            {
                var race = StorySlotRace(slot, doc);
                _session.SetPlayerRoster(slot, BuildRosterPreset(race, "act1"));
            }

            NotifyDocument(MapEditorChangeKind.Roster | MapEditorChangeKind.Players);
        }));

        var presetGrid = ButtonGrid(2);
        foreach (var (preset, label) in new[]
                 {
                     ("act0", "Act 0 Squad"),
                     ("act1", "Act I Base"),
                     ("act2", "Act II Tech"),
                     ("full", "Full Roster")
                 })
        {
            var captured = preset;
            presetGrid.AddChild(GridButton(label, () =>
            {
                var race = StorySlotRace(slot, doc);
                _session.SetPlayerRoster(slot, BuildRosterPreset(race, captured));
                NotifyDocument(MapEditorChangeKind.Roster | MapEditorChangeKind.Players);
            }, height: 23));
        }

        root.AddChild(presetGrid);

        // Race filter + per-slot allowlist checklist.
        var filterItems = new[] { "All Races" }.Concat(RaceNames).ToArray();
        root.AddChild(MakeOption(filterItems, _storyRosterRaceFilter, index =>
        {
            _storyRosterRaceFilter = Math.Clamp(index, 0, 4);
            RefreshLeftDock();
        }));

        if (roster is null)
        {
            root.AddChild(Hint("Roster is unrestricted. Turn off Unrestricted to author a per-slot allowlist."));
        }
        else if (_catalog is not null)
        {
            void Toggle(string category, string id, bool enabled)
            {
                var current = _session.GetPlayerRoster(slot) ?? new ScenarioRosterRestriction();
                var unitsList = (current.Units ?? Array.Empty<string>()).ToList();
                var buildingsList = (current.Buildings ?? Array.Empty<string>()).ToList();
                var upgradesList = (current.Upgrades ?? Array.Empty<string>()).ToList();
                var addonsList = (current.Addons ?? Array.Empty<string>()).ToList();
                var list = category switch
                {
                    "units" => unitsList,
                    "buildings" => buildingsList,
                    "upgrades" => upgradesList,
                    _ => addonsList
                };
                if (enabled && !list.Contains(id, StringComparer.Ordinal))
                {
                    list.Add(id);
                }
                else if (!enabled)
                {
                    list.RemoveAll(existing => string.Equals(existing, id, StringComparison.Ordinal));
                }

                var next = new ScenarioRosterRestriction(unitsList, buildingsList, upgradesList, addonsList);
                _session.SetPlayerRoster(slot, next);
                NotifyDocument(MapEditorChangeKind.Roster | MapEditorChangeKind.Players);
            }

            var filterRace = _storyRosterRaceFilter <= 0 ? null : RaceIds[_storyRosterRaceFilter - 1];
            foreach (var (category, label, ids, allowed) in new (string, string, IEnumerable<string>, Func<string, bool>)[]
                     {
                         ("units", "UNITS", _catalog.Units.Values.Where(u => filterRace is null || u.RaceId == filterRace).Select(u => u.Id).OrderBy(id => id),
                             id => (roster.Units ?? Array.Empty<string>()).Contains(id, StringComparer.Ordinal)),
                         ("buildings", "BUILDINGS", _catalog.Buildings.Values.Where(b => filterRace is null || b.RaceId == filterRace).Select(b => b.Id).OrderBy(id => id),
                             id => (roster.Buildings ?? Array.Empty<string>()).Contains(id, StringComparer.Ordinal)),
                         ("upgrades", "UPGRADES", _catalog.Upgrades.Values.Where(u => filterRace is null || u.RaceId == filterRace).Select(u => u.Id).OrderBy(id => id),
                             id => (roster.Upgrades ?? Array.Empty<string>()).Contains(id, StringComparer.Ordinal)),
                         ("addons", "ADDONS", _catalog.Addons.Values.Where(a => filterRace is null || a.RaceId == filterRace).Select(a => a.Id).OrderBy(id => id),
                             id => (roster.Addons ?? Array.Empty<string>()).Contains(id, StringComparer.Ordinal))
                     })
            {
                root.AddChild(Section($"{label} ({ids.Count()})"));
                foreach (var id in ids)
                {
                    var capturedId = id;
                    var capturedCategory = category;
                    root.AddChild(MakeCheck(id, allowed(id), value => Toggle(capturedCategory, capturedId, value)));
                }
            }

            // Missing producer-chain warnings.
            var allowedUnits = roster.Units ?? Array.Empty<string>();
            var allowedUpgrades = (roster.Upgrades ?? Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
            var missing = new List<string>();
            foreach (var unitId in allowedUnits)
            {
                if (_catalog.Units.TryGetValue(unitId, out var unit) &&
                    !string.IsNullOrWhiteSpace(unit.RequiresUpgradeId) &&
                    !allowedUpgrades.Contains(unit.RequiresUpgradeId!))
                {
                    missing.Add($"{unitId} needs {unit.RequiresUpgradeId}");
                }
            }

            if (missing.Count > 0)
            {
                root.AddChild(Hint($"WARNING producer chain: {string.Join("; ", missing.Take(4))}"));
            }
        }

        // Pre-placed Hero/Boss list.
        root.AddChild(Section("PRE-PLACED HERO / BOSS INSPECTOR"));
        if (doc.PreplacedUnits.Count == 0)
        {
            root.AddChild(Hint("No pre-placed units yet. Place units in the Entities tab."));
        }
        else
        {
            foreach (var unit in doc.PreplacedUnits)
            {
                var captured = unit;
                var selected = _storySelection.Kind == StorySelectionKind.PreplacedUnit && _storySelection.Key == unit.Id;
                root.AddChild(GridButton(
                    $"{(unit.StoryRole is StoryUnitRole.Hero ? "★" : unit.StoryRole is StoryUnitRole.Boss ? "☠" : "•")} {unit.Id} — {unit.UnitTypeId}",
                    () =>
                    {
                        _storySelection = new StorySelection(StorySelectionKind.PreplacedUnit, captured.Id);
                        RefreshLeftDock();
                        RefreshRightDock();
                        OnStateChanged?.Invoke();
                    },
                    selected,
                    24));
            }
        }

        // Custom campaign Register Doctrines.
        root.AddChild(Section("CUSTOM REGISTER DOCTRINES"));
        var manifest = _session.CampaignManifest;
        var doctrines = manifest?.Doctrines ?? Array.Empty<CampaignDoctrineDefinition>();
        foreach (var doctrine in doctrines)
        {
            var captured = doctrine;
            var selected = _storySelection.Kind == StorySelectionKind.Doctrine && _storySelection.Key == doctrine.Id;
            root.AddChild(GridButton($"{doctrine.Name} [{doctrine.Id}] T{doctrine.Tier}", () =>
            {
                _storySelection = new StorySelection(StorySelectionKind.Doctrine, captured.Id);
                RefreshLeftDock();
                RefreshRightDock();
                OnStateChanged?.Invoke();
            }, selected, 24));
        }

        root.AddChild(GridButton("+ NEW DOCTRINE", () =>
        {
            var existing = _session.CampaignManifest?.Doctrines ?? Array.Empty<CampaignDoctrineDefinition>();
            var id = UniqueId("doctrine", existing.Select(item => item.Id));
            var doctrine = new CampaignDoctrineDefinition(
                id,
                "earthans",
                1,
                "New Doctrine",
                "Campaign-only Register Doctrine.",
                new[]
                {
                    new CampaignDoctrineOption($"{id}_a", "Option A", "First stance.", new Dictionary<string, float>()),
                    new CampaignDoctrineOption($"{id}_b", "Option B", "Second stance.", new Dictionary<string, float>())
                });
            _session.UpsertCampaignDoctrine(doctrine);
            _storySelection = new StorySelection(StorySelectionKind.Doctrine, id);
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }, height: 24));
    }

    // ---------------------------------------------------------------------
    // 4) Story Beats & Barks
    // ---------------------------------------------------------------------

    private void BuildStoryBeatsPage(VBoxContainer root)
    {
        var doc = _session!.Document;
        var tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 4);
        tabRow.AddChild(GridButton("SEQUENCES", () =>
        {
            _storyBeatsBarksTab = false;
            RefreshLeftDock();
        }, !_storyBeatsBarksTab, 24));
        tabRow.AddChild(GridButton("REACTIVE BARKS", () =>
        {
            _storyBeatsBarksTab = true;
            RefreshLeftDock();
        }, _storyBeatsBarksTab, 24));
        root.AddChild(tabRow);

        if (!_storyBeatsBarksTab)
        {
            BuildSequencesList(root, doc);
        }
        else
        {
            BuildBarksList(root, doc);
        }
    }

    private void BuildSequencesList(VBoxContainer root, MapDocument doc)
    {
        root.AddChild(Section("STORY SEQUENCES"));
        root.AddChild(GridButton("+ NEW SEQUENCE", () =>
        {
            var id = UniqueId("seq", doc.StorySequences.Select(sequence => sequence.Id));
            var sequence = new StorySequenceDefinition(
                id,
                "New Sequence",
                Skippable: true,
                LockInput: false,
                HoldSimulation: false,
                PauseAi: false,
                Steps: Array.Empty<StorySequenceStepDefinition>());
            _session!.UpsertStorySequence(sequence);
            _storySelection = new StorySelection(StorySelectionKind.Sequence, id);
            NotifyDocument(MapEditorChangeKind.Sequences | MapEditorChangeKind.Story);
        }, height: 24));

        if (doc.StorySequences.Count == 0)
        {
            root.AddChild(Hint("No sequences yet. Create one for scripted dialogue, choices, camera and choreography."));
            return;
        }

        foreach (var sequence in doc.StorySequences)
        {
            var captured = sequence;
            var selected = _storySelection.Key == sequence.Id &&
                           _storySelection.Kind is StorySelectionKind.Sequence or StorySelectionKind.SequenceStep;
            root.AddChild(GridButton(
                $"{sequence.Name} [{sequence.Id}] · {sequence.StepList.Count} steps",
                () =>
                {
                    _storySelection = new StorySelection(StorySelectionKind.Sequence, captured.Id);
                    RefreshLeftDock();
                    RefreshRightDock();
                    OnStateChanged?.Invoke();
                },
                selected,
                24));
        }

        var current = doc.StorySequences.FirstOrDefault(sequence =>
                          _storySelection.Key == sequence.Id &&
                          _storySelection.Kind is StorySelectionKind.Sequence or StorySelectionKind.SequenceStep)
                      ?? doc.StorySequences.FirstOrDefault();
        if (current is null)
        {
            return;
        }

        root.AddChild(Section($"STEPS — {current.Id}"));
        var addRow = new HBoxContainer();
        addRow.AddThemeConstantOverride("separation", 4);
        addRow.AddChild(MakeOption(StepKindNames, _storyNewStepKindIndex, index => _storyNewStepKindIndex = Math.Clamp(index, 0, StepKindNames.Length - 1)));
        addRow.AddChild(GridButton("+ STEP", () =>
        {
            AddEmptyStep(current.Id, StepKinds[Math.Clamp(_storyNewStepKindIndex, 0, StepKinds.Length - 1)]);
        }, height: 24));
        root.AddChild(addRow);

        for (var i = 0; i < current.StepList.Count; i++)
        {
            var index = i;
            var step = current.StepList[i];
            var selectedStep = _storySelection.Kind == StorySelectionKind.SequenceStep &&
                               _storySelection.Key == current.Id &&
                               _storySelection.Index == index;
            var label = $"{i + 1}. @{step.AtTick} {step.Kind}";
            var button = MakeButton(label, () =>
            {
                _storySelection = new StorySelection(StorySelectionKind.SequenceStep, current.Id, index);
                RefreshLeftDock();
                RefreshRightDock();
                OnStateChanged?.Invoke();
            }, selected: selectedStep, fontSize: 9);
            button.CustomMinimumSize = new Vector2(0, 24);
            button.Alignment = HorizontalAlignment.Left;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            root.AddChild(button);
        }

        root.AddChild(GridButton("PREVIEW / PLAY SEQUENCE", () =>
        {
            OnPlaySequenceRequested?.Invoke(current.Id);
        }, height: 24));
    }

    private void AddEmptyStep(string sequenceId, StorySequenceStepKind kind)
    {
        if (_session is null)
        {
            return;
        }

        var sequence = _session.Document.StorySequences.FirstOrDefault(candidate => candidate.Id == sequenceId);
        if (sequence is null)
        {
            return;
        }

        var steps = sequence.StepList.ToList();
        var atTick = steps.Count == 0 ? 0 : steps.Max(step => step.AtTick + Math.Max(step.DurationTicks, 20));
        var step = kind switch
        {
            StorySequenceStepKind.Dialogue => new StorySequenceStepDefinition(
                kind,
                atTick,
                Speaker: "Narrator",
                Text: "New dialogue line.",
                PortraitOrFlipbookId: CanonicalPortraitIds[3],
                DurationTicks: 80),
            StorySequenceStepKind.CameraShot => new StorySequenceStepDefinition(
                kind,
                atTick,
                ShotId: _session.Document.CameraShots.FirstOrDefault()?.Id ?? string.Empty),
            StorySequenceStepKind.Choice => new StorySequenceStepDefinition(
                kind,
                atTick,
                Text: "Choose an approach:",
                Options: new[]
                {
                    new StoryChoiceOption("option_a", "Option A"),
                    new StoryChoiceOption("option_b", "Option B")
                }),
            StorySequenceStepKind.UnitFace => new StorySequenceStepDefinition(
                kind,
                atTick,
                TargetTag: _session.Document.PreplacedUnits.FirstOrDefault()?.Tag ?? "hero",
                LookAtAreaId: _session.Document.Areas.FirstOrDefault()?.Id),
            StorySequenceStepKind.UnitAnimate => new StorySequenceStepDefinition(
                kind,
                atTick,
                TargetTag: _session.Document.PreplacedUnits.FirstOrDefault()?.Tag ?? "hero",
                Clip: StoryAnimationClip.Idle),
            StorySequenceStepKind.UnitMovePath => new StorySequenceStepDefinition(
                kind,
                atTick,
                TargetTag: _session.Document.PreplacedUnits.FirstOrDefault()?.Tag ?? "hero",
                Path: new[] { new Vec2(5f, 5f) }),
            StorySequenceStepKind.ObjectiveAdd or StorySequenceStepKind.ObjectiveComplete or StorySequenceStepKind.ObjectiveFail =>
                new StorySequenceStepDefinition(kind, atTick, ObjectiveId: _session.Document.Objectives.FirstOrDefault()?.Id ?? string.Empty),
            StorySequenceStepKind.SetVariable => new StorySequenceStepDefinition(kind, atTick, VariableName: "story_counter", Op: "set", Value: 1),
            StorySequenceStepKind.SetCampaignFlag => new StorySequenceStepDefinition(kind, atTick, FlagName: "ledger_flag", Value: 1),
            StorySequenceStepKind.ModifyTerrain => new StorySequenceStepDefinition(
                kind,
                atTick,
                AreaId: _session.Document.Areas.FirstOrDefault()?.Id ?? string.Empty,
                TerrainKind: TerrainKind.Land,
                StrandedPolicy: StrandedUnitPolicy.Rescue),
            StorySequenceStepKind.SetQuietZone => new StorySequenceStepDefinition(
                kind,
                atTick,
                QuietZoneId: _session.Document.QuietZones.FirstOrDefault()?.Id ?? string.Empty,
                Action: "enable"),
            _ => new StorySequenceStepDefinition(kind, atTick)
        };
        steps.Add(step);
        _session.UpsertStorySequence(sequence with { Steps = steps });
        _storySelection = new StorySelection(StorySelectionKind.SequenceStep, sequenceId, steps.Count - 1);
        NotifyDocument(MapEditorChangeKind.Sequences | MapEditorChangeKind.Story);
    }

    private void BuildBarksList(VBoxContainer root, MapDocument doc)
    {
        root.AddChild(Section("REACTIVE FIELD BARKS"));
        root.AddChild(GridButton("+ NEW BARK", () =>
        {
            var id = UniqueId("bark", doc.StoryBarks.Select(bark => bark.Id));
            var bark = new StoryBarkDefinition(
                id,
                StoryBarkEventKind.FirstUnitTrained,
                "General Han Rui",
                "Field report: new unit ready.",
                PortraitOrFlipbookId: "general_han_rui");
            _session!.UpsertStoryBark(bark);
            _storySelection = new StorySelection(StorySelectionKind.Bark, id);
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        }, height: 24));

        if (doc.StoryBarks.Count == 0)
        {
            root.AddChild(Hint("No reactive barks yet. Barks are non-blocking field radio lines bound to gameplay events."));
            return;
        }

        foreach (var bark in doc.StoryBarks)
        {
            var captured = bark;
            var selected = _storySelection.Kind == StorySelectionKind.Bark && _storySelection.Key == bark.Id;
            var button = MakeButton(
                $"{bark.Id} · {bark.EventKind}\n{bark.Speaker}: {bark.Text}",
                () =>
                {
                    _storySelection = new StorySelection(StorySelectionKind.Bark, captured.Id);
                    RefreshLeftDock();
                    RefreshRightDock();
                    OnStateChanged?.Invoke();
                },
                selected: selected,
                fontSize: 9);
            button.CustomMinimumSize = new Vector2(0, 32);
            button.Alignment = HorizontalAlignment.Left;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            root.AddChild(button);
        }

        root.AddChild(Hint("Flipbook previews resolve speakers from the 13 canonical portraits + 80 animated unit/building flipbooks."));
    }

    // ---------------------------------------------------------------------
    // 5) Camera & Director
    // ---------------------------------------------------------------------

    private string ResolveSelectedShotId()
    {
        if (_session is null)
        {
            return string.Empty;
        }

        if (_storySelection.Kind is StorySelectionKind.CameraShot or StorySelectionKind.CameraKeyframe &&
            _session.Document.CameraShots.Any(shot => shot.Id == _storySelection.Key))
        {
            return _storySelection.Key;
        }

        return _session.Document.CameraShots.FirstOrDefault()?.Id ?? string.Empty;
    }

    private void BuildStoryCameraPage(VBoxContainer root)
    {
        var doc = _session!.Document;
        root.AddChild(Section("CAMERA SHOTS (8 MODES)"));
        root.AddChild(GridButton("+ NEW SHOT", () =>
        {
            var id = UniqueId("shot", doc.CameraShots.Select(shot => shot.Id));
            var center = new Vec2(doc.Width * 0.5f, doc.Height * 0.5f);
            var shot = new CameraShotDefinition(
                id,
                "New Shot",
                CameraShotMode.Establishing,
                Target: new StoryCameraTarget(StoryCameraTargetKind.Point, Point: center),
                DurationTicks: 120,
                Fov: 55f,
                BlendTicks: 8);
            _session.UpsertCameraShot(shot);
            _storySelection = new StorySelection(StorySelectionKind.CameraShot, id);
            NotifyDocument(MapEditorChangeKind.CameraShots | MapEditorChangeKind.Story);
        }, height: 24));

        foreach (var shot in doc.CameraShots)
        {
            var captured = shot;
            var selected = _storySelection.Key == shot.Id &&
                           _storySelection.Kind is StorySelectionKind.CameraShot or StorySelectionKind.CameraKeyframe;
            root.AddChild(GridButton(
                $"{shot.Name} [{shot.Id}] · {shot.Mode}" +
                (shot.Mode is CameraShotMode.Spline or CameraShotMode.Dolly ? $" · {shot.Keyframes?.Count ?? 0} keys" : string.Empty),
                () =>
                {
                    _storySelection = new StorySelection(StorySelectionKind.CameraShot, captured.Id);
                    RefreshLeftDock();
                    RefreshRightDock();
                    OnStateChanged?.Invoke();
                },
                selected,
                24));
        }

        var selectedShotId = ResolveSelectedShotId();
        var selectedShot = doc.CameraShots.FirstOrDefault(shot => shot.Id == selectedShotId);
        if (selectedShot is not null && selectedShot.Keyframes is { Count: > 0 })
        {
            root.AddChild(Section($"KEYFRAMES — {selectedShot.Id}"));
            for (var i = 0; i < selectedShot.Keyframes.Count; i++)
            {
                var index = i;
                var key = selectedShot.Keyframes[i];
                var selected = _storySelection.Kind == StorySelectionKind.CameraKeyframe &&
                               _storySelection.Key == selectedShot.Id &&
                               _storySelection.Index == index;
                root.AddChild(GridButton(
                    $"K{i + 1} T={key.T:0.00} ({key.Position.X:0.0},{key.Position.Y:0.0},{key.Position.Z:0.0})",
                    () =>
                    {
                        _storySelection = new StorySelection(StorySelectionKind.CameraKeyframe, selectedShot.Id, index);
                        RefreshLeftDock();
                        RefreshRightDock();
                        OnStateChanged?.Invoke();
                    },
                    selected,
                    23));
            }
        }

        root.AddChild(Section("DIRECTOR'S MODE (F6)"));
        root.AddChild(GridButton(_storyDirectorMode ? "DIRECTOR ON ●" : "DIRECTOR MODE [F6]", () =>
        {
            SetDirectorMode(!_storyDirectorMode);
        }, _storyDirectorMode, 26));
        root.AddChild(Hint("WASD fly · RMB look · wheel FOV · SNAP to unit head/shoulder · DROP KEYFRAME."));
        root.AddChild(GridButton("DROP KEYFRAME", () => OnDropKeyframeRequested?.Invoke(), height: 24));
        root.AddChild(GridButton("SNAP TO UNIT HEAD (PoV)", () => OnSnapToUnitHeadRequested?.Invoke(), height: 24));
        root.AddChild(GridButton("SNAP TO SHOULDER", () => OnSnapToShoulderRequested?.Invoke(), height: 24));

        root.AddChild(Section("LIVE PREVIEW"));
        root.AddChild(GridButton("PREVIEW SHOT", () =>
        {
            if (string.IsNullOrWhiteSpace(selectedShotId))
            {
                OnStatusMessage?.Invoke("Create a camera shot first.");
                return;
            }

            OnPreviewShotRequested?.Invoke(selectedShotId, 0f);
        }, height: 24));
        root.AddChild(LabeledRow("Sample T", MakeSpin(0, 1, 0.05, _storySplineSampleT, value => _storySplineSampleT = (float)value)));
        root.AddChild(GridButton("SCRUB SPLINE", () =>
        {
            if (string.IsNullOrWhiteSpace(selectedShotId))
            {
                OnStatusMessage?.Invoke("Create a camera shot first.");
                return;
            }

            OnScrubSplineRequested?.Invoke(selectedShotId, _storySplineSampleT);
        }, height: 24));
        root.AddChild(MakeCheck("PREVIEW REDUCE-MOTION", _storyPreviewReduceMotion, value =>
        {
            _storyPreviewReduceMotion = value;
            OnPreviewReduceMotionChanged?.Invoke(value);
            RefreshLeftDock();
        }));
        root.AddChild(GridButton("TEST DEATH FALLBACK", () => OnTestDeathFallbackRequested?.Invoke(), height: 24));
        root.AddChild(GridButton("STOP PREVIEW", () => OnStopPreviewRequested?.Invoke(), danger: true, height: 24));
    }

    // ---------------------------------------------------------------------
    // 6) World & Quiet Painter
    // ---------------------------------------------------------------------

    private void BuildStoryWorldPage(VBoxContainer root)
    {
        var doc = _session!.Document;
        root.AddChild(Section("NARRATIVE PROPS / LANDMARKS"));
        var propRow = new HBoxContainer();
        propRow.AddThemeConstantOverride("separation", 4);
        propRow.AddChild(GridButton("+ PROP", () =>
        {
            var id = UniqueId("prop", doc.Props.Select(prop => prop.Id));
            var prop = new MapPropDefinition(
                id,
                "memory_monolith",
                new Vec2(doc.Width * 0.5f, doc.Height * 0.5f),
                0f,
                1f,
                false,
                null,
                id,
                "#f5c45b");
            _session.UpsertNarrativeProp(prop);
            _storySelection = new StorySelection(StorySelectionKind.Prop, id);
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        }, height: 24));
        propRow.AddChild(GridButton(_storyWorldTool == StoryWorldTool.PlaceProp ? "CLICK MAP ●" : "PLACE MAP", () =>
            SetWorldTool(_storyWorldTool == StoryWorldTool.PlaceProp ? StoryWorldTool.None : StoryWorldTool.PlaceProp), _storyWorldTool == StoryWorldTool.PlaceProp, 24));
        root.AddChild(propRow);

        foreach (var prop in doc.Props)
        {
            var captured = prop;
            var selected = _storySelection.Kind == StorySelectionKind.Prop && _storySelection.Key == prop.Id;
            root.AddChild(GridButton($"{prop.PropKind} [{prop.Id}] @({prop.Position.X:0.0},{prop.Position.Y:0.0})", () =>
            {
                _storySelection = new StorySelection(StorySelectionKind.Prop, captured.Id);
                RefreshLeftDock();
                RefreshRightDock();
                OnStateChanged?.Invoke();
            }, selected, 24));
        }

        root.AddChild(Section("QUIET ZONES"));
        var quietRow = new HBoxContainer();
        quietRow.AddThemeConstantOverride("separation", 4);
        quietRow.AddChild(GridButton("+ ZONE", () =>
        {
            var id = UniqueId("quiet", doc.QuietZones.Select(zone => zone.Id));
            var center = new Vec2(doc.Width * 0.5f, doc.Height * 0.5f);
            var zone = new QuietZoneDefinition(
                id,
                "Quiet Zone",
                MapAreaShape.Circle,
                center,
                Vec2.Zero,
                Vec2.Zero,
                4f,
                true,
                QuietZoneEffect.SlowAndMute,
                0.5f,
                0f,
                6f);
            _session.UpsertQuietZone(zone);
            _storySelection = new StorySelection(StorySelectionKind.QuietZone, id);
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }, height: 24));
        quietRow.AddChild(GridButton(_storyWorldTool == StoryWorldTool.PlaceQuietZone ? "CLICK MAP ●" : "PAINT MAP", () =>
            SetWorldTool(_storyWorldTool == StoryWorldTool.PlaceQuietZone ? StoryWorldTool.None : StoryWorldTool.PlaceQuietZone),
            _storyWorldTool == StoryWorldTool.PlaceQuietZone,
            24));
        root.AddChild(quietRow);

        foreach (var zone in doc.QuietZones)
        {
            var captured = zone;
            var selected = _storySelection.Kind == StorySelectionKind.QuietZone && _storySelection.Key == zone.Id;
            root.AddChild(GridButton($"{zone.Effect} [{zone.Id}] r={zone.Radius:0.0}", () =>
            {
                _storySelection = new StorySelection(StorySelectionKind.QuietZone, captured.Id);
                RefreshLeftDock();
                RefreshRightDock();
                OnStateChanged?.Invoke();
            }, selected, 24));
        }

        root.AddChild(Section("LIVE ATMOSPHERE / QUIET PREVIEW"));
        var biomeIndex = Math.Max(0, Array.IndexOf(BiomeIds, _storyAtmosphereBiome));
        root.AddChild(LabeledRow("Biome", MakeOption(BiomeNames, biomeIndex, index =>
        {
            _storyAtmosphereBiome = BiomeIds[Math.Clamp(index, 0, BiomeIds.Length - 1)];
        })));
        root.AddChild(LabeledRow("Quiet", MakeSpin(0, 1, 0.05, _storyAtmosphereQuiet, value => _storyAtmosphereQuiet = (float)value)));
        root.AddChild(GridButton("PREVIEW ATMOSPHERE", () =>
            OnPreviewAtmosphereRequested?.Invoke(_storyAtmosphereBiome, _storyAtmosphereQuiet), height: 24));
        root.AddChild(GridButton("STOP PREVIEW", () => OnStopPreviewRequested?.Invoke(), danger: true, height: 24));
        if (_storyWorldTool != StoryWorldTool.None)
        {
            root.AddChild(Hint($"Click the 3D viewport to place {(_storyWorldTool == StoryWorldTool.PlaceProp ? "a narrative prop" : "a Quiet zone")}. Esc cancels."));
        }
    }

    // ---------------------------------------------------------------------
    // 7) Chapter Flow & Intermissions
    // ---------------------------------------------------------------------

    private void BuildStoryChapterFlowPage(VBoxContainer root)
    {
        var doc = _session!.Document;
        var manifest = _session.CampaignManifest;
        root.AddChild(Section("CAMPAIGN MANIFEST v2"));
        if (manifest is null)
        {
            root.AddChild(Hint("No campaign manifest loaded. Create one to author mission flow, intermissions and Hinge links."));
            root.AddChild(GridButton("+ CREATE MANIFEST v2", () =>
            {
                var story = EnsureStory();
                var created = new CampaignManifestDefinition(
                    SchemaVersion: 2,
                    Title: doc.Name,
                    Author: doc.Metadata?.Author ?? string.Empty,
                    Version: "1.0.0",
                    Missions: new[]
                    {
                        new CampaignManifestMission(
                            story.MissionId,
                            doc.Id,
                            story.CampaignGroup,
                            story.Act,
                            story.Order,
                            story.Race)
                    });
                _session.SetCampaignManifest(created);
                NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
            }, height: 24));
        }
        else
        {
            AddLineRow(root, "Title", manifest.Title, value =>
            {
                _session.SetCampaignManifest(manifest with { Title = value });
                NotifyDocument(MapEditorChangeKind.Manifest);
            });
            AddLineRow(root, "Author", manifest.Author, value =>
            {
                _session.SetCampaignManifest(manifest with { Author = value });
                NotifyDocument(MapEditorChangeKind.Manifest);
            });
            AddLineRow(root, "Version", manifest.Version, value =>
            {
                _session.SetCampaignManifest(manifest with { Version = value });
                NotifyDocument(MapEditorChangeKind.Manifest);
            });
            AddLineRow(root, "Description", manifest.Description ?? string.Empty, value =>
            {
                _session.SetCampaignManifest(manifest with { Description = NullIfEmpty(value) });
                NotifyDocument(MapEditorChangeKind.Manifest);
            });
            AddLineRow(root, "Cover Art", manifest.CoverArtId ?? string.Empty, value =>
            {
                _session.SetCampaignManifest(manifest with { CoverArtId = NullIfEmpty(value) });
                NotifyDocument(MapEditorChangeKind.Manifest);
            });

            root.AddChild(Section("MISSION NODES"));
            foreach (var mission in manifest.Missions ?? Array.Empty<CampaignManifestMission>())
            {
                var captured = mission;
                var selected = _storySelection.Kind == StorySelectionKind.ManifestMission && _storySelection.Key == mission.Id;
                root.AddChild(GridButton(
                    $"{mission.Id} → {mission.MapId} ({mission.Group} {mission.Act} #{mission.Order})",
                    () =>
                    {
                        _storySelection = new StorySelection(StorySelectionKind.ManifestMission, captured.Id);
                        RefreshLeftDock();
                        RefreshRightDock();
                        OnStateChanged?.Invoke();
                    },
                    selected,
                    24));
            }

            root.AddChild(GridButton("+ MISSION NODE", () =>
            {
                var story = EnsureStory();
                var existing = (_session.CampaignManifest?.Missions ?? Array.Empty<CampaignManifestMission>()).ToList();
                var id = UniqueId("mission", existing.Select(item => item.Id));
                var mission = new CampaignManifestMission(
                    id,
                    id,
                    story.CampaignGroup,
                    story.Act,
                    existing.Count + 1,
                    story.Race);
                _session.UpsertCampaignMission(mission);
                _storySelection = new StorySelection(StorySelectionKind.ManifestMission, id);
                NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
            }, height: 24));

            root.AddChild(Section("INTERMISSIONS  (Command Deck)"));
            foreach (var intermission in manifest.Intermissions ?? Array.Empty<CampaignIntermissionDefinition>())
            {
                var captured = intermission;
                var selected = _storySelection.Kind == StorySelectionKind.ManifestIntermission && _storySelection.Key == intermission.Id;
                root.AddChild(GridButton($"{intermission.Title} [{intermission.Id}] · {intermission.RaceId}", () =>
                {
                    _storySelection = new StorySelection(StorySelectionKind.ManifestIntermission, captured.Id);
                    RefreshLeftDock();
                    RefreshRightDock();
                    OnStateChanged?.Invoke();
                }, selected, 24));
            }

            root.AddChild(GridButton("+ INTERMISSION", () =>
            {
                var existing = _session.CampaignManifest?.Intermissions ?? Array.Empty<CampaignIntermissionDefinition>();
                var id = UniqueId("intermission", existing.Select(item => item.Id));
                var intermission = new CampaignIntermissionDefinition(id, "earthans", "New Intermission");
                _session.UpsertCampaignIntermission(intermission);
                _storySelection = new StorySelection(StorySelectionKind.ManifestIntermission, id);
                NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
            }, height: 24));

            root.AddChild(Section("DIFFICULTY PRESETS"));
            foreach (var preset in manifest.Difficulties ?? Array.Empty<CampaignDifficultyPreset>())
            {
                var captured = preset;
                var selected = _storySelection.Kind == StorySelectionKind.ManifestDifficulty && _storySelection.Key == preset.Id.ToString();
                root.AddChild(GridButton($"{preset.Name} [{preset.Id}] hp={preset.EnemyHpMultiplier:0.00} dmg={preset.EnemyDamageMultiplier:0.00}", () =>
                {
                    _storySelection = new StorySelection(StorySelectionKind.ManifestDifficulty, captured.Id.ToString());
                    RefreshLeftDock();
                    RefreshRightDock();
                    OnStateChanged?.Invoke();
                }, selected, 24));
            }

            root.AddChild(GridButton("+ DIFFICULTY PRESET", () =>
            {
                var current = _session.CampaignManifest ?? manifest;
                var existing = (current.Difficulties ?? Array.Empty<CampaignDifficultyPreset>()).ToList();
                var nextId = DifficultyTiers.FirstOrDefault(id => existing.All(preset => preset.Id != id));
                if (!existing.Any(preset => preset.Id == nextId) && existing.Count < DifficultyTiers.Length)
                {
                    existing.Add(new CampaignDifficultyPreset(nextId, DifficultyNames[Array.IndexOf(DifficultyTiers, nextId)]));
                    _session.SetCampaignManifest(current with { Difficulties = existing.ToArray() });
                }

                _storySelection = new StorySelection(StorySelectionKind.ManifestDifficulty, nextId.ToString());
                NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
            }, height: 24));

            root.AddChild(Section("CURATOR'S TRIALS"));
            foreach (var trial in manifest.Trials ?? Array.Empty<CampaignTrialDefinition>())
            {
                var captured = trial;
                var selected = _storySelection.Kind == StorySelectionKind.ManifestTrial && _storySelection.Key == trial.Id;
                root.AddChild(GridButton($"{trial.Name} [{trial.Id}] · {trial.Mutators?.Count ?? 0} mutators", () =>
                {
                    _storySelection = new StorySelection(StorySelectionKind.ManifestTrial, captured.Id);
                    RefreshLeftDock();
                    RefreshRightDock();
                    OnStateChanged?.Invoke();
                }, selected, 24));
            }

            root.AddChild(GridButton("+ TRIAL MUTATOR SET", () =>
            {
                var current = _session.CampaignManifest ?? manifest;
                var existing = (current.Trials ?? Array.Empty<CampaignTrialDefinition>()).ToList();
                var id = UniqueId("trial", existing.Select(item => item.Id));
                existing.Add(new CampaignTrialDefinition(
                    id,
                    "New Curator's Trial",
                    "Deterministic mutator challenge.",
                    null,
                    new[] { new CampaignTrialMutator("enemy_hp_multiplier", 1.25f) }));
                _session.SetCampaignManifest(current with { Trials = existing.ToArray() });
                _storySelection = new StorySelection(StorySelectionKind.ManifestTrial, id);
                NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
            }, height: 24));

            root.AddChild(Section("HINGE EVENT LINKS"));
            foreach (var hinge in manifest.HingeEvents ?? Array.Empty<HingeEventDefinition>())
            {
                var captured = hinge;
                var selected = _storySelection.Kind == StorySelectionKind.HingeEvent && _storySelection.Key == hinge.Id;
                root.AddChild(GridButton($"{hinge.Name} [{hinge.Id}] · {hinge.Perspectives?.Count ?? 0} perspectives", () =>
                {
                    _storySelection = new StorySelection(StorySelectionKind.HingeEvent, captured.Id);
                    RefreshLeftDock();
                    RefreshRightDock();
                    OnStateChanged?.Invoke();
                }, selected, 24));
            }

            root.AddChild(GridButton("+ HINGE EVENT", () =>
            {
                var existing = _session.CampaignManifest?.HingeEvents ?? Array.Empty<HingeEventDefinition>();
                var id = UniqueId("hinge", existing.Select(item => item.Id));
                var hinge = new HingeEventDefinition(id, "New Hinge Event", null, Array.Empty<HingeEventPerspective>(), Array.Empty<string>());
                _session.UpsertCampaignHingeEvent(hinge);
                _storySelection = new StorySelection(StorySelectionKind.HingeEvent, id);
                NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
            }, height: 24));
        }

        root.AddChild(Section("CAMPAIGN VALIDATION & EXPORT"));
        root.AddChild(GridButton("VALIDATE CAMPAIGN", () =>
        {
            _storyCampaignValidationText = ValidateCampaignForStudio();
            OnStatusMessage?.Invoke(_storyCampaignValidationText);
            RefreshLeftDock();
        }, height: 24));
        root.AddChild(GridButton("EXPORT .vccamp PACK", ExportCampaignPackForStudio, height: 24));
        root.AddChild(Hint(_storyCampaignValidationText));
    }

    private string ValidateCampaignForStudio()
    {
        var manifest = _session?.CampaignManifest;
        if (manifest is null)
        {
            return "INVALID: no campaign manifest loaded.";
        }

        var errors = new List<string>();
        var warnings = new List<string>();
        var missions = manifest.Missions?.ToArray() ?? Array.Empty<CampaignManifestMission>();
        if (missions.Length == 0)
        {
            errors.Add("manifest has no missions");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mission in missions)
        {
            if (string.IsNullOrWhiteSpace(mission.Id) || !ids.Add(mission.Id))
            {
                errors.Add($"duplicate/empty mission id '{mission.Id}'");
            }
        }

        foreach (var mission in missions)
        {
            foreach (var required in mission.RequiresMissions ?? Array.Empty<string>())
            {
                if (!ids.Contains(required))
                {
                    errors.Add($"{mission.Id} requires unknown mission '{required}'");
                }
            }
        }

        // Cycle detection over mission dependencies.
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        bool HasCycle(string id)
        {
            if (visited.Contains(id))
            {
                return false;
            }

            if (!visiting.Add(id))
            {
                return true;
            }

            var mission = missions.FirstOrDefault(candidate => candidate.Id == id);
            foreach (var dependency in mission?.RequiresMissions ?? Array.Empty<string>())
            {
                if (HasCycle(dependency))
                {
                    return true;
                }
            }

            visiting.Remove(id);
            visited.Add(id);
            return false;
        }

        if (missions.Any(mission => HasCycle(mission.Id)))
        {
            errors.Add("mission dependency cycle detected");
        }

        foreach (var hinge in manifest.HingeEvents ?? Array.Empty<HingeEventDefinition>())
        {
            foreach (var perspective in hinge.Perspectives ?? Array.Empty<HingeEventPerspective>())
            {
                if (!ids.Contains(perspective.MissionId))
                {
                    errors.Add($"hinge '{hinge.Id}' references unknown mission '{perspective.MissionId}'");
                }
            }
        }

        // Current map story references and ledger flags.
        var produced = new HashSet<string>(StringComparer.Ordinal);
        var consumed = new HashSet<string>(StringComparer.Ordinal);
        var doc = _session!.Document;
        foreach (var outcome in doc.Story?.OutcomeList ?? Array.Empty<StoryOutcomeDefinition>())
        {
            foreach (var flag in outcome.GrantLedgerFlags?.Keys ?? Array.Empty<string>())
            {
                produced.Add(flag);
            }

            if (!string.IsNullOrWhiteSpace(outcome.NextMissionId) && !ids.Contains(outcome.NextMissionId!))
            {
                errors.Add($"outcome '{outcome.Id}' nextMission '{outcome.NextMissionId}' missing from manifest");
            }
        }

        foreach (var sequence in doc.StorySequences)
        {
            foreach (var step in sequence.StepList)
            {
                if (step.Kind == StorySequenceStepKind.SetCampaignFlag && !string.IsNullOrWhiteSpace(step.FlagName ?? step.VariableName))
                {
                    produced.Add(step.FlagName ?? step.VariableName!);
                }

                if (step.Condition?.Kind == StoryStepConditionKind.IfCampaignFlag &&
                    !string.IsNullOrWhiteSpace(step.Condition.FlagName ?? step.Condition.VariableName))
                {
                    consumed.Add(step.Condition.FlagName ?? step.Condition.VariableName!);
                }
            }
        }

        foreach (var trigger in doc.Triggers)
        {
            foreach (var condition in trigger.ConditionList)
            {
                if (condition.Kind == TriggerConditionKind.CampaignFlagCompare &&
                    !string.IsNullOrWhiteSpace(condition.VariableName ?? condition.TargetId))
                {
                    consumed.Add(condition.VariableName ?? condition.TargetId!);
                }
            }

            foreach (var task in trigger.TaskList)
            {
                if (task.Kind == TriggerTaskKind.SetCampaignFlag &&
                    !string.IsNullOrWhiteSpace(task.VariableName ?? task.TargetId ?? task.Text))
                {
                    produced.Add(task.VariableName ?? task.TargetId ?? task.Text!);
                }
            }
        }

        foreach (var flag in produced.Where(flag => !consumed.Contains(flag)))
        {
            warnings.Add($"ledger flag '{flag}' is written but never read");
        }

        foreach (var flag in consumed.Where(flag => !produced.Contains(flag)))
        {
            warnings.Add($"ledger flag '{flag}' is read but never written");
        }

        if (_session.Document.Objectives.Count > 0 && !_session.Document.Objectives.Any(objective => objective.Primary))
        {
            errors.Add("current map has no primary objective");
        }

        return errors.Count == 0
            ? $"VALID: {missions.Length} missions, {warnings.Count} warning(s)" +
              (warnings.Count > 0 ? $" — {string.Join("; ", warnings.Take(3))}" : string.Empty)
            : $"INVALID: {errors.Count} error(s) — {string.Join("; ", errors.Take(4))}";
    }

    private void ExportCampaignPackForStudio()
    {
        if (_session is null)
        {
            return;
        }

        var validation = ValidateCampaignForStudio();
        _storyCampaignValidationText = validation;
        if (!validation.StartsWith("VALID", StringComparison.Ordinal))
        {
            OnStatusMessage?.Invoke($"Export blocked: {validation}");
            RefreshLeftDock();
            return;
        }

        try
        {
            var manifest = _session.CampaignManifest ?? new CampaignManifestDefinition(
                2,
                _session.Document.Name,
                _session.Document.Metadata?.Author ?? string.Empty,
                Missions: new[]
                {
                    new CampaignManifestMission(
                        _session.Document.Story?.MissionId ?? _session.Document.Id,
                        _session.Document.Id,
                        _session.Document.Story?.CampaignGroup ?? "custom",
                        _session.Document.Story?.Act ?? "ACT I",
                        _session.Document.Story?.Order ?? 1,
                        _session.Document.Story?.Race ?? ResolveDefaultRace(_session.Document))
                });
            var safeId = SanitizeMapId(_session.Document.Id);
            var path = Path.Combine(_customMapsDir, $"{safeId}.vccamp");
            _session.ExportCampaignPack(path, manifest);
            _storyCampaignValidationText = $"EXPORTED: {path}";
            OnStatusMessage?.Invoke($"Exported .vccamp pack → {path}");
            OnCampaignPackExported?.Invoke(path);
        }
        catch (Exception exception)
        {
            _storyCampaignValidationText = $"EXPORT FAILED: {exception.Message}";
            OnStatusMessage?.Invoke(_storyCampaignValidationText);
        }

        RefreshLeftDock();
    }
}
