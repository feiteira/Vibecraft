using System.Globalization;
using Godot;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client.UI;

public partial class MapEditorView
{
    // ---------------------------------------------------------------------
    // Right Context Inspector
    // ---------------------------------------------------------------------

    private void RefreshStoryInspector()
    {
        if (_inspectorHost is null || _session is null)
        {
            return;
        }

        HearthlineUi.ClearChildren(_inspectorHost);
        _inspectorHost.AddChild(Section("STORY INSPECTOR"));
        var doc = _session.Document;
        switch (_storySelection.Kind)
        {
            case StorySelectionKind.Objective:
            {
                var objective = doc.Objectives.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (objective is null)
                {
                    _inspectorHost.AddChild(Hint("Select an objective from the Objectives page."));
                    break;
                }

                BuildObjectiveInspector(objective);
                break;
            }
            case StorySelectionKind.Sequence:
            {
                var sequence = doc.StorySequences.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (sequence is null)
                {
                    _inspectorHost.AddChild(Hint("Select a sequence from the Story Beats page."));
                    break;
                }

                BuildSequenceInspector(sequence);
                break;
            }
            case StorySelectionKind.SequenceStep:
            {
                var sequence = doc.StorySequences.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (sequence is null || _storySelection.Index < 0 || _storySelection.Index >= sequence.StepList.Count)
                {
                    _inspectorHost.AddChild(Hint("Selected sequence step is no longer available."));
                    break;
                }

                BuildSequenceStepInspector(sequence, _storySelection.Index);
                break;
            }
            case StorySelectionKind.CameraShot:
            {
                var shot = doc.CameraShots.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (shot is null)
                {
                    _inspectorHost.AddChild(Hint("Select a camera shot from the Camera page."));
                    break;
                }

                BuildCameraShotInspector(shot);
                break;
            }
            case StorySelectionKind.CameraKeyframe:
            {
                var shot = doc.CameraShots.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (shot?.Keyframes is null || _storySelection.Index < 0 || _storySelection.Index >= shot.Keyframes.Count)
                {
                    _inspectorHost.AddChild(Hint("Selected camera keyframe is no longer available."));
                    break;
                }

                BuildCameraKeyframeInspector(shot, _storySelection.Index);
                break;
            }
            case StorySelectionKind.Prop:
            {
                var prop = doc.Props.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (prop is null)
                {
                    _inspectorHost.AddChild(Hint("Select a narrative prop from the World page."));
                    break;
                }

                BuildPropInspector(prop);
                break;
            }
            case StorySelectionKind.QuietZone:
            {
                var zone = doc.QuietZones.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (zone is null)
                {
                    _inspectorHost.AddChild(Hint("Select a Quiet zone from the World page."));
                    break;
                }

                BuildQuietZoneInspector(zone);
                break;
            }
            case StorySelectionKind.Bark:
            {
                var bark = doc.StoryBarks.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (bark is null)
                {
                    _inspectorHost.AddChild(Hint("Select a bark from the Reactive Barks tab."));
                    break;
                }

                BuildBarkInspector(bark);
                break;
            }
            case StorySelectionKind.CastMember:
            {
                var story = doc.Story;
                if (story is null || _storySelection.Index < 0 || _storySelection.Index >= story.CastList.Count)
                {
                    _inspectorHost.AddChild(Hint("Select a cast speaker from the Mission sheet."));
                    break;
                }

                BuildCastInspector(story.CastList[_storySelection.Index], _storySelection.Index);
                break;
            }
            case StorySelectionKind.PreplacedUnit:
            {
                var unit = doc.PreplacedUnits.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (unit is null)
                {
                    _inspectorHost.AddChild(Hint("Select a pre-placed unit from the Roster page."));
                    break;
                }

                BuildPreplacedUnitInspector(unit);
                break;
            }
            case StorySelectionKind.Doctrine:
            {
                var doctrine = _session.CampaignManifest?.Doctrines?.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (doctrine is null)
                {
                    _inspectorHost.AddChild(Hint("Select a doctrine from the Roster page."));
                    break;
                }

                BuildDoctrineInspector(doctrine);
                break;
            }
            case StorySelectionKind.ManifestMission:
            {
                var mission = _session.CampaignManifest?.Missions?.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (mission is null)
                {
                    _inspectorHost.AddChild(Hint("Select a manifest mission node."));
                    break;
                }

                BuildManifestMissionInspector(mission);
                break;
            }
            case StorySelectionKind.ManifestIntermission:
            {
                var intermission = _session.CampaignManifest?.Intermissions?.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (intermission is null)
                {
                    _inspectorHost.AddChild(Hint("Select an intermission."));
                    break;
                }

                BuildManifestIntermissionInspector(intermission);
                break;
            }
            case StorySelectionKind.ManifestDifficulty:
            {
                var preset = _session.CampaignManifest?.Difficulties?.FirstOrDefault(item =>
                    string.Equals(item.Id.ToString(), _storySelection.Key, StringComparison.Ordinal));
                if (preset is null)
                {
                    _inspectorHost.AddChild(Hint("Select a difficulty preset."));
                    break;
                }

                BuildManifestDifficultyInspector(preset);
                break;
            }
            case StorySelectionKind.ManifestTrial:
            {
                var trial = _session.CampaignManifest?.Trials?.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (trial is null)
                {
                    _inspectorHost.AddChild(Hint("Select a Curator's Trial."));
                    break;
                }

                BuildManifestTrialInspector(trial);
                break;
            }
            case StorySelectionKind.HingeEvent:
            {
                var hinge = _session.CampaignManifest?.HingeEvents?.FirstOrDefault(item => item.Id == _storySelection.Key);
                if (hinge is null)
                {
                    _inspectorHost.AddChild(Hint("Select a Hinge Event."));
                    break;
                }

                BuildHingeEventInspector(hinge);
                break;
            }
            case StorySelectionKind.ValidationIssue:
            {
                BuildValidationIssueInspector();
                break;
            }
            default:
                _inspectorHost.AddChild(Hint("Select a story objective, sequence step, camera keyframe, prop, Quiet zone or validation issue to edit it here."));
                break;
        }
    }

    private void MutateObjective(string id, Func<StoryObjectiveDefinition, StoryObjectiveDefinition> update)
    {
        if (_session is null)
        {
            return;
        }

        var current = _session.Document.Objectives.FirstOrDefault(item => item.Id == id);
        if (current is null)
        {
            return;
        }

        _session.UpsertObjective(update(current));
        NotifyDocument(MapEditorChangeKind.Objectives | MapEditorChangeKind.Story);
    }

    private void BuildObjectiveInspector(StoryObjectiveDefinition objective)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Objective id: {objective.Id}"));
        AddLineRow(root, "Desc", objective.Description, value =>
            MutateObjective(objective.Id, item => item with { Description = value }));
        AddOptionRow(root, "Kind", ObjectiveKindNames, (int)objective.Kind, selected =>
            MutateObjective(objective.Id, item => item with { Kind = (StoryObjectiveKind)Math.Clamp(selected, 0, ObjectiveKindNames.Length - 1) }));
        root.AddChild(MakeCheck("Primary objective", objective.Primary, value =>
            MutateObjective(objective.Id, item => item with { Primary = value })));
        root.AddChild(LabeledRow("TargetTick", MakeSpin(0, 200000, 10, objective.TargetTicks, value =>
            MutateObjective(objective.Id, item => item with { TargetTicks = (int)value }))));
        root.AddChild(LabeledRow("TargetCnt", MakeSpin(0, 10000, 1, objective.TargetCount, value =>
            MutateObjective(objective.Id, item => item with { TargetCount = (int)value }))));

        var unitItems = WithNone(CatalogUnitIds());
        AddOptionRow(root, "Unit Type", unitItems, IndexOrZero(objective.UnitTypeId, unitItems), selected =>
            MutateObjective(objective.Id, item => item with { UnitTypeId = ValueOrNull(unitItems, selected) }));
        var buildingItems = WithNone(CatalogBuildingIds());
        AddOptionRow(root, "Building", buildingItems, IndexOrZero(objective.BuildingTypeId, buildingItems), selected =>
            MutateObjective(objective.Id, item => item with { BuildingTypeId = ValueOrNull(buildingItems, selected) }));
        var upgradeItems = WithNone(CatalogUpgradeIds());
        AddOptionRow(root, "Upgrade", upgradeItems, IndexOrZero(objective.UpgradeId, upgradeItems), selected =>
            MutateObjective(objective.Id, item => item with { UpgradeId = ValueOrNull(upgradeItems, selected) }));
        AddLineRow(root, "Target Tag", objective.TargetTag ?? string.Empty, value =>
            MutateObjective(objective.Id, item => item with { TargetTag = NullIfEmpty(value) }));

        var areaItems = AreaPickerItems();
        AddOptionRow(root, "Area", areaItems, IndexOrZero(objective.AreaId, areaItems), selected =>
            MutateObjective(objective.Id, item => item with { AreaId = ValueOrNull(areaItems, selected) }));
        var regionX = objective.RegionCenter?.X ?? 0f;
        var regionY = objective.RegionCenter?.Y ?? 0f;
        var regionRow = new HBoxContainer();
        regionRow.AddThemeConstantOverride("separation", 3);
        regionRow.AddChild(MakeSpin(0, 256, 0.5, regionX, value =>
            MutateObjective(objective.Id, item => item with
            {
                RegionCenter = new Vec2((float)value, item.RegionCenter?.Y ?? 0f)
            })));
        regionRow.AddChild(MakeSpin(0, 256, 0.5, regionY, value =>
            MutateObjective(objective.Id, item => item with
            {
                RegionCenter = new Vec2(item.RegionCenter?.X ?? 0f, (float)value)
            })));
        root.AddChild(LabeledRow("Region X/Y", regionRow));
        root.AddChild(LabeledRow("Region Rad", MakeSpin(0, 128, 0.5, objective.RegionRadius, value =>
            MutateObjective(objective.Id, item => item with { RegionRadius = (float)value }))));
        root.AddChild(BuildAreaPickerRow("Pick area", areaItems, objective.AreaId, id =>
            MutateObjective(objective.Id, item => item with { AreaId = id })));

        AddLineRow(root, "Variable", objective.VariableName ?? string.Empty, value =>
            MutateObjective(objective.Id, item => item with { VariableName = NullIfEmpty(value) }));
        AddLineRow(root, "Progress", objective.CounterLabel ?? string.Empty, value =>
            MutateObjective(objective.Id, item => item with { CounterLabel = NullIfEmpty(value) }), "progress bar label");

        root.AddChild(Section("REQUIRES[]"));
        var others = _session!.Document.Objectives.Where(item => item.Id != objective.Id).ToArray();
        if (others.Length == 0)
        {
            root.AddChild(Hint("No other objectives to depend on."));
        }
        else
        {
            foreach (var other in others)
            {
                var captured = other.Id;
                root.AddChild(MakeCheck(other.Id, objective.RequirementIds.Contains(captured, StringComparer.Ordinal), value =>
                {
                    MutateObjective(objective.Id, item =>
                    {
                        var requires = item.RequirementIds.ToList();
                        if (value && !requires.Contains(captured, StringComparer.Ordinal))
                        {
                            requires.Add(captured);
                        }
                        else if (!value)
                        {
                            requires.RemoveAll(existing => string.Equals(existing, captured, StringComparison.Ordinal));
                        }

                        return item with { Requires = requires };
                    });
                }));
            }
        }

        root.AddChild(MakeCheck("Fail on Loss", objective.FailOnLoss, value =>
            MutateObjective(objective.Id, item => item with { FailOnLoss = value })));
        root.AddChild(MakeCheck("Both Players", objective.RequireBothPlayers, value =>
            MutateObjective(objective.Id, item => item with { RequireBothPlayers = value })));
        root.AddChild(MakeCheck("Hidden", objective.Hidden, value =>
            MutateObjective(objective.Id, item => item with { Hidden = value })));
        root.AddChild(MakeCheck("Show Progress Bar", objective.ShowProgressBar, value =>
            MutateObjective(objective.Id, item => item with { ShowProgressBar = value })));
        root.AddChild(LabeledRow("Slot", MakeSpin(-1, 8, 1, objective.AssignedPlayerSlot ?? -1, value =>
            MutateObjective(objective.Id, item => item with { AssignedPlayerSlot = value < 0 ? null : (int)value }))));
        root.AddChild(GridButton("DELETE OBJECTIVE", () =>
        {
            _session.RemoveObjective(objective.Id);
            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Objectives | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void MutateSequence(string id, Func<StorySequenceDefinition, StorySequenceDefinition> update)
    {
        if (_session is null)
        {
            return;
        }

        var current = _session.Document.StorySequences.FirstOrDefault(item => item.Id == id);
        if (current is null)
        {
            return;
        }

        _session.UpsertStorySequence(update(current));
        NotifyDocument(MapEditorChangeKind.Sequences | MapEditorChangeKind.Story);
    }

    private void MutateSequenceStep(string sequenceId, int index, Func<StorySequenceStepDefinition, StorySequenceStepDefinition> update)
    {
        MutateSequence(sequenceId, sequence =>
        {
            var steps = sequence.StepList.ToList();
            if (index < 0 || index >= steps.Count)
            {
                return sequence;
            }

            steps[index] = update(steps[index]);
            return sequence with { Steps = steps };
        });
    }

    private void BuildSequenceInspector(StorySequenceDefinition sequence)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Sequence id: {sequence.Id}"));
        AddLineRow(root, "Name", sequence.Name, value =>
            MutateSequence(sequence.Id, item => item with { Name = value }));
        root.AddChild(MakeCheck("Skippable", sequence.Skippable, value =>
            MutateSequence(sequence.Id, item => item with { Skippable = value })));
        root.AddChild(MakeCheck("Lock Input", sequence.LockInput, value =>
            MutateSequence(sequence.Id, item => item with { LockInput = value })));
        root.AddChild(MakeCheck("Hold Simulation", sequence.HoldSimulation, value =>
            MutateSequence(sequence.Id, item => item with { HoldSimulation = value })));
        root.AddChild(MakeCheck("Pause AI", sequence.PauseAi, value =>
            MutateSequence(sequence.Id, item => item with { PauseAi = value })));
        root.AddChild(Hint($"{sequence.StepList.Count} steps. Select a step in the Story Rail to edit it."));
        root.AddChild(GridButton("DELETE SEQUENCE", () =>
        {
            _session!.RemoveStorySequence(sequence.Id);
            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Sequences | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildSequenceStepInspector(StorySequenceDefinition sequence, int index)
    {
        var root = _inspectorHost!;
        var step = sequence.StepList[index];
        var stepId = sequence.Id;
        void Commit(Func<StorySequenceStepDefinition, StorySequenceStepDefinition> update) =>
            MutateSequenceStep(stepId, index, update);

        root.AddChild(Hint($"Step {index + 1} of {sequence.StepList.Count}"));
        AddOptionRow(root, "Kind", StepKindNames, Array.IndexOf(StepKinds, step.Kind), selected =>
            Commit(item => item with { Kind = StepKinds[Math.Clamp(selected, 0, StepKinds.Length - 1)] }));
        root.AddChild(LabeledRow("At Tick", MakeSpin(0, 200000, 5, step.AtTick, value =>
            Commit(item => item with { AtTick = (int)value }))));
        root.AddChild(MakeCheck("Enabled", step.Enabled, value =>
            Commit(item => item with { Enabled = value })));

        BuildConditionEditor(root, step.Condition, condition =>
            Commit(item => item with { Condition = condition }));

        switch (step.Kind)
        {
            case StorySequenceStepKind.Dialogue:
                AddLineRow(root, "Speaker", step.Speaker ?? string.Empty, value =>
                    Commit(item => item with { Speaker = NullIfEmpty(value) }));
                AddLineRow(root, "Text", step.Text ?? string.Empty, value =>
                    Commit(item => item with { Text = NullIfEmpty(value) }));
                var visualItems = new[] { "(none)" }.Concat(CanonicalPortraitIds.Concat(RaceFallbackPortraits).Concat(FlipbookIds())).ToArray();
                AddOptionRow(root, "Visual", visualItems, IndexOrZero(step.PortraitOrFlipbookId, visualItems), selected =>
                    Commit(item => item with { PortraitOrFlipbookId = ValueOrNull(visualItems, selected) }));
                AddLineRow(root, "Visual Id", step.PortraitOrFlipbookId ?? string.Empty, value =>
                    Commit(item => item with { PortraitOrFlipbookId = NullIfEmpty(value) }), "portrait/flipbook id");
                root.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, step.DurationTicks, value =>
                    Commit(item => item with { DurationTicks = (int)value }))));
                break;
            case StorySequenceStepKind.Choice:
                AddLineRow(root, "Prompt", step.Text ?? string.Empty, value =>
                    Commit(item => item with { Text = NullIfEmpty(value) }));
                BuildChoiceOptionsEditor(root, step.Options, options =>
                    Commit(item => item with { Options = options }));
                break;
            case StorySequenceStepKind.CameraShot:
            case StorySequenceStepKind.EndCameraShot:
            {
                var shotItems = ShotPickerItems();
                AddOptionRow(root, "Shot", shotItems, IndexOrZero(step.ShotId, shotItems), selected =>
                    Commit(item => item with { ShotId = ValueOrNull(shotItems, selected) }));
                break;
            }
            case StorySequenceStepKind.Letterbox:
            case StorySequenceStepKind.Hud:
                root.AddChild(MakeCheck("Enabled Value", step.Enabled, value =>
                    Commit(item => item with { Enabled = value })));
                break;
            case StorySequenceStepKind.Fade:
                root.AddChild(MakeCheck("Fade In", step.Enabled, value =>
                    Commit(item => item with { Enabled = value })));
                AddLineRow(root, "Color", step.Color ?? "#000000", value =>
                    Commit(item => item with { Color = NullIfEmpty(value) }));
                root.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, step.DurationTicks, value =>
                    Commit(item => item with { DurationTicks = (int)value }))));
                break;
            case StorySequenceStepKind.Sfx:
                AddLineRow(root, "SFX Id", step.SfxId ?? string.Empty, value =>
                    Commit(item => item with { SfxId = NullIfEmpty(value) }));
                break;
            case StorySequenceStepKind.MusicMood:
                AddOptionRow(root, "Mood", MusicMoodNames, (int)(step.Mood ?? StoryMusicMood.Calm), selected =>
                    Commit(item => item with { Mood = (StoryMusicMood)Math.Clamp(selected, 0, MusicMoodNames.Length - 1) }));
                break;
            case StorySequenceStepKind.Atmosphere:
            {
                var biomeItems = WithNone(BiomeIds);
                AddOptionRow(root, "Biome", biomeItems, IndexOrZero(step.Biome, biomeItems), selected =>
                    Commit(item => item with { Biome = ValueOrNull(biomeItems, selected) }));
                root.AddChild(LabeledRow("Quiet", MakeSpin(0, 1, 0.05, step.QuietIntensity, value =>
                    Commit(item => item with { QuietIntensity = (float)value }))));
                root.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, step.DurationTicks, value =>
                    Commit(item => item with { DurationTicks = (int)value }))));
                break;
            }
            case StorySequenceStepKind.VfxCue:
                AddOptionRow(root, "VFX", VfxNames, (int)(step.VfxKind ?? StoryVfxKind.Burst), selected =>
                    Commit(item => item with { VfxKind = (StoryVfxKind)Math.Clamp(selected, 0, VfxNames.Length - 1) }));
                AddLineRow(root, "TargetId", step.TargetId ?? string.Empty, value => Commit(item => item with { TargetId = NullIfEmpty(value) }));
                AddLineRow(root, "TargetTag", step.TargetTag ?? string.Empty, value => Commit(item => item with { TargetTag = NullIfEmpty(value) }));
                break;
            case StorySequenceStepKind.UnitFace:
                BuildChoreographyFields(root, step, Commit);
                var lookAreaItems = AreaPickerItems();
                AddOptionRow(root, "LookAtArea", lookAreaItems, IndexOrZero(step.LookAtAreaId, lookAreaItems), selected =>
                    Commit(item => item with { LookAtAreaId = ValueOrNull(lookAreaItems, selected) }));
                AddPositionFields(root, step.LookAtPoint, position => Commit(item => item with { LookAtPoint = position }));
                break;
            case StorySequenceStepKind.UnitAnimate:
                BuildChoreographyFields(root, step, Commit);
                AddOptionRow(root, "Clip", AnimationClipNames, (int)(step.Clip ?? StoryAnimationClip.Idle), selected =>
                    Commit(item => item with { Clip = (StoryAnimationClip)Math.Clamp(selected, 0, AnimationClipNames.Length - 1) }));
                break;
            case StorySequenceStepKind.UnitMovePath:
                BuildChoreographyFields(root, step, Commit);
                var pathText = step.Path is null ? string.Empty : string.Join("; ", step.Path.Select(point => $"{point.X:0.##},{point.Y:0.##}"));
                AddLineRow(root, "Path", pathText, value =>
                {
                    var points = new List<Vec2>();
                    foreach (var pair in SplitTokens(value))
                    {
                        var parts = pair.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length == 2 &&
                            float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                            float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                        {
                            points.Add(new Vec2(x, y));
                        }
                    }

                    Commit(item => item with { Path = points.Count == 0 ? null : points.ToArray() });
                }, "x,y; x,y");
                root.AddChild(GridButton("ADD WAYPOINT +1", () =>
                {
                    var points = (step.Path ?? Array.Empty<Vec2>()).ToList();
                    var last = points.Count == 0 ? new Vec2(0f, 0f) : points[^1];
                    points.Add(new Vec2(last.X + 1f, last.Y));
                    Commit(item => item with { Path = points });
                }, height: 22));
                break;
            case StorySequenceStepKind.SetUnitInvulnerable:
                BuildChoreographyFields(root, step, Commit);
                root.AddChild(MakeCheck("Invulnerable", step.Invulnerable, value =>
                    Commit(item => item with { Invulnerable = value })));
                break;
            case StorySequenceStepKind.TransferOwnership:
                BuildChoreographyFields(root, step, Commit);
                AddLineRow(root, "Owner", step.Owner ?? string.Empty, value =>
                    Commit(item => item with { Owner = NullIfEmpty(value) }), "player / enemy / slot:N");
                break;
            case StorySequenceStepKind.SetAiPaused:
                AddLineRow(root, "Owner", step.Owner ?? "all", value =>
                    Commit(item => item with { Owner = NullIfEmpty(value) }), "all / player / enemy");
                root.AddChild(MakeCheck("Paused", step.Paused, value =>
                    Commit(item => item with { Paused = value })));
                break;
            case StorySequenceStepKind.ObjectiveAdd:
            case StorySequenceStepKind.ObjectiveComplete:
            case StorySequenceStepKind.ObjectiveFail:
            {
                var objectiveItems = ObjectivePickerItems();
                AddOptionRow(root, "Objective", objectiveItems, IndexOrZero(step.ObjectiveId, objectiveItems), selected =>
                    Commit(item => item with { ObjectiveId = ValueOrNull(objectiveItems, selected) }));
                break;
            }
            case StorySequenceStepKind.SetVariable:
                AddLineRow(root, "Variable", step.VariableName ?? string.Empty, value =>
                    Commit(item => item with { VariableName = NullIfEmpty(value) }));
                var ops = new[] { "set", "add", "sub" };
                AddOptionRow(root, "Op", ops, IndexOrZero(step.Op ?? "set", ops), selected =>
                    Commit(item => item with { Op = ops[selected] }));
                root.AddChild(LabeledRow("Value", MakeSpin(-100000, 100000, 1, step.Value, value =>
                    Commit(item => item with { Value = (int)value }))));
                break;
            case StorySequenceStepKind.SetCampaignFlag:
                AddLineRow(root, "Flag", step.FlagName ?? step.VariableName ?? string.Empty, value =>
                    Commit(item => item with { FlagName = NullIfEmpty(value) }));
                root.AddChild(LabeledRow("Value", MakeSpin(-100000, 100000, 1, step.Value, value =>
                    Commit(item => item with { Value = (int)value }))));
                break;
            case StorySequenceStepKind.UnlockRoster:
            {
                var kinds = new[] { "units", "buildings", "upgrades", "addons" };
                AddOptionRow(root, "RosterKind", kinds, IndexOrZero(step.RosterKind ?? "units", kinds), selected =>
                    Commit(item => item with { RosterKind = kinds[selected] }));
                AddLineRow(root, "RosterIds", JoinList(step.RosterIds), value =>
                    Commit(item => item with { RosterIds = ParseList(value) }), "unit/building ids");
                AddLineRow(root, "Owner", step.Owner ?? string.Empty, value =>
                    Commit(item => item with { Owner = NullIfEmpty(value) }));
                break;
            }
            case StorySequenceStepKind.ModifyTerrain:
            {
                var areaItems = AreaPickerItems();
                AddOptionRow(root, "Area", areaItems, IndexOrZero(step.AreaId, areaItems), selected =>
                    Commit(item => item with { AreaId = ValueOrNull(areaItems, selected) }));
                var terrainNames = new[] { "Land", "Shallow", "Deep", "Bridge", "Cliff" };
                var terrainKinds = new[] { TerrainKind.Land, TerrainKind.ShallowWater, TerrainKind.DeepWater, TerrainKind.Bridge, TerrainKind.Cliff };
                AddOptionRow(root, "Terrain", terrainNames, Array.IndexOf(terrainKinds, step.TerrainKind ?? TerrainKind.Land), selected =>
                    Commit(item => item with { TerrainKind = terrainKinds[Math.Clamp(selected, 0, terrainKinds.Length - 1)] }));
                AddOptionRow(root, "Stranded", StrandedPolicyNames, (int)step.StrandedPolicy, selected =>
                    Commit(item => item with { StrandedPolicy = (StrandedUnitPolicy)Math.Clamp(selected, 0, 1) }));
                break;
            }
            case StorySequenceStepKind.SetQuietZone:
            {
                var zoneItems = QuietZonePickerItems();
                AddOptionRow(root, "QuietZone", zoneItems, IndexOrZero(step.QuietZoneId, zoneItems), selected =>
                    Commit(item => item with { QuietZoneId = ValueOrNull(zoneItems, selected) }));
                var actions = new[] { "enable", "disable", "expand", "anchor" };
                AddOptionRow(root, "Action", actions, IndexOrZero(step.Action ?? "enable", actions), selected =>
                    Commit(item => item with { Action = actions[selected] }));
                root.AddChild(LabeledRow("Value", MakeSpin(-100000, 100000, 1, step.Value, value =>
                    Commit(item => item with { Value = (int)value }))));
                break;
            }
            case StorySequenceStepKind.Wait:
                root.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, step.DurationTicks, value =>
                    Commit(item => item with { DurationTicks = (int)value }))));
                break;
        }

        root.AddChild(GridButton("DELETE STEP", () =>
        {
            MutateSequence(sequence.Id, item =>
            {
                var steps = item.StepList.ToList();
                if (index >= 0 && index < steps.Count)
                {
                    steps.RemoveAt(index);
                }

                return item with { Steps = steps };
            });
            _storySelection = new StorySelection(StorySelectionKind.Sequence, sequence.Id);
        }, danger: true, height: 24));
    }

    private void BuildChoreographyFields(
        VBoxContainer root,
        StorySequenceStepDefinition step,
        Action<Func<StorySequenceStepDefinition, StorySequenceStepDefinition>> commit)
    {
        var unitItems = PreplacedUnitPickerItems();
        AddOptionRow(root, "Unit", unitItems, IndexOrZero(step.UnitId, unitItems), selected =>
            commit(item => item with { UnitId = ValueOrNull(unitItems, selected) }));
        AddLineRow(root, "TargetTag", step.TargetTag ?? string.Empty, value =>
            commit(item => item with { TargetTag = NullIfEmpty(value) }));
    }

    private void AddPositionFields(VBoxContainer root, Vec2? position, Action<Vec2?> commit)
    {
        var x = position?.X ?? 0f;
        var y = position?.Y ?? 0f;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 3);
        row.AddChild(MakeSpin(-256, 256, 0.5, x, value =>
        {
            var current = position ?? new Vec2(0f, 0f);
            commit(new Vec2((float)value, current.Y));
        }));
        row.AddChild(MakeSpin(-256, 256, 0.5, y, value =>
        {
            var current = position ?? new Vec2(0f, 0f);
            commit(new Vec2(current.X, (float)value));
        }));
        root.AddChild(LabeledRow("Position", row));
        if (position is not null)
        {
            root.AddChild(GridButton("CLEAR POSITION", () => commit(null), height: 20));
        }
    }

    private void BuildConditionEditor(
        VBoxContainer root,
        StoryStepCondition? condition,
        Action<StoryStepCondition?> commit)
    {
        root.AddChild(Section("STEP CONDITION"));
        if (condition is null)
        {
            root.AddChild(MakeCheck("Conditional Step", false, value =>
            {
                if (value)
                {
                    commit(new StoryStepCondition(StoryStepConditionKind.IfVariable, VariableName: "story_flag", Value: 1));
                }
            }));
            return;
        }

        root.AddChild(MakeCheck("Conditional Step", true, value =>
        {
            if (!value)
            {
                commit(null);
            }
        }));
        AddOptionRow(root, "Cond Kind", StepConditionKindNames, (int)condition.Kind, selected =>
            commit(condition with { Kind = (StoryStepConditionKind)Math.Clamp(selected, 0, 3) }));
        switch (condition.Kind)
        {
            case StoryStepConditionKind.IfVariable:
                AddLineRow(root, "Variable", condition.VariableName ?? string.Empty, value =>
                    commit(condition with { VariableName = NullIfEmpty(value) }));
                root.AddChild(LabeledRow("Equals", MakeSpin(-100000, 100000, 1, condition.Value, value =>
                    commit(condition with { Value = (int)value }))));
                break;
            case StoryStepConditionKind.IfCampaignFlag:
                AddLineRow(root, "Flag", condition.FlagName ?? condition.VariableName ?? string.Empty, value =>
                    commit(condition with { FlagName = NullIfEmpty(value) }));
                root.AddChild(LabeledRow("Equals", MakeSpin(-100000, 100000, 1, condition.Value, value =>
                    commit(condition with { Value = (int)value }))));
                break;
            case StoryStepConditionKind.IfObjectiveState:
            {
                var objectiveItems = ObjectivePickerItems();
                AddOptionRow(root, "Objective", objectiveItems, IndexOrZero(condition.ObjectiveId ?? condition.VariableName, objectiveItems), selected =>
                    commit(condition with { ObjectiveId = ValueOrNull(objectiveItems, selected) }));
                AddOptionRow(root, "State", ObjectiveStateNames, (int)(condition.ObjectiveState ?? StoryObjectiveState.Active), selected =>
                    commit(condition with { ObjectiveState = (StoryObjectiveState)Math.Clamp(selected, 0, 3) }));
                break;
            }
            case StoryStepConditionKind.IfDifficulty:
                AddOptionRow(root, "Difficulty", DifficultyNames, (int)(condition.Difficulty ?? CampaignDifficulty.Standard), selected =>
                    commit(condition with { Difficulty = DifficultyTiers[Math.Clamp(selected, 0, 3)] }));
                break;
        }
    }

    private void BuildChoiceOptionsEditor(
        VBoxContainer root,
        IReadOnlyList<StoryChoiceOption>? options,
        Action<IReadOnlyList<StoryChoiceOption>?> commit)
    {
        root.AddChild(Section("CHOICE OPTIONS (structured)"));
        var list = options?.ToList() ?? new List<StoryChoiceOption>();
        for (var i = 0; i < list.Count; i++)
        {
            var index = i;
            var option = list[i];
            var card = CardPanel();
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 2);
            card.AddChild(box);
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 3);
            head.AddChild(HearthlineUi.Label(_palette, _fonts, option.Id, 9, _palette.GoldBright, mono: true));
            var remove = MakeButton("×", () =>
            {
                var next = list.ToList();
                if (index >= 0 && index < next.Count)
                {
                    next.RemoveAt(index);
                }

                commit(next);
            }, danger: true, fontSize: 10);
            remove.CustomMinimumSize = new Vector2(22, 20);
            head.AddChild(remove);
            box.AddChild(head);
            void CommitChoice(Func<StoryChoiceOption, StoryChoiceOption> update)
            {
                var next = list.ToList();
                if (index < 0 || index >= next.Count)
                {
                    return;
                }

                next[index] = update(next[index]);
                commit(next);
            }

            box.AddChild(MakeLineEdit(option.Label, v => CommitChoice(o => o with { Label = v }), "label"));
            box.AddChild(MakeLineEdit(option.Description ?? string.Empty, v => CommitChoice(o => o with { Description = NullIfEmpty(v) }), "description"));
            var varName = option.SetVariable?.VariableName ?? string.Empty;
            var varValue = option.SetVariable?.Value ?? 0;
            box.AddChild(MakeLineEdit(varName, v => CommitChoice(o => o with
            {
                SetVariable = NullIfEmpty(v) is null ? null : new StoryVariableAssignment(v.Trim(), varValue)
            }), "setVariable name"));
            box.AddChild(MakeLineEdit(option.SetCampaignFlag?.FlagName ?? string.Empty, v => CommitChoice(o => o with
            {
                SetCampaignFlag = NullIfEmpty(v) is null ? null : new StoryFlagAssignment(v.Trim(), option.SetCampaignFlag?.Value ?? 1)
            }), "setCampaignFlag name"));
            var sequenceItems = SequencePickerItems();
            box.AddChild(MakeOption(sequenceItems, IndexOrZero(option.JumpToSequenceId, sequenceItems), selected =>
                CommitChoice(o => o with { JumpToSequenceId = ValueOrNull(sequenceItems, selected) })));
            root.AddChild(card);
        }

        root.AddChild(GridButton("+ OPTION", () =>
        {
            var next = list.ToList();
            var id = UniqueId("option", next.Select(item => item.Id));
            next.Add(new StoryChoiceOption(id, id));
            commit(next);
        }, height: 22));
    }

    private void MutateCameraShot(string id, Func<CameraShotDefinition, CameraShotDefinition> update)
    {
        var current = _session!.Document.CameraShots.FirstOrDefault(item => item.Id == id);
        if (current is null)
        {
            return;
        }

        _session.UpsertCameraShot(update(current));
        NotifyDocument(MapEditorChangeKind.CameraShots | MapEditorChangeKind.Story);
    }

    private void BuildTargetEditor(
        VBoxContainer root,
        string label,
        StoryCameraTarget? target,
        Action<StoryCameraTarget?> commit)
    {
        root.AddChild(Section(label.ToUpperInvariant()));
        var kind = target?.Kind ?? StoryCameraTargetKind.Point;
        var hasTarget = target is not null;
        root.AddChild(MakeCheck($"{label} enabled", hasTarget, value =>
        {
            if (!value)
            {
                commit(null);
            }
            else
            {
                commit(new StoryCameraTarget(StoryCameraTargetKind.Point, Point: new Vec2(0f, 0f)));
            }
        }));
        if (target is null)
        {
            return;
        }

        AddOptionRow(root, "Kind", TargetKindNames, (int)target.Kind, selected =>
            commit(target with { Kind = (StoryCameraTargetKind)Math.Clamp(selected, 0, 4) }));
        switch (target.Kind)
        {
            case StoryCameraTargetKind.Unit:
                AddLineRow(root, "Unit/Tag", target.UnitId ?? string.Empty, value =>
                    commit(target with { UnitId = NullIfEmpty(value) }), "unit id or tag");
                break;
            case StoryCameraTargetKind.Tag:
                AddLineRow(root, "Tag", target.Tag ?? string.Empty, value =>
                    commit(target with { Tag = NullIfEmpty(value) }));
                break;
            case StoryCameraTargetKind.Area:
            {
                var areaItems = AreaPickerItems();
                AddOptionRow(root, "Area", areaItems, IndexOrZero(target.AreaId, areaItems), selected =>
                    commit(target with { AreaId = ValueOrNull(areaItems, selected) }));
                break;
            }
            case StoryCameraTargetKind.Prop:
            {
                var propItems = WithNone(_session!.Document.Props.Select(prop => prop.Id).ToArray());
                AddOptionRow(root, "Prop", propItems, IndexOrZero(target.PropId, propItems), selected =>
                    commit(target with { PropId = ValueOrNull(propItems, selected) }));
                break;
            }
            case StoryCameraTargetKind.Point:
                AddPositionFields(root, target.Point, point =>
                    commit(target with { Point = point ?? new Vec2(0f, 0f) }));
                break;
        }
    }

    private void BuildCameraShotInspector(CameraShotDefinition shot)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Shot id: {shot.Id}"));
        AddLineRow(root, "Name", shot.Name, value =>
            MutateCameraShot(shot.Id, item => item with { Name = value }));
        AddOptionRow(root, "Mode", CameraModeNames, (int)shot.Mode, selected =>
            MutateCameraShot(shot.Id, item => item with { Mode = (CameraShotMode)Math.Clamp(selected, 0, CameraModeNames.Length - 1) }));
        BuildTargetEditor(root, "Target", shot.Target, target =>
            MutateCameraShot(shot.Id, item => item with { Target = target }));
        BuildTargetEditor(root, "Look At", shot.LookAt, target =>
            MutateCameraShot(shot.Id, item => item with { LookAt = target }));

        root.AddChild(LabeledRow("Yaw", MakeSpin(-360, 360, 1, shot.Yaw ?? 35f, value =>
            MutateCameraShot(shot.Id, item => item with { Yaw = (float)value }))));
        root.AddChild(LabeledRow("Pitch", MakeSpin(-89, 89, 1, shot.Pitch ?? -30f, value =>
            MutateCameraShot(shot.Id, item => item with { Pitch = (float)value }))));
        root.AddChild(LabeledRow("Roll", MakeSpin(-180, 180, 1, shot.Roll ?? 0f, value =>
            MutateCameraShot(shot.Id, item => item with { Roll = (float)value }))));
        root.AddChild(LabeledRow("Distance", MakeSpin(0, 100, 0.5, shot.Distance ?? 10f, value =>
            MutateCameraShot(shot.Id, item => item with { Distance = (float)value }))));
        var offset = shot.Offset ?? new Vec3(0f, 0f, 0f);
        var offsetRow = new HBoxContainer();
        offsetRow.AddThemeConstantOverride("separation", 2);
        offsetRow.AddChild(MakeSpin(-50, 50, 0.25, offset.X, v =>
            MutateCameraShot(shot.Id, item => item with { Offset = (item.Offset ?? new Vec3()) with { X = (float)v } })));
        offsetRow.AddChild(MakeSpin(-50, 50, 0.25, offset.Y, v =>
            MutateCameraShot(shot.Id, item => item with { Offset = (item.Offset ?? new Vec3()) with { Y = (float)v } })));
        offsetRow.AddChild(MakeSpin(-50, 50, 0.25, offset.Z, v =>
            MutateCameraShot(shot.Id, item => item with { Offset = (item.Offset ?? new Vec3()) with { Z = (float)v } })));
        root.AddChild(LabeledRow("Offset", offsetRow));
        root.AddChild(LabeledRow("EyeRatio", MakeSpin(0.05, 2, 0.02, shot.EyeHeightRatio, value =>
            MutateCameraShot(shot.Id, item => item with { EyeHeightRatio = (float)value }))));
        root.AddChild(LabeledRow("Eye Ovr", MakeSpin(0, 20, 0.1, shot.EyeHeightOverride ?? 0f, value =>
            MutateCameraShot(shot.Id, item => item with { EyeHeightOverride = value > 0 ? (float)value : null }))));
        root.AddChild(LabeledRow("Fwd Off", MakeSpin(-2, 4, 0.02, shot.ForwardOffset, value =>
            MutateCameraShot(shot.Id, item => item with { ForwardOffset = (float)value }))));
        root.AddChild(LabeledRow("FOV", MakeSpin(10, 120, 1, shot.Fov ?? 55f, value =>
            MutateCameraShot(shot.Id, item => item with { Fov = (float)value }))));
        root.AddChild(LabeledRow("Duration", MakeSpin(0, 20000, 5, shot.DurationTicks, value =>
            MutateCameraShot(shot.Id, item => item with { DurationTicks = (int)value }))));
        root.AddChild(LabeledRow("Blend", MakeSpin(0, 500, 1, shot.BlendTicks, value =>
            MutateCameraShot(shot.Id, item => item with { BlendTicks = (int)value }))));
        AddOptionRow(root, "Ease", EaseNames, (int)shot.Ease, selected =>
            MutateCameraShot(shot.Id, item => item with { Ease = (CameraEase)Math.Clamp(selected, 0, 2) }));
        root.AddChild(MakeCheck("Follow", shot.Follow, value => MutateCameraShot(shot.Id, item => item with { Follow = value })));
        root.AddChild(MakeCheck("Shake", shot.Shake, value => MutateCameraShot(shot.Id, item => item with { Shake = value })));
        root.AddChild(MakeCheck("Ignore Fog", shot.IgnoreFog, value => MutateCameraShot(shot.Id, item => item with { IgnoreFog = value })));
        root.AddChild(MakeCheck("Letterbox", shot.Letterbox, value => MutateCameraShot(shot.Id, item => item with { Letterbox = value })));
        root.AddChild(MakeCheck("Suppress HUD", shot.SuppressHud, value => MutateCameraShot(shot.Id, item => item with { SuppressHud = value })));
        root.AddChild(MakeCheck("PiP Inset", shot.PipInset, value => MutateCameraShot(shot.Id, item => item with { PipInset = value })));
        AddLineRow(root, "Dialogue", shot.DialogueAnchor ?? string.Empty, value =>
            MutateCameraShot(shot.Id, item => item with { DialogueAnchor = NullIfEmpty(value) }));
        var fallbackItems = ShotPickerItems();
        AddOptionRow(root, "Fallback", fallbackItems, IndexOrZero(shot.FallbackShotId, fallbackItems), selected =>
            MutateCameraShot(shot.Id, item => item with { FallbackShotId = ValueOrNull(fallbackItems, selected) }));

        root.AddChild(Section("KEYFRAMES"));
        root.AddChild(GridButton("+ ADD KEYFRAME", () =>
        {
            MutateCameraShot(shot.Id, item =>
            {
                var keys = (item.Keyframes ?? Array.Empty<CameraKeyframeDefinition>()).ToList();
                var t = keys.Count == 0 ? 0f : MathF.Min(1f, keys.Max(key => key.T) + 1f / (keys.Count + 1));
                var center = new Vec2(_session.Document.Width * 0.5f, _session.Document.Height * 0.5f);
                keys.Add(new CameraKeyframeDefinition(
                    t,
                    new Vec3(center.X + 8f, 7f, center.Y + 8f),
                    new Vec3(center.X, 0.5f, center.Y),
                    item.Fov ?? 55f,
                    item.Roll ?? 0f));
                return item with { Keyframes = keys };
            });
        }, height: 23));
        if (shot.Keyframes is { Count: > 0 })
        {
            for (var i = 0; i < shot.Keyframes.Count; i++)
            {
                var index = i;
                var key = shot.Keyframes[i];
                root.AddChild(GridButton($"KEY {i + 1} T={key.T:0.00}", () =>
                    SelectStoryItem(StorySelectionKind.CameraKeyframe, shot.Id, index), height: 22));
            }
        }

        root.AddChild(GridButton("DELETE SHOT", () =>
        {
            _session.RemoveCameraShot(shot.Id);
            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.CameraShots | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildCameraKeyframeInspector(CameraShotDefinition shot, int index)
    {
        var root = _inspectorHost!;
        var key = shot.Keyframes![index];
        root.AddChild(Hint($"Shot {shot.Id} · keyframe {index + 1}/{shot.Keyframes!.Count}"));
        void Commit(Func<CameraKeyframeDefinition, CameraKeyframeDefinition> update)
        {
            MutateCameraShot(shot.Id, item =>
            {
                var keys = (item.Keyframes ?? Array.Empty<CameraKeyframeDefinition>()).ToList();
                if (index >= 0 && index < keys.Count)
                {
                    keys[index] = update(keys[index]);
                }

                return item with { Keyframes = keys };
            });
        }

        root.AddChild(LabeledRow("T", MakeSpin(0, 1, 0.01, key.T, value => Commit(k => k with { T = (float)value }))));
        var posRow = new HBoxContainer();
        posRow.AddThemeConstantOverride("separation", 2);
        posRow.AddChild(MakeSpin(-256, 256, 0.25, key.Position.X, value => Commit(k => k with { Position = k.Position with { X = (float)value } })));
        posRow.AddChild(MakeSpin(-20, 80, 0.25, key.Position.Y, value => Commit(k => k with { Position = k.Position with { Y = (float)value } })));
        posRow.AddChild(MakeSpin(-256, 256, 0.25, key.Position.Z, value => Commit(k => k with { Position = k.Position with { Z = (float)value } })));
        root.AddChild(LabeledRow("Position", posRow));
        var lookRow = new HBoxContainer();
        lookRow.AddThemeConstantOverride("separation", 2);
        lookRow.AddChild(MakeSpin(-256, 256, 0.25, key.LookAt.X, value => Commit(k => k with { LookAt = k.LookAt with { X = (float)value } })));
        lookRow.AddChild(MakeSpin(-20, 80, 0.25, key.LookAt.Y, value => Commit(k => k with { LookAt = k.LookAt with { Y = (float)value } })));
        lookRow.AddChild(MakeSpin(-256, 256, 0.25, key.LookAt.Z, value => Commit(k => k with { LookAt = k.LookAt with { Z = (float)value } })));
        root.AddChild(LabeledRow("LookAt", lookRow));
        root.AddChild(LabeledRow("FOV", MakeSpin(10, 120, 1, key.Fov, value => Commit(k => k with { Fov = (float)value }))));
        root.AddChild(LabeledRow("Roll", MakeSpin(-180, 180, 1, key.Roll, value => Commit(k => k with { Roll = (float)value }))));
        root.AddChild(GridButton("DELETE KEYFRAME", () =>
        {
            MutateCameraShot(shot.Id, item =>
            {
                var keys = (item.Keyframes ?? Array.Empty<CameraKeyframeDefinition>()).ToList();
                if (index >= 0 && index < keys.Count)
                {
                    keys.RemoveAt(index);
                }

                return item with { Keyframes = keys };
            });
            _storySelection = new StorySelection(StorySelectionKind.CameraShot, shot.Id);
        }, danger: true, height: 24));
    }

    private void BuildPropInspector(MapPropDefinition prop)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Prop id: {prop.Id}"));
        var kindItems = PropKindOptions;
        var kindIndex = IndexOrZero(prop.PropKind, kindItems);
        AddOptionRow(root, "Prop Kind", kindItems, kindIndex, selected =>
        {
            _session!.UpsertNarrativeProp(prop with { PropKind = kindItems[selected] });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        });
        AddLineRow(root, "Kind (raw)", prop.PropKind, value =>
        {
            _session!.UpsertNarrativeProp(prop with { PropKind = value.Trim() });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        });
        var posRow = new HBoxContainer();
        posRow.AddThemeConstantOverride("separation", 3);
        posRow.AddChild(MakeSpin(0, 256, 0.5, prop.Position.X, value =>
        {
            _session!.UpsertNarrativeProp(prop with { Position = new Vec2((float)value, prop.Position.Y) });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        }));
        posRow.AddChild(MakeSpin(0, 256, 0.5, prop.Position.Y, value =>
        {
            _session!.UpsertNarrativeProp(prop with { Position = new Vec2(prop.Position.X, (float)value) });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        }));
        root.AddChild(LabeledRow("Position", posRow));
        root.AddChild(LabeledRow("Yaw", MakeSpin(-360, 360, 5, prop.YawDeg, value =>
        {
            _session!.UpsertNarrativeProp(prop with { YawDeg = (float)value });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        })));
        root.AddChild(LabeledRow("Scale", MakeSpin(0.1, 10, 0.1, prop.Scale, value =>
        {
            _session!.UpsertNarrativeProp(prop with { Scale = (float)value });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        })));
        root.AddChild(MakeCheck("Blocking", prop.Blocking, value =>
        {
            _session!.UpsertNarrativeProp(prop with { Blocking = value });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        }));
        AddLineRow(root, "Tag", prop.Tag ?? string.Empty, value =>
        {
            _session!.UpsertNarrativeProp(prop with { Tag = NullIfEmpty(value) });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        });
        AddLineRow(root, "Label", prop.Label ?? string.Empty, value =>
        {
            _session!.UpsertNarrativeProp(prop with { Label = NullIfEmpty(value) });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        });
        AddLineRow(root, "Glow", prop.GlowColor ?? string.Empty, value =>
        {
            _session!.UpsertNarrativeProp(prop with { GlowColor = NullIfEmpty(value) });
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        }, "#f5c45b");
        root.AddChild(GridButton("DELETE PROP", () =>
        {
            _session!.RemoveNarrativeProp(prop.Id);
            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildQuietZoneInspector(QuietZoneDefinition zone)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Quiet zone id: {zone.Id}"));
        AddLineRow(root, "Name", zone.Name, value =>
        {
            _session!.UpsertQuietZone(zone with { Name = value });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        });
        AddOptionRow(root, "Shape", new[] { "Rect", "Circle" }, (int)zone.Shape, selected =>
        {
            _session!.UpsertQuietZone(zone with { Shape = (MapAreaShape)Math.Clamp(selected, 0, 1) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        });
        var centerRow = new HBoxContainer();
        centerRow.AddThemeConstantOverride("separation", 3);
        centerRow.AddChild(MakeSpin(0, 256, 0.5, zone.Center.X, value =>
        {
            _session!.UpsertQuietZone(zone with { Center = new Vec2((float)value, zone.Center.Y) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }));
        centerRow.AddChild(MakeSpin(0, 256, 0.5, zone.Center.Y, value =>
        {
            _session!.UpsertQuietZone(zone with { Center = new Vec2(zone.Center.X, (float)value) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }));
        root.AddChild(LabeledRow("Center", centerRow));
        root.AddChild(LabeledRow("Radius", MakeSpin(0.5, 64, 0.5, zone.Radius, value =>
        {
            _session!.UpsertQuietZone(zone with { Radius = (float)value });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        })));
        var minRow = new HBoxContainer();
        minRow.AddThemeConstantOverride("separation", 3);
        minRow.AddChild(MakeSpin(0, 256, 0.5, zone.Min.X, value =>
        {
            _session!.UpsertQuietZone(zone with { Min = new Vec2((float)value, zone.Min.Y) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }));
        minRow.AddChild(MakeSpin(0, 256, 0.5, zone.Min.Y, value =>
        {
            _session!.UpsertQuietZone(zone with { Min = new Vec2(zone.Min.X, (float)value) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }));
        root.AddChild(LabeledRow("Min", minRow));
        var maxRow = new HBoxContainer();
        maxRow.AddThemeConstantOverride("separation", 3);
        maxRow.AddChild(MakeSpin(0, 256, 0.5, zone.Max.X, value =>
        {
            _session!.UpsertQuietZone(zone with { Max = new Vec2((float)value, zone.Max.Y) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }));
        maxRow.AddChild(MakeSpin(0, 256, 0.5, zone.Max.Y, value =>
        {
            _session!.UpsertQuietZone(zone with { Max = new Vec2(zone.Max.X, (float)value) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }));
        root.AddChild(LabeledRow("Max", maxRow));
        root.AddChild(MakeCheck("Enabled Initially", zone.EnabledInitially, value =>
        {
            _session!.UpsertQuietZone(zone with { EnabledInitially = value });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }));
        AddOptionRow(root, "Effect", QuietEffectNames, (int)zone.Effect, selected =>
        {
            _session!.UpsertQuietZone(zone with { Effect = (QuietZoneEffect)Math.Clamp(selected, 0, 3) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        });
        root.AddChild(LabeledRow("Severity", MakeSpin(0, 1, 0.05, zone.Severity, value =>
        {
            _session!.UpsertQuietZone(zone with { Severity = (float)value });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        })));
        root.AddChild(LabeledRow("Expand/t", MakeSpin(0, 2, 0.005, zone.ExpandPerTick, value =>
        {
            _session!.UpsertQuietZone(zone with { ExpandPerTick = (float)value });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        })));
        root.AddChild(LabeledRow("MaxRadius", MakeSpin(0, 128, 0.5, zone.MaxRadius ?? 0f, value =>
        {
            _session!.UpsertQuietZone(zone with { MaxRadius = value > 0 ? (float)value : null });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        })));
        AddLineRow(root, "AnchorTag", zone.AnchorTag ?? string.Empty, value =>
        {
            _session!.UpsertQuietZone(zone with { AnchorTag = NullIfEmpty(value) });
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        });
        root.AddChild(GridButton("DELETE QUIET ZONE", () =>
        {
            _session!.RemoveQuietZone(zone.Id);
            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildBarkInspector(StoryBarkDefinition bark)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Bark id: {bark.Id}"));
        AddOptionRow(root, "Event", BarkEventNames, Array.IndexOf(BarkEventKinds, bark.EventKind), selected =>
        {
            _session!.UpsertStoryBark(bark with { EventKind = BarkEventKinds[Math.Clamp(selected, 0, BarkEventKinds.Length - 1)] });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        });
        AddLineRow(root, "Speaker", bark.Speaker, value =>
        {
            _session!.UpsertStoryBark(bark with { Speaker = value });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        });
        AddLineRow(root, "Text", bark.Text, value =>
        {
            _session!.UpsertStoryBark(bark with { Text = value });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        });
        AddLineRow(root, "Filter", bark.TargetFilter ?? string.Empty, value =>
        {
            _session!.UpsertStoryBark(bark with { TargetFilter = NullIfEmpty(value) });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        });
        var visualItems = new[] { "(none)" }.Concat(CanonicalPortraitIds.Concat(RaceFallbackPortraits).Concat(FlipbookIds())).ToArray();
        AddOptionRow(root, "Portrait/Flip", visualItems, IndexOrZero(bark.PortraitOrFlipbookId, visualItems), selected =>
        {
            _session!.UpsertStoryBark(bark with { PortraitOrFlipbookId = ValueOrNull(visualItems, selected) });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        });
        AddLineRow(root, "Visual Id", bark.PortraitOrFlipbookId ?? string.Empty, value =>
        {
            _session!.UpsertStoryBark(bark with { PortraitOrFlipbookId = NullIfEmpty(value) });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        });
        root.AddChild(LabeledRow("Duration", MakeSpin(1, 2000, 5, bark.DurationTicks, value =>
        {
            _session!.UpsertStoryBark(bark with { DurationTicks = (int)value });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        })));
        root.AddChild(LabeledRow("Cooldown", MakeSpin(0, 10000, 10, bark.CooldownTicks, value =>
        {
            _session!.UpsertStoryBark(bark with { CooldownTicks = (int)value });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        })));
        root.AddChild(LabeledRow("Max Plays", MakeSpin(0, 99, 1, bark.MaxPlays, value =>
        {
            _session!.UpsertStoryBark(bark with { MaxPlays = (int)value });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        })));
        root.AddChild(Hint("Flipbook preview: " + (string.IsNullOrWhiteSpace(bark.PortraitOrFlipbookId)
            ? "auto-resolve from speaker"
            : bark.PortraitOrFlipbookId)));
        BuildConditionEditor(root, bark.Condition, condition =>
        {
            _session!.UpsertStoryBark(bark with { Condition = condition });
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        });
        root.AddChild(GridButton("DELETE BARK", () =>
        {
            _session!.RemoveStoryBark(bark.Id);
            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Barks | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildCastInspector(CampaignStoryCastMember member, int index)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Cast speaker: {member.Id}"));
        var flipbooks = FlipbookIds();
        var visualItems = new[] { "(none)" }.Concat(CanonicalPortraitIds.Concat(RaceFallbackPortraits).Concat(flipbooks)).ToArray();
        AddOptionRow(root, "Visual", visualItems, IndexOrZero(member.PortraitId ?? member.FlipbookId, visualItems), selected =>
        {
            var value = ValueOrNull(visualItems, selected);
            CommitStory(story =>
            {
                var list = story.CastList.ToList();
                if (index >= 0 && index < list.Count)
                {
                    list[index] = list[index] with
                    {
                        PortraitId = value is not null && !flipbooks.Contains(value, StringComparer.Ordinal) ? value : null,
                        FlipbookId = value is not null && flipbooks.Contains(value, StringComparer.Ordinal) ? value : null
                    };
                }

                return story with { Cast = list };
            });
        });
        AddLineRow(root, "Display Name", member.DisplayName, value =>
        {
            CommitStory(story =>
            {
                var list = story.CastList.ToList();
                if (index >= 0 && index < list.Count) list[index] = list[index] with { DisplayName = value };
                return story with { Cast = list };
            });
        });
        AddLineRow(root, "Role", member.Role ?? string.Empty, value =>
        {
            CommitStory(story =>
            {
                var list = story.CastList.ToList();
                if (index >= 0 && index < list.Count) list[index] = list[index] with { Role = NullIfEmpty(value) };
                return story with { Cast = list };
            });
        });
    }

    private void BuildPreplacedUnitInspector(PreplacedUnitDefinition unit)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"{unit.Id} · {unit.UnitTypeId} (owner {unit.OwnerSlot})"));
        void Commit(Func<PreplacedUnitDefinition, PreplacedUnitDefinition> update)
        {
            _session!.UpsertPreplacedUnit(update(unit));
            NotifyDocument(MapEditorChangeKind.Entities | MapEditorChangeKind.Story);
        }

        AddLineRow(root, "DisplayName", unit.DisplayName ?? string.Empty, value =>
            Commit(item => item with { DisplayName = NullIfEmpty(value) }));
        AddOptionRow(root, "Story Role", StoryRoleNames, IndexOrZero(unit.StoryRole?.ToString(), new[] { "(none)", "Hero", "Guest", "Boss", "Escort", "QuietAnomaly" }), selected =>
            Commit(item => item with
            {
                StoryRole = selected <= 0 ? null : (StoryUnitRole)(selected - 1)
            }));
        root.AddChild(MakeCheck("Invulnerable", unit.Invulnerable, value =>
            Commit(item => item with { Invulnerable = value })));
        var reviveItems = new[] { "(none)", "fail_mission", "retreat_and_recover", "bleedout_rescue" };
        AddOptionRow(root, "Revive", reviveItems, IndexOrZero(unit.RevivePolicy?.ToString(), new[] { "(none)", "FailMission", "RetreatAndRecover", "BleedoutRescue" }), selected =>
            Commit(item => item with
            {
                RevivePolicy = selected <= 0 ? null : (StoryRevivePolicy)Math.Clamp(selected - 1, 0, 2)
            }));
        root.AddChild(LabeledRow("Facing°", MakeSpin(-360, 360, 5, unit.FacingDeg, value =>
            Commit(item => item with { FacingDeg = (float)value }))));
        var posRow = new HBoxContainer();
        posRow.AddThemeConstantOverride("separation", 3);
        posRow.AddChild(MakeSpin(0, 256, 0.5, unit.Position.X, value =>
            Commit(item => item with { Position = new Vec2((float)value, item.Position.Y) })));
        posRow.AddChild(MakeSpin(0, 256, 0.5, unit.Position.Y, value =>
            Commit(item => item with { Position = new Vec2(item.Position.X, (float)value) })));
        root.AddChild(LabeledRow("Position", posRow));
        AddLineRow(root, "Tag", unit.Tag ?? string.Empty, value =>
            Commit(item => item with { Tag = NullIfEmpty(value) }));
        root.AddChild(LabeledRow("HP Mult", MakeSpin(0.1, 50, 0.1, unit.HpMultiplier, value =>
            Commit(item => item with { HpMultiplier = (float)value }))));
        root.AddChild(LabeledRow("DMG Mult", MakeSpin(0.1, 50, 0.1, unit.DamageMultiplier, value =>
            Commit(item => item with { DamageMultiplier = (float)value }))));

        root.AddChild(Section("BOSS PHASES"));
        var phases = unit.BossPhases?.ToList() ?? new List<BossPhaseDefinition>();
        for (var i = 0; i < phases.Count; i++)
        {
            var index = i;
            var phase = phases[i];
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 3);
            row.AddChild(MakeLineEdit(phase.Name, value =>
            {
                var next = (unit.BossPhases ?? Array.Empty<BossPhaseDefinition>()).ToList();
                if (index < next.Count) next[index] = next[index] with { Name = value };
                Commit(item => item with { BossPhases = next });
            }, "phase name"));
            row.AddChild(MakeSpin(0, 100, 1, phase.HealthPercentThreshold, value =>
            {
                var next = (unit.BossPhases ?? Array.Empty<BossPhaseDefinition>()).ToList();
                if (index < next.Count) next[index] = next[index] with { HealthPercentThreshold = (float)value };
                Commit(item => item with { BossPhases = next });
            }));
            var remove = MakeButton("×", () =>
            {
                var next = (unit.BossPhases ?? Array.Empty<BossPhaseDefinition>()).ToList();
                if (index >= 0 && index < next.Count) next.RemoveAt(index);
                Commit(item => item with { BossPhases = next });
            }, danger: true, fontSize: 10);
            remove.CustomMinimumSize = new Vector2(22, 22);
            row.AddChild(remove);
            root.AddChild(row);
        }

        root.AddChild(GridButton("+ BOSS PHASE", () =>
        {
            var next = (unit.BossPhases ?? Array.Empty<BossPhaseDefinition>()).ToList();
            next.Add(new BossPhaseDefinition($"Phase {next.Count + 1}", MathF.Max(1f, 75f - next.Count * 25f)));
            Commit(item => item with { BossPhases = next });
        }, height: 22));
    }

    private void BuildDoctrineInspector(CampaignDoctrineDefinition doctrine)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Doctrine id: {doctrine.Id}"));
        void Commit(Func<CampaignDoctrineDefinition, CampaignDoctrineDefinition> update)
        {
            _session!.UpsertCampaignDoctrine(update(doctrine));
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }

        var races = RacePickerItems(false);
        AddOptionRow(root, "Race", races, IndexOrZero(doctrine.RaceId, races, 1), selected =>
            Commit(item => item with { RaceId = races[selected] }));
        root.AddChild(LabeledRow("Tier", MakeSpin(1, 6, 1, doctrine.Tier, value =>
            Commit(item => item with { Tier = (int)value }))));
        AddLineRow(root, "Name", doctrine.Name, value => Commit(item => item with { Name = value }));
        AddLineRow(root, "Description", doctrine.Description, value => Commit(item => item with { Description = value }));
        AddLineRow(root, "Unlock", doctrine.UnlockCriteria ?? string.Empty, value =>
            Commit(item => item with { UnlockCriteria = NullIfEmpty(value) }));
        root.AddChild(Section("PAIRED OPTIONS"));
        var options = doctrine.OptionList.ToList();
        for (var i = 0; i < options.Count; i++)
        {
            var index = i;
            var option = options[i];
            var card = CardPanel();
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 2);
            card.AddChild(box);
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 3);
            head.AddChild(HearthlineUi.Label(_palette, _fonts, option.Id, 9, _palette.GoldBright, mono: true));
            var remove = MakeButton("×", () =>
            {
                var next = doctrine.OptionList.ToList();
                if (index >= 0 && index < next.Count) next.RemoveAt(index);
                Commit(item => item with { Options = next });
            }, danger: true, fontSize: 10);
            remove.CustomMinimumSize = new Vector2(22, 20);
            head.AddChild(remove);
            box.AddChild(head);
            void CommitOption(Func<CampaignDoctrineOption, CampaignDoctrineOption> update)
            {
                var next = doctrine.OptionList.ToList();
                if (index < 0 || index >= next.Count) return;
                next[index] = update(next[index]);
                Commit(item => item with { Options = next });
            }

            box.AddChild(MakeLineEdit(option.Name, v => CommitOption(o => o with { Name = v }), "option name"));
            box.AddChild(MakeLineEdit(option.Description, v => CommitOption(o => o with { Description = v }), "description"));
            var modifierText = string.Join(",", option.Modifiers.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value.ToString("0.###", CultureInfo.InvariantCulture)}"));
            box.AddChild(MakeLineEdit(modifierText, v =>
            {
                var modifiers = new Dictionary<string, float>(StringComparer.Ordinal);
                foreach (var pair in SplitTokens(v))
                {
                    var split = pair.IndexOf('=');
                    if (split > 0 &&
                        float.TryParse(pair[(split + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
                    {
                        modifiers[pair[..split].Trim()] = amount;
                    }
                }

                CommitOption(o => o with { Modifiers = modifiers });
            }, "modifier=value, ..."));
            root.AddChild(card);
        }

        root.AddChild(GridButton("+ OPTION", () =>
        {
            var next = doctrine.OptionList.ToList();
            var id = UniqueId($"{doctrine.Id}_opt", next.Select(item => item.Id));
            next.Add(new CampaignDoctrineOption(id, id, "Option", new Dictionary<string, float>()));
            Commit(item => item with { Options = next });
        }, height: 22));
    }

    private void BuildManifestMissionInspector(CampaignManifestMission mission)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Mission node: {mission.Id}"));
        void Commit(Func<CampaignManifestMission, CampaignManifestMission> update)
        {
            _session!.UpsertCampaignMission(update(mission));
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }

        AddLineRow(root, "Map ID", mission.MapId, value => Commit(item => item with { MapId = value.Trim() }));
        AddLineRow(root, "Group", mission.Group, value => Commit(item => item with { Group = value.Trim() }));
        AddLineRow(root, "Act", mission.Act, value => Commit(item => item with { Act = value.Trim() }));
        root.AddChild(LabeledRow("Order", MakeSpin(0, 999, 1, mission.Order, value => Commit(item => item with { Order = (int)value }))));
        var races = RacePickerItems(false);
        AddOptionRow(root, "Race", races, IndexOrZero(mission.Race, races, 1), selected => Commit(item => item with { Race = races[selected] }));
        AddLineRow(root, "Requires", JoinList(mission.RequiresMissions), value => Commit(item => item with { RequiresMissions = ParseList(value) }));
        root.AddChild(MakeCheck("Unlocked by Default", mission.UnlockedByDefault, value => Commit(item => item with { UnlockedByDefault = value })));
        root.AddChild(GridButton("DELETE MISSION NODE", () =>
        {
            var manifest = _session!.CampaignManifest;
            if (manifest is not null)
            {
                _session.SetCampaignManifest(manifest with
                {
                    Missions = (manifest.Missions ?? Array.Empty<CampaignManifestMission>()).Where(item => item.Id != mission.Id).ToArray()
                });
            }

            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildManifestIntermissionInspector(CampaignIntermissionDefinition intermission)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Intermission: {intermission.Id}"));
        void Commit(Func<CampaignIntermissionDefinition, CampaignIntermissionDefinition> update)
        {
            _session!.UpsertCampaignIntermission(update(intermission));
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }

        var races = RacePickerItems(false);
        AddOptionRow(root, "Race", races, IndexOrZero(intermission.RaceId, races, 1), selected => Commit(item => item with { RaceId = races[selected] }));
        AddLineRow(root, "Title", intermission.Title, value => Commit(item => item with { Title = value }));
        AddLineRow(root, "Conversations", JoinList(intermission.ConversationIds), value =>
            Commit(item => item with { ConversationIds = ParseList(value) }));
        BuildConditionEditor(root, intermission.Condition, condition => Commit(item => item with { Condition = condition }));
        root.AddChild(GridButton("DELETE INTERMISSION", () =>
        {
            var manifest = _session!.CampaignManifest;
            if (manifest is not null)
            {
                _session.SetCampaignManifest(manifest with
                {
                    Intermissions = (manifest.Intermissions ?? Array.Empty<CampaignIntermissionDefinition>())
                        .Where(item => item.Id != intermission.Id).ToArray()
                });
            }

            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildManifestDifficultyInspector(CampaignDifficultyPreset preset)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Difficulty preset: {preset.Id}"));
        void Commit(Func<CampaignDifficultyPreset, CampaignDifficultyPreset> update)
        {
            var manifest = _session!.CampaignManifest;
            if (manifest is null)
            {
                return;
            }

            var list = (manifest.Difficulties ?? Array.Empty<CampaignDifficultyPreset>()).ToList();
            var index = list.FindIndex(item => item.Id == preset.Id);
            if (index >= 0)
            {
                list[index] = update(list[index]);
            }

            _session.SetCampaignManifest(manifest with { Difficulties = list.ToArray() });
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }

        AddLineRow(root, "Name", preset.Name, value => Commit(item => item with { Name = value }));
        root.AddChild(LabeledRow("Wave", MakeSpin(0.1, 5, 0.05, preset.WaveIntervalMultiplier, value =>
            Commit(item => item with { WaveIntervalMultiplier = (float)value }))));
        root.AddChild(LabeledRow("E-HP", MakeSpin(0.1, 5, 0.05, preset.EnemyHpMultiplier, value =>
            Commit(item => item with { EnemyHpMultiplier = (float)value }))));
        root.AddChild(LabeledRow("E-DMG", MakeSpin(0.1, 5, 0.05, preset.EnemyDamageMultiplier, value =>
            Commit(item => item with { EnemyDamageMultiplier = (float)value }))));
        root.AddChild(LabeledRow("Bonus", MakeSpin(0.1, 5, 0.05, preset.BonusTimerMultiplier, value =>
            Commit(item => item with { BonusTimerMultiplier = (float)value }))));
        root.AddChild(LabeledRow("Hero", MakeSpin(0.1, 5, 0.05, preset.HeroDurabilityMultiplier, value =>
            Commit(item => item with { HeroDurabilityMultiplier = (float)value }))));
        root.AddChild(GridButton("DELETE PRESET", () =>
        {
            var manifest = _session!.CampaignManifest;
            if (manifest is not null)
            {
                _session.SetCampaignManifest(manifest with
                {
                    Difficulties = (manifest.Difficulties ?? Array.Empty<CampaignDifficultyPreset>())
                        .Where(item => item.Id != preset.Id).ToArray()
                });
            }

            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildManifestTrialInspector(CampaignTrialDefinition trial)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Curator's Trial: {trial.Id}"));
        void Commit(Func<CampaignTrialDefinition, CampaignTrialDefinition> update)
        {
            var manifest = _session!.CampaignManifest;
            if (manifest is null)
            {
                return;
            }

            var list = (manifest.Trials ?? Array.Empty<CampaignTrialDefinition>()).ToList();
            var index = list.FindIndex(item => item.Id == trial.Id);
            if (index >= 0)
            {
                list[index] = update(list[index]);
            }

            _session.SetCampaignManifest(manifest with { Trials = list.ToArray() });
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }

        AddLineRow(root, "Name", trial.Name, value => Commit(item => item with { Name = value }));
        AddLineRow(root, "Description", trial.Description, value => Commit(item => item with { Description = value }));
        AddLineRow(root, "Unlock", trial.UnlockRequirement ?? string.Empty, value => Commit(item => item with { UnlockRequirement = NullIfEmpty(value) }));
        var mutatorText = string.Join("; ", (trial.Mutators ?? Array.Empty<CampaignTrialMutator>())
            .Select(mutator => $"{mutator.Kind}:{mutator.Amount.ToString("0.###", CultureInfo.InvariantCulture)}"));
        AddLineRow(root, "Mutators", mutatorText, value =>
        {
            var mutators = new List<CampaignTrialMutator>();
            foreach (var entry in SplitTokens(value))
            {
                var parts = entry.Split(':', 2, StringSplitOptions.TrimEntries);
                if (parts.Length == 2 &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
                {
                    mutators.Add(new CampaignTrialMutator(parts[0], amount));
                }
            }

            Commit(item => item with { Mutators = mutators });
        }, "kind:amount; kind:amount");
        root.AddChild(GridButton("DELETE TRIAL", () =>
        {
            var manifest = _session!.CampaignManifest;
            if (manifest is not null)
            {
                _session.SetCampaignManifest(manifest with
                {
                    Trials = (manifest.Trials ?? Array.Empty<CampaignTrialDefinition>())
                        .Where(item => item.Id != trial.Id).ToArray()
                });
            }

            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildHingeEventInspector(HingeEventDefinition hinge)
    {
        var root = _inspectorHost!;
        root.AddChild(Hint($"Hinge Event: {hinge.Id}"));
        void Commit(Func<HingeEventDefinition, HingeEventDefinition> update)
        {
            _session!.UpsertCampaignHingeEvent(update(hinge));
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }

        AddLineRow(root, "Name", hinge.Name, value => Commit(item => item with { Name = value }));
        AddLineRow(root, "Description", hinge.Description ?? string.Empty, value => Commit(item => item with { Description = NullIfEmpty(value) }));
        AddLineRow(root, "Anchors", JoinList(hinge.SharedAnchors), value => Commit(item => item with { SharedAnchors = ParseList(value) }));
        var perspectiveText = string.Join("; ", (hinge.Perspectives ?? Array.Empty<HingeEventPerspective>())
            .Select(p => $"{p.MissionId}:{p.Race}:{p.Label ?? string.Empty}"));
        AddLineRow(root, "Perspectives", perspectiveText, value =>
        {
            var perspectives = new List<HingeEventPerspective>();
            foreach (var entry in SplitTokens(value))
            {
                var parts = entry.Split(':', 3, StringSplitOptions.TrimEntries);
                if (parts.Length >= 2 && parts[0].Length > 0)
                {
                    perspectives.Add(new HingeEventPerspective(parts[0], parts[1], parts.Length > 2 && parts[2].Length > 0 ? parts[2] : null));
                }
            }

            Commit(item => item with { Perspectives = perspectives });
        }, "missionId:race:label; ...");
        root.AddChild(GridButton("DELETE HINGE EVENT", () =>
        {
            var manifest = _session!.CampaignManifest;
            if (manifest is not null)
            {
                _session.SetCampaignManifest(manifest with
                {
                    HingeEvents = (manifest.HingeEvents ?? Array.Empty<HingeEventDefinition>())
                        .Where(item => item.Id != hinge.Id).ToArray()
                });
            }

            _storySelection = StorySelection.None;
            NotifyDocument(MapEditorChangeKind.Manifest | MapEditorChangeKind.Story);
        }, danger: true, height: 24));
    }

    private void BuildValidationIssueInspector()
    {
        var root = _inspectorHost!;
        if (_validation is null || _storySelection.Index < 0 || _storySelection.Index >= _validation.Issues.Count)
        {
            root.AddChild(Hint("Validation issue is no longer present. Re-run VALIDATE."));
            return;
        }

        var issue = _validation.Issues[_storySelection.Index];
        root.AddChild(HearthlineUi.Label(
            _palette,
            _fonts,
            $"{(issue.Severity == MapValidationSeverity.Error ? "ERROR" : "WARNING")} · {issue.Code}",
            11,
            issue.Severity == MapValidationSeverity.Error ? _palette.Danger : _palette.GoldBright,
            wrap: true));
        root.AddChild(Hint(issue.Message));
        if (issue.FocusPoint is Vec2 focus)
        {
            root.AddChild(Hint($"Focus: ({focus.X:0.0}, {focus.Y:0.0})"));
            root.AddChild(GridButton("FOCUS CAMERA", () => OnFocusWorld?.Invoke(focus), height: 24));
        }
        else
        {
            root.AddChild(Hint("No 3D focus point for this issue."));
        }
        root.AddChild(GridButton("CLEAR SELECTION", () =>
        {
            _storySelection = StorySelection.None;
            RefreshRightDock();
        }, height: 24));
    }

    // ---------------------------------------------------------------------
    // Complete typed trigger condition / task editors
    // ---------------------------------------------------------------------

    private PanelContainer BuildConditionCard(string triggerId, int index, TriggerConditionDefinition condition)
    {
        var panel = CardPanel();
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        panel.AddChild(box);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 4);
        head.AddChild(MakeOption(
            ConditionKindNames,
            (int)condition.Kind,
            selected => MutateCondition(triggerId, index, c => c with
            {
                Kind = (TriggerConditionKind)Math.Clamp(selected, 0, ConditionKindNames.Length - 1)
            }, soft: false)));
        var remove = MakeButton("×", () => RemoveCondition(triggerId, index), danger: true, fontSize: 11);
        remove.CustomMinimumSize = new Vector2(24, 24);
        head.AddChild(remove);
        box.AddChild(head);

        void Commit(Func<TriggerConditionDefinition, TriggerConditionDefinition> update, bool soft = true) =>
            MutateCondition(triggerId, index, update, soft);

        var ownerRow = new HBoxContainer();
        ownerRow.AddThemeConstantOverride("separation", 4);
        ownerRow.AddChild(MakeOption(OwnerTokens, Math.Max(0, Array.IndexOf(OwnerTokens, condition.Owner)), selected =>
            Commit(c => c with { Owner = OwnerTokens[Math.Clamp(selected, 0, OwnerTokens.Length - 1)] })));
        var operatorItems = OperatorTokens;
        operatorRowAdd(ownerRow, condition.Operator);
        box.AddChild(ownerRow);

        void operatorRowAdd(HBoxContainer row, ComparisonOperator op)
        {
            row.AddChild(MakeOption(operatorItems, Math.Clamp((int)op, 0, 5), selected =>
                Commit(c => c with { Operator = (ComparisonOperator)Math.Clamp(selected, 0, 5) })));
        }

        var areaItems = AreaPickerItems();
        var unitItems = WithNone(CatalogUnitIds());
        var buildingItems = WithNone(CatalogBuildingIds());
        var objectiveItems = ObjectivePickerItems();
        var sequenceItems = SequencePickerItems();
        var triggerItems = TriggerPickerItems();
        var quietItems = QuietZonePickerItems();
        var watchtowerItems = WithNone(_session!.Document.Watchtowers.Select(tower => tower.Id).ToArray());
        var destructibleItems = WithNone(_session.Document.Destructibles.Select(item => item.Id).ToArray());

        switch (condition.Kind)
        {
            case TriggerConditionKind.UnitInArea:
            case TriggerConditionKind.UnitCount:
            case TriggerConditionKind.BuildingInArea:
            case TriggerConditionKind.BuildingCount:
            {
                var isBuilding = condition.Kind is TriggerConditionKind.BuildingInArea or TriggerConditionKind.BuildingCount;
                AddOptionRow(box, "Area", areaItems, IndexOrZero(condition.AreaId, areaItems), selected =>
                    Commit(c => c with { AreaId = ValueOrNull(areaItems, selected) }));
                box.AddChild(BuildAreaPickerRow("Pick", areaItems, condition.AreaId, id => Commit(c => c with { AreaId = id }, soft: false)));
                if (isBuilding)
                {
                    AddOptionRow(box, "Building", buildingItems, IndexOrZero(condition.BuildingTypeId, buildingItems), selected =>
                        Commit(c => c with { BuildingTypeId = ValueOrNull(buildingItems, selected) }));
                }
                else
                {
                    AddOptionRow(box, "Unit", unitItems, IndexOrZero(condition.UnitTypeId, unitItems), selected =>
                        Commit(c => c with { UnitTypeId = ValueOrNull(unitItems, selected) }));
                    box.AddChild(MakeCheck("Exclude Echoes", condition.ExcludeEchoes, value => Commit(c => c with { ExcludeEchoes = value })));
                    box.AddChild(MakeCheck("Only Idle", condition.OnlyIdle, value => Commit(c => c with { OnlyIdle = value })));
                }

                AddLineRow(box, "Tag", condition.Tag ?? string.Empty, value => Commit(c => c with { Tag = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Count", MakeSpin(0, 10000, 1, condition.Count, value => Commit(c => c with { Count = (int)value }))));
                break;
            }
            case TriggerConditionKind.ElapsedTicks:
                box.AddChild(LabeledRow("Ticks", MakeSpin(0, 200000, 10, condition.Ticks, value => Commit(c => c with { Ticks = (int)value }))));
                break;
            case TriggerConditionKind.PlayerResources:
            {
                var resources = new[] { "loam", "lumen" };
                AddOptionRow(box, "Resource", resources, IndexOrZero(condition.ResourceKind ?? "loam", resources), selected =>
                    Commit(c => c with { ResourceKind = resources[selected] }));
                box.AddChild(LabeledRow("Amount", MakeSpin(0, 1000000, 10, condition.Amount, value => Commit(c => c with { Amount = (int)value }))));
                break;
            }
            case TriggerConditionKind.WatchtowerControlled:
                AddOptionRow(box, "Tower", watchtowerItems, IndexOrZero(condition.TargetId, watchtowerItems), selected =>
                    Commit(c => c with { TargetId = ValueOrNull(watchtowerItems, selected) }));
                break;
            case TriggerConditionKind.DestructibleDestroyed:
                AddOptionRow(box, "Destructible", destructibleItems, IndexOrZero(condition.TargetId, destructibleItems), selected =>
                    Commit(c => c with { TargetId = ValueOrNull(destructibleItems, selected) }));
                break;
            case TriggerConditionKind.VariableCompare:
                AddLineRow(box, "Variable", condition.VariableName ?? string.Empty, value => Commit(c => c with { VariableName = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Value", MakeSpin(-1000000, 1000000, 1, condition.Value, value => Commit(c => c with { Value = (int)value }))));
                break;
            case TriggerConditionKind.TriggerFired:
                AddOptionRow(box, "Trigger", triggerItems, IndexOrZero(condition.TargetId, triggerItems), selected =>
                    Commit(c => c with { TargetId = ValueOrNull(triggerItems, selected) }));
                box.AddChild(LabeledRow("Count", MakeSpin(1, 999, 1, condition.Count, value => Commit(c => c with { Count = (int)value }))));
                break;
            case TriggerConditionKind.ObjectiveState:
            {
                AddOptionRow(box, "Objective", objectiveItems, IndexOrZero(condition.TargetId, objectiveItems), selected =>
                    Commit(c => c with { TargetId = ValueOrNull(objectiveItems, selected) }));
                var states = new[] { "(any)", "locked", "active", "completed", "failed" };
                AddOptionRow(box, "State", states, IndexOrZero(condition.StateToken, states), selected =>
                    Commit(c => c with { StateToken = selected <= 0 ? null : states[selected] }));
                break;
            }
            case TriggerConditionKind.StorySequenceFinished:
                AddOptionRow(box, "Sequence", sequenceItems, IndexOrZero(condition.TargetId, sequenceItems), selected =>
                    Commit(c => c with { TargetId = ValueOrNull(sequenceItems, selected) }));
                box.AddChild(LabeledRow("Count", MakeSpin(1, 999, 1, condition.Count, value => Commit(c => c with { Count = (int)value }))));
                break;
            case TriggerConditionKind.UnitHealthPercentBelow:
                AddOptionRow(box, "Unit", unitItems, IndexOrZero(condition.UnitTypeId, unitItems), selected =>
                    Commit(c => c with { UnitTypeId = ValueOrNull(unitItems, selected) }));
                AddLineRow(box, "Tag", condition.Tag ?? string.Empty, value => Commit(c => c with { Tag = NullIfEmpty(value) }));
                box.AddChild(MakeCheck("Exclude Echoes", condition.ExcludeEchoes, value => Commit(c => c with { ExcludeEchoes = value })));
                box.AddChild(MakeCheck("Only Idle", condition.OnlyIdle, value => Commit(c => c with { OnlyIdle = value })));
                box.AddChild(LabeledRow("HP %", MakeSpin(1, 100, 1, condition.Amount > 0 ? condition.Amount : 50, value => Commit(c => c with { Amount = (int)value }))));
                box.AddChild(LabeledRow("Count", MakeSpin(1, 999, 1, condition.Count, value => Commit(c => c with { Count = (int)value }))));
                break;
            case TriggerConditionKind.UnitDead:
                AddOptionRow(box, "Unit", unitItems, IndexOrZero(condition.UnitTypeId, unitItems), selected =>
                    Commit(c => c with { UnitTypeId = ValueOrNull(unitItems, selected) }));
                AddLineRow(box, "Target/Tag", condition.TargetId ?? string.Empty, value => Commit(c => c with { TargetId = NullIfEmpty(value) }));
                AddLineRow(box, "Tag", condition.Tag ?? string.Empty, value => Commit(c => c with { Tag = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Count", MakeSpin(1, 999, 1, condition.Count, value => Commit(c => c with { Count = (int)value }))));
                break;
            case TriggerConditionKind.StoryChoiceSelected:
                AddLineRow(box, "Option/Var", condition.VariableName ?? string.Empty, value => Commit(c => c with { VariableName = NullIfEmpty(value) }));
                AddLineRow(box, "TargetId", condition.TargetId ?? string.Empty, value => Commit(c => c with { TargetId = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Value", MakeSpin(-1000000, 1000000, 1, condition.Value, value => Commit(c => c with { Value = (int)value }))));
                break;
            case TriggerConditionKind.CampaignFlagCompare:
                AddLineRow(box, "Flag", condition.VariableName ?? condition.TargetId ?? string.Empty, value => Commit(c => c with { VariableName = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Value", MakeSpin(-1000000, 1000000, 1, condition.Value, value => Commit(c => c with { Value = (int)value }))));
                break;
            case TriggerConditionKind.DifficultyCompare:
            {
                var difficulties = new[] { "(value)", "story", "standard", "veteran", "master" };
                AddOptionRow(box, "Difficulty", difficulties, IndexOrZero(condition.StateToken, difficulties), selected =>
                    Commit(c => c with { StateToken = selected <= 0 ? null : difficulties[selected] }));
                box.AddChild(LabeledRow("Value", MakeSpin(-1000000, 1000000, 1, condition.Value, value => Commit(c => c with { Value = (int)value }))));
                break;
            }
            case TriggerConditionKind.QuietZoneState:
            {
                AddOptionRow(box, "QuietZone", quietItems, IndexOrZero(condition.TargetId, quietItems), selected =>
                    Commit(c => c with { TargetId = ValueOrNull(quietItems, selected) }));
                var states = new[] { "(active)", "active", "enabled", "anchored", "expanded" };
                AddOptionRow(box, "State", states, IndexOrZero(condition.StateToken, states), selected =>
                    Commit(c => c with { StateToken = selected <= 0 ? null : states[selected] }));
                box.AddChild(LabeledRow("Severity%", MakeSpin(0, 100, 5, condition.Amount, value => Commit(c => c with { Amount = (int)value }))));
                break;
            }
        }

        box.AddChild(MakeCheck("NOT", condition.Negate, value => Commit(c => c with { Negate = value })));
        return panel;
    }

    private PanelContainer BuildTaskCard(string triggerId, int index, TriggerTaskDefinition task)
    {
        var panel = CardPanel();
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        panel.AddChild(box);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 4);
        head.AddChild(MakeOption(
            TaskKindNames,
            (int)task.Kind,
            selected => MutateTask(triggerId, index, t => t with
            {
                Kind = (TriggerTaskKind)Math.Clamp(selected, 0, TaskKindNames.Length - 1)
            }, soft: false)));
        var remove = MakeButton("×", () => RemoveTask(triggerId, index), danger: true, fontSize: 11);
        remove.CustomMinimumSize = new Vector2(24, 24);
        head.AddChild(remove);
        box.AddChild(head);

        void Commit(Func<TriggerTaskDefinition, TriggerTaskDefinition> update, bool soft = true) =>
            MutateTask(triggerId, index, update, soft);

        var ownerTokens = new[] { "all" }.Concat(OwnerTokens).ToArray();
        box.AddChild(MakeOption(ownerTokens, Math.Max(0, Array.IndexOf(ownerTokens, task.Owner)), selected =>
            Commit(t => t with { Owner = ownerTokens[Math.Clamp(selected, 0, ownerTokens.Length - 1)] })));

        var areaItems = AreaPickerItems();
        var unitItems = WithNone(CatalogUnitIds());
        var buildingItems = WithNone(CatalogBuildingIds());
        var objectiveItems = ObjectivePickerItems();
        var sequenceItems = SequencePickerItems();
        var shotItems = ShotPickerItems();
        var triggerItems = TriggerPickerItems();
        var quietItems = QuietZonePickerItems();
        var barkItems = WithNone(_session!.Document.StoryBarks.Select(bark => bark.Id).ToArray());

        void AddSourceTargetAreas()
        {
            box.AddChild(BuildAreaPickerRow("Src", areaItems, task.SourceAreaId, id => Commit(t => t with { SourceAreaId = id }, soft: false)));
            box.AddChild(BuildAreaPickerRow("Tgt", areaItems, task.TargetAreaId, id => Commit(t => t with { TargetAreaId = id }, soft: false)));
        }

        void AddSelectorFields()
        {
            AddOptionRow(box, "Unit", unitItems, IndexOrZero(task.UnitTypeId, unitItems), selected =>
                Commit(t => t with { UnitTypeId = ValueOrNull(unitItems, selected) }));
            AddLineRow(box, "Tag", task.Tag ?? string.Empty, value => Commit(t => t with { Tag = NullIfEmpty(value) }));
            box.AddChild(MakeCheck("Exclude Echoes", task.ExcludeEchoes, value => Commit(t => t with { ExcludeEchoes = value })));
            box.AddChild(MakeCheck("Only Idle", task.OnlyIdle, value => Commit(t => t with { OnlyIdle = value })));
            box.AddChild(LabeledRow("Lock Ticks", MakeSpin(0, 20000, 10, task.LockTicks, value => Commit(t => t with { LockTicks = (int)value }))));
        }

        void AddPositionRow(Vec2? current, Action<Vec2?> update)
        {
            var x = current?.X ?? 0f;
            var y = current?.Y ?? 0f;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 3);
            row.AddChild(MakeSpin(-256, 256, 0.5, x, value =>
            {
                var point = current ?? new Vec2(0f, 0f);
                update(new Vec2((float)value, point.Y));
            }));
            row.AddChild(MakeSpin(-256, 256, 0.5, y, value =>
            {
                var point = current ?? new Vec2(0f, 0f);
                update(new Vec2(point.X, (float)value));
            }));
            box.AddChild(LabeledRow("Pos", row));
        }

        switch (task.Kind)
        {
            case TriggerTaskKind.OrderUnitsAttackMove:
            case TriggerTaskKind.OrderUnitsMove:
            case TriggerTaskKind.OrderUnitsPatrol:
            case TriggerTaskKind.OrderUnitsHold:
            case TriggerTaskKind.OrderUnitsStop:
                AddSourceTargetAreas();
                AddSelectorFields();
                AddPositionRow(task.TargetPosition, position => Commit(t => t with { TargetPosition = position }));
                break;
            case TriggerTaskKind.SpawnUnits:
            {
                AddOptionRow(box, "Unit", unitItems, IndexOrZero(task.UnitTypeId, unitItems), selected =>
                    Commit(t => t with { UnitTypeId = ValueOrNull(unitItems, selected) }));
                AddLineRow(box, "Tag", task.Tag ?? string.Empty, value => Commit(t => t with { Tag = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Count", MakeSpin(1, 100, 1, task.Count, value => Commit(t => t with { Count = (int)value }))));
                box.AddChild(BuildAreaPickerRow("Tgt", areaItems, task.TargetAreaId, id => Commit(t => t with { TargetAreaId = id }, soft: false)));
                AddPositionRow(task.TargetPosition, position => Commit(t => t with { TargetPosition = position }));
                var orders = new[] { "(none)", "attack_move", "move", "patrol", "hold" };
                AddOptionRow(box, "PostOrder", orders, IndexOrZero(task.PostSpawnOrder, orders), selected =>
                    Commit(t => t with { PostSpawnOrder = selected <= 0 ? null : orders[selected] }));
                box.AddChild(BuildAreaPickerRow("OrderTgt", areaItems, task.OrderTargetAreaId, id => Commit(t => t with { OrderTargetAreaId = id }, soft: false)));
                AddPositionRow(task.OrderTargetPosition, position => Commit(t => t with { OrderTargetPosition = position }));
                AddLineRow(box, "DisplayName", task.DisplayName ?? string.Empty, value => Commit(t => t with { DisplayName = NullIfEmpty(value) }));
                var roles = new[] { "(none)", "hero", "guest", "boss", "escort", "quiet_anomaly" };
                AddOptionRow(box, "StoryRole", roles, IndexOrZero(task.StoryRole is null ? null : StoryRoleToken(task.StoryRole.Value), roles), selected =>
                    Commit(t => t with { StoryRole = selected <= 0 ? null : (StoryUnitRole)(selected - 1) }));
                box.AddChild(LabeledRow("Facing°", MakeSpin(-360, 360, 5, task.FacingDeg, value => Commit(t => t with { FacingDeg = (float)value }))));
                var revive = new[] { "(none)", "fail_mission", "retreat_and_recover", "bleedout_rescue" };
                AddOptionRow(box, "Revive", revive, IndexOrZero(task.RevivePolicy is null ? null : RevivePolicyToken(task.RevivePolicy.Value), revive), selected =>
                    Commit(t => t with { RevivePolicy = selected <= 0 ? null : (StoryRevivePolicy)Math.Clamp(selected - 1, 0, 2) }));
                box.AddChild(LabeledRow("Lock Ticks", MakeSpin(0, 20000, 10, task.LockTicks, value => Commit(t => t with { LockTicks = (int)value }))));
                break;
            }
            case TriggerTaskKind.SpawnBuilding:
                AddOptionRow(box, "Building", buildingItems, IndexOrZero(task.BuildingTypeId, buildingItems), selected =>
                    Commit(t => t with { BuildingTypeId = ValueOrNull(buildingItems, selected) }));
                box.AddChild(BuildAreaPickerRow("Tgt", areaItems, task.TargetAreaId, id => Commit(t => t with { TargetAreaId = id }, soft: false)));
                AddPositionRow(task.TargetPosition, position => Commit(t => t with { TargetPosition = position }));
                AddLineRow(box, "Tag", task.Tag ?? string.Empty, value => Commit(t => t with { Tag = NullIfEmpty(value) }));
                break;
            case TriggerTaskKind.RemoveUnits:
                AddSourceTargetAreas();
                AddSelectorFields();
                var killModes = new[] { "(despawn)", "despawn", "kill" };
                AddOptionRow(box, "KillMode", killModes, IndexOrZero(task.KillMode, killModes), selected =>
                    Commit(t => t with { KillMode = selected <= 0 ? null : killModes[selected] }));
                break;
            case TriggerTaskKind.GrantResources:
                box.AddChild(LabeledRow("Loam", MakeSpin(0, 100000, 10, task.Loam, value => Commit(t => t with { Loam = (int)value }))));
                box.AddChild(LabeledRow("Lumen", MakeSpin(0, 100000, 10, task.Lumen, value => Commit(t => t with { Lumen = (int)value }))));
                break;
            case TriggerTaskKind.ShowMessage:
                AddLineRow(box, "Speaker", task.Speaker ?? string.Empty, value => Commit(t => t with { Speaker = NullIfEmpty(value) }));
                AddLineRow(box, "Text", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, task.DurationTicks, value => Commit(t => t with { DurationTicks = (int)value }))));
                break;
            case TriggerTaskKind.PingMinimap:
            {
                box.AddChild(BuildAreaPickerRow("Tgt", areaItems, task.TargetAreaId, id => Commit(t => t with { TargetAreaId = id }, soft: false)));
                AddPositionRow(task.TargetPosition, position => Commit(t => t with { TargetPosition = position }));
                var pingKinds = new[] { "(attack)", "attack", "defend", "alert", "gather" };
                AddOptionRow(box, "PingKind", pingKinds, IndexOrZero(task.PingKind, pingKinds), selected =>
                    Commit(t => t with { PingKind = selected <= 0 ? null : pingKinds[selected] }));
                break;
            }
            case TriggerTaskKind.RevealArea:
                box.AddChild(BuildAreaPickerRow("Tgt", areaItems, task.TargetAreaId, id => Commit(t => t with { TargetAreaId = id }, soft: false)));
                AddPositionRow(task.TargetPosition, position => Commit(t => t with { TargetPosition = position }));
                box.AddChild(LabeledRow("Radius", MakeSpin(0, 128, 0.5, task.Radius, value => Commit(t => t with { Radius = (float)value }))));
                box.AddChild(LabeledRow("Duration", MakeSpin(0, 20000, 10, task.DurationTicks, value => Commit(t => t with { DurationTicks = (int)value }))));
                break;
            case TriggerTaskKind.SetVariable:
                AddLineRow(box, "Variable", task.VariableName ?? string.Empty, value => Commit(t => t with { VariableName = NullIfEmpty(value) }));
                AddOptionRow(box, "Op", new[] { "(set)", "set", "add", "sub" }, IndexOrZero(task.VariableOp, new[] { "(set)", "set", "add", "sub" }), selected =>
                    Commit(t => t with { VariableOp = selected <= 0 ? null : new[] { "set", "add", "sub" }[selected - 1] }));
                box.AddChild(LabeledRow("Value", MakeSpin(-1000000, 1000000, 1, task.Value, value => Commit(t => t with { Value = (int)value }))));
                break;
            case TriggerTaskKind.SetTriggerEnabled:
                AddOptionRow(box, "Trigger", triggerItems, IndexOrZero(task.TargetTriggerId, triggerItems), selected =>
                    Commit(t => t with { TargetTriggerId = ValueOrNull(triggerItems, selected) }));
                box.AddChild(MakeCheck("Enabled Value", task.EnabledValue, value => Commit(t => t with { EnabledValue = value })));
                break;
            case TriggerTaskKind.EndMatch:
                AddLineRow(box, "Text", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                break;
            case TriggerTaskKind.PlayStorySequence:
                AddOptionRow(box, "Sequence", sequenceItems, IndexOrZero(task.TargetId, sequenceItems), selected =>
                    Commit(t => t with { TargetId = ValueOrNull(sequenceItems, selected) }));
                break;
            case TriggerTaskKind.ShowDialogue:
                AddLineRow(box, "Speaker", task.Speaker ?? string.Empty, value => Commit(t => t with { Speaker = NullIfEmpty(value) }));
                AddLineRow(box, "Text", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                AddLineRow(box, "Visual", task.PortraitOrFlipbookId ?? string.Empty, value => Commit(t => t with { PortraitOrFlipbookId = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, task.DurationTicks, value => Commit(t => t with { DurationTicks = (int)value }))));
                break;
            case TriggerTaskKind.ShowStoryChoice:
                AddLineRow(box, "Prompt", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                AddLineRow(box, "Choice Id", task.TargetId ?? string.Empty, value => Commit(t => t with { TargetId = NullIfEmpty(value) }));
                BuildChoiceOptionsEditor(box, task.Options, options => Commit(t => t with { Options = options }));
                break;
            case TriggerTaskKind.PlayBark:
                AddOptionRow(box, "Bark", barkItems, IndexOrZero(task.TargetId, barkItems), selected =>
                    Commit(t => t with { TargetId = ValueOrNull(barkItems, selected) }));
                AddLineRow(box, "Speaker", task.Speaker ?? string.Empty, value => Commit(t => t with { Speaker = NullIfEmpty(value) }));
                AddLineRow(box, "Text", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                AddLineRow(box, "Visual", task.PortraitOrFlipbookId ?? string.Empty, value => Commit(t => t with { PortraitOrFlipbookId = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, task.DurationTicks, value => Commit(t => t with { DurationTicks = (int)value }))));
                break;
            case TriggerTaskKind.CameraShot:
            case TriggerTaskKind.EndCameraShot:
                AddOptionRow(box, "Shot", shotItems, IndexOrZero(task.TargetId, shotItems), selected =>
                    Commit(t => t with { TargetId = ValueOrNull(shotItems, selected) }));
                break;
            case TriggerTaskKind.Letterbox:
            case TriggerTaskKind.SetHudVisible:
                box.AddChild(MakeCheck("Enabled Value", task.EnabledValue, value => Commit(t => t with { EnabledValue = value })));
                break;
            case TriggerTaskKind.FadeScreen:
                box.AddChild(MakeCheck("Fade In", task.EnabledValue, value => Commit(t => t with { EnabledValue = value })));
                AddLineRow(box, "Color", task.Text ?? "#000000", value => Commit(t => t with { Text = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, task.DurationTicks, value => Commit(t => t with { DurationTicks = (int)value }))));
                break;
            case TriggerTaskKind.PlayAudio:
                AddLineRow(box, "Audio", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                AddLineRow(box, "Bus/Token", task.StateToken ?? string.Empty, value => Commit(t => t with { StateToken = NullIfEmpty(value) }));
                break;
            case TriggerTaskKind.SetMusicMood:
            {
                var moods = new[] { "(none)", "calm", "tension", "battle", "cinematic", "quiet", "victory" };
                AddOptionRow(box, "Mood", moods, IndexOrZero(task.StateToken, moods), selected =>
                    Commit(t => t with { StateToken = selected <= 0 ? null : moods[selected] }));
                break;
            }
            case TriggerTaskKind.SetAtmosphere:
            {
                var biomes = WithNone(BiomeIds);
                AddOptionRow(box, "Biome", biomes, IndexOrZero(task.StateToken, biomes), selected =>
                    Commit(t => t with { StateToken = ValueOrNull(biomes, selected) }));
                AddLineRow(box, "Text", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                box.AddChild(LabeledRow("Intensity", MakeSpin(0, 1, 0.05, task.Intensity, value => Commit(t => t with { Intensity = (float)value }))));
                box.AddChild(LabeledRow("Duration", MakeSpin(0, 5000, 5, task.DurationTicks, value => Commit(t => t with { DurationTicks = (int)value }))));
                break;
            }
            case TriggerTaskKind.SpawnVfxCue:
            {
                var vfx = new[] { "(burst)", "burst", "beam", "warp", "rift_pulse" };
                AddOptionRow(box, "VFX", vfx, IndexOrZero(task.StateToken, vfx), selected =>
                    Commit(t => t with { StateToken = selected <= 0 ? null : vfx[selected] }));
                AddLineRow(box, "TargetId", task.TargetId ?? string.Empty, value => Commit(t => t with { TargetId = NullIfEmpty(value) }));
                box.AddChild(BuildAreaPickerRow("Area", areaItems, task.TargetAreaId, id => Commit(t => t with { TargetAreaId = id }, soft: false)));
                break;
            }
            case TriggerTaskKind.LockInput:
            case TriggerTaskKind.UnlockInput:
                break;
            case TriggerTaskKind.AddObjective:
            case TriggerTaskKind.CompleteObjective:
            case TriggerTaskKind.FailObjective:
                AddOptionRow(box, "Objective", objectiveItems, IndexOrZero(task.TargetId, objectiveItems), selected =>
                    Commit(t => t with { TargetId = ValueOrNull(objectiveItems, selected) }));
                break;
            case TriggerTaskKind.UpdateObjectiveCounter:
                AddOptionRow(box, "Objective", objectiveItems, IndexOrZero(task.TargetId, objectiveItems), selected =>
                    Commit(t => t with { TargetId = ValueOrNull(objectiveItems, selected) }));
                AddOptionRow(box, "Op", new[] { "(add)", "set", "add", "sub" }, IndexOrZero(task.VariableOp, new[] { "(add)", "set", "add", "sub" }), selected =>
                    Commit(t => t with { VariableOp = selected <= 0 ? null : new[] { "set", "add", "sub" }[selected - 1] }));
                box.AddChild(LabeledRow("Value", MakeSpin(-1000000, 1000000, 1, task.Value, value => Commit(t => t with { Value = (int)value }))));
                break;
            case TriggerTaskKind.ChoreographUnits:
            {
                AddSourceTargetAreas();
                AddSelectorFields();
                var states = new[] { "(face)", "face", "animate", "move_path", "set_invulnerable", "transfer_ownership" };
                AddOptionRow(box, "Action", states, IndexOrZero(task.StateToken, states), selected =>
                    Commit(t => t with { StateToken = selected <= 0 ? null : states[selected] }));
                box.AddChild(LabeledRow("Facing°", MakeSpin(-360, 360, 5, task.FacingDeg, value => Commit(t => t with { FacingDeg = (float)value }))));
                AddLineRow(box, "Text/Clip", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                box.AddChild(MakeCheck("Enabled Value", task.EnabledValue, value => Commit(t => t with { EnabledValue = value })));
                AddPositionRow(task.TargetPosition, position => Commit(t => t with { TargetPosition = position }));
                break;
            }
            case TriggerTaskKind.SetAiPaused:
                box.AddChild(MakeCheck("Paused", task.EnabledValue, value => Commit(t => t with { EnabledValue = value })));
                break;
            case TriggerTaskKind.UnlockRoster:
            {
                var kinds = new[] { "(units)", "units", "buildings", "upgrades", "addons" };
                AddOptionRow(box, "RosterKind", kinds, IndexOrZero(task.StateToken, kinds), selected =>
                    Commit(t => t with { StateToken = selected <= 0 ? null : kinds[selected] }));
                AddLineRow(box, "Ids", JoinList(task.Ids), value => Commit(t => t with { Ids = ParseList(value) }));
                AddLineRow(box, "TargetId", task.TargetId ?? string.Empty, value => Commit(t => t with { TargetId = NullIfEmpty(value) }));
                AddLineRow(box, "Owner Text", task.Text ?? string.Empty, value => Commit(t => t with { Text = NullIfEmpty(value) }));
                break;
            }
            case TriggerTaskKind.SetCampaignFlag:
                AddLineRow(box, "Flag", task.VariableName ?? task.TargetId ?? string.Empty, value => Commit(t => t with { VariableName = NullIfEmpty(value) }));
                AddOptionRow(box, "Op", new[] { "(set)", "set", "add", "sub" }, IndexOrZero(task.VariableOp, new[] { "(set)", "set", "add", "sub" }), selected =>
                    Commit(t => t with { VariableOp = selected <= 0 ? null : new[] { "set", "add", "sub" }[selected - 1] }));
                box.AddChild(LabeledRow("Value", MakeSpin(-1000000, 1000000, 1, task.Value, value => Commit(t => t with { Value = (int)value }))));
                break;
            case TriggerTaskKind.ModifyTerrain:
            {
                box.AddChild(BuildAreaPickerRow("Area", areaItems, task.TargetAreaId, id => Commit(t => t with { TargetAreaId = id }, soft: false)));
                var terrain = new[] { "(land)", "land", "shallow_water", "deep_water", "bridge", "cliff" };
                AddOptionRow(box, "Terrain", terrain, IndexOrZero(task.StateToken, terrain), selected =>
                    Commit(t => t with { StateToken = selected <= 0 ? null : terrain[selected] }));
                var modes = new[] { "(rescue)", "rescue", "kill" };
                AddOptionRow(box, "Stranded", modes, IndexOrZero(task.KillMode, modes), selected =>
                    Commit(t => t with { KillMode = selected <= 0 ? null : modes[selected] }));
                break;
            }
            case TriggerTaskKind.SetQuietZone:
            {
                AddOptionRow(box, "QuietZone", quietItems, IndexOrZero(task.TargetId, quietItems), selected =>
                    Commit(t => t with { TargetId = ValueOrNull(quietItems, selected) }));
                var actions = new[] { "(enable)", "enable", "disable", "expand", "anchor" };
                AddOptionRow(box, "Action", actions, IndexOrZero(task.StateToken, actions), selected =>
                    Commit(t => t with { StateToken = selected <= 0 ? null : actions[selected] }));
                box.AddChild(LabeledRow("Intensity", MakeSpin(0, 1, 0.05, task.Intensity, value => Commit(t => t with { Intensity = (float)value }))));
                break;
            }
        }

        return panel;
    }

    private static string StoryRoleToken(StoryUnitRole role) => role switch
    {
        StoryUnitRole.Hero => "hero",
        StoryUnitRole.Guest => "guest",
        StoryUnitRole.Boss => "boss",
        StoryUnitRole.Escort => "escort",
        StoryUnitRole.QuietAnomaly => "quiet_anomaly",
        _ => "guest"
    };

    private static string RevivePolicyToken(StoryRevivePolicy policy) => policy switch
    {
        StoryRevivePolicy.FailMission => "fail_mission",
        StoryRevivePolicy.RetreatAndRecover => "retreat_and_recover",
        StoryRevivePolicy.BleedoutRescue => "bleedout_rescue",
        _ => "fail_mission"
    };
}
