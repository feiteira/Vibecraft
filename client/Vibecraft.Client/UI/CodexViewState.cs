using Godot;

namespace Vibecraft.Client.UI;

public enum TutorialImageKind
{
    Portrait,
    Icon,
    Art
}

public sealed record TutorialImageData(
    string Id,
    string Caption,
    TutorialImageKind Kind = TutorialImageKind.Portrait,
    string? AccentId = null);

public sealed record TutorialPageData(
    string Title,
    string[] Lines,
    IReadOnlyList<TutorialImageData>? Images = null);

public enum CodexTab
{
    TechTrees,
    Units,
    Buildings,
    Upgrades,
    Manual
}

public enum CodexNodeTone
{
    Normal,
    Selected,
    Prerequisite,
    Unlock,
    Dimmed
}

public sealed record CodexTabItem(CodexTab Tab, string Label, bool Selected);

public sealed record CodexRaceItem(string Id, string Label, string Register, Color Accent, bool Selected);

public sealed record CodexTreeBuildingNode(
    string Id,
    string Name,
    string Role,
    string CostLine,
    string CountsLine,
    string? IconGameId,
    int Column,
    int Row,
    CodexNodeTone Tone);

public sealed record CodexTreeEdgeState(string FromId, string ToId, bool Active);

public sealed record CodexTreeState(
    string RaceName,
    string Epithet,
    IReadOnlyList<CodexTreeBuildingNode> Buildings,
    IReadOnlyList<CodexTreeEdgeState> Edges,
    bool GuidedMode);

public sealed record CodexListRow(
    string Id,
    string Label,
    string SubLabel,
    string? IconGameId,
    bool Selected);

public sealed record CodexFactChip(string Label, string Value);

public sealed record CodexLinkItem(
    string Label,
    string? TargetId,
    string SubLabel = "",
    bool Primary = false,
    bool OpenDetails = false,
    string? ImageGameId = null);

public sealed record CodexLinkGroup(string Title, IReadOnlyList<CodexLinkItem> Items);

public sealed record CodexDetailState(
    string EntryId,
    string KindLabel,
    string Name,
    string Subtitle,
    string RaceId,
    string? PortraitGameId,
    string? IconGameId,
    bool Show3DRender,
    bool ModelIsBuilding,
    string? ModelId,
    string CostLine,
    string TimingLine,
    string? Lore,
    string? RaceLore,
    IReadOnlyList<CodexFactChip> Chips,
    IReadOnlyList<CodexLinkGroup> LinkGroups,
    IReadOnlyList<string> Notes,
    bool ShowViewInTree,
    bool ShowOpenDetails);

public sealed record CodexGuideState(
    int Index,
    int Count,
    string Stage,
    string Title,
    string Instruction,
    string Why,
    bool Optional,
    bool CanPrev,
    bool CanNext,
    IReadOnlyList<CodexLinkItem> Entries);

public sealed record CodexViewState(
    CodexTab ActiveTab,
    string Title,
    string Summary,
    IReadOnlyList<CodexTabItem> Tabs,
    IReadOnlyList<CodexRaceItem> Races,
    bool ShowRaceStrip,
    string RaceEpithet,
    string RaceMeta,
    string RaceLoreLine,
    bool ShowTreeToggle,
    bool GuidedMode,
    CodexTreeState? Tree,
    CodexGuideState? Guide,
    string ListTitle,
    IReadOnlyList<CodexListRow> ListRows,
    CodexDetailState? Detail,
    IReadOnlyList<TutorialPageData>? ManualPages,
    int ManualPage);
