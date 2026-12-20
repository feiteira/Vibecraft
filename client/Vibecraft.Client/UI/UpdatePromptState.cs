namespace Vibecraft.Client.UI;

public enum UpdatePromptPhase
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    ReadyToRestart,
    Error
}

public enum UpdatePromptAction
{
    None,
    Check,
    Install,
    OpenRelease
}

public sealed record UpdatePromptState(
    UpdatePromptPhase Phase,
    string CurrentVersion,
    string? LatestVersion,
    string Headline,
    string Detail,
    double Progress,
    UpdatePromptAction PrimaryAction,
    string PrimaryLabel,
    UpdatePromptAction SecondaryAction,
    string SecondaryLabel,
    string? ReleaseUrl)
{
    public static UpdatePromptState Initial(string currentVersion) => new(
        UpdatePromptPhase.Idle,
        currentVersion,
        null,
        "GITHUB RELEASES",
        "Check for a newer stable release (nightly builds are ignored).",
        0,
        UpdatePromptAction.Check,
        "CHECK FOR UPDATES",
        UpdatePromptAction.None,
        string.Empty,
        null);
}
