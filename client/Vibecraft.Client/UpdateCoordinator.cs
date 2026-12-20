using System.Net.Http;
using Vibecraft.Client.UI;
using Vibecraft.Net.Updates;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Client;

/// <summary>
/// UI-agnostic coordinator around GitHub release checking and one-click
/// self-update. Network work runs on background tasks while <see cref="State"/>
/// and <see cref="HasPendingLaunch"/> are polled from the Godot main thread.
/// </summary>
public sealed class UpdateCoordinator : IDisposable
{
    private readonly object _gate = new();
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly GitHubReleaseClient _releaseClient;
    private readonly string _currentVersion;
    private readonly string? _platformId;
    private readonly string? _installRoot;
    private UpdatePromptState _state;
    private AvailableUpdate? _available;
    private UpdateLaunchPlan? _launchPlan;
    private CancellationTokenSource? _operationCts;
    private bool _operationRunning;
    private bool _disposed;

    public UpdateCoordinator(
        string? executablePath = null,
        HttpClient? httpClient = null,
        string? currentVersion = null)
    {
        _currentVersion = string.IsNullOrWhiteSpace(currentVersion)
            ? ReplayFormat.GameVersion
            : currentVersion;
        _ownsHttpClient = httpClient is null;
        _httpClient = httpClient ?? GitHubReleaseClient.CreateDefaultHttpClient();
        _releaseClient = new GitHubReleaseClient(_httpClient);
        _platformId = UpdateInstallLayout.CurrentPlatformId();
        _installRoot = _platformId is not null && !string.IsNullOrWhiteSpace(executablePath)
            ? UpdateInstallLayout.ResolveInstallRoot(_platformId, executablePath)
            : null;
        _state = UpdatePromptState.Initial(_currentVersion);
    }

    public bool AutoUpdateSupported => _platformId is not null && _installRoot is not null;

    public UpdatePromptState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    public bool HasPendingLaunch
    {
        get
        {
            lock (_gate)
            {
                return _launchPlan is not null;
            }
        }
    }

    public void Check()
    {
        CancellationToken token;
        lock (_gate)
        {
            if (_disposed || _operationRunning)
            {
                return;
            }

            _operationRunning = true;
            _operationCts = new CancellationTokenSource();
            token = _operationCts.Token;
        }

        SetState(new UpdatePromptState(
            UpdatePromptPhase.Checking,
            _currentVersion,
            null,
            "CHECKING FOR UPDATES",
            "Contacting GitHub Releases...",
            0,
            UpdatePromptAction.None,
            string.Empty,
            UpdatePromptAction.None,
            string.Empty,
            null));
        _ = Task.Run(() => CheckAsync(token));
    }

    public void Install()
    {
        AvailableUpdate? update;
        string? platformId;
        string? installRoot;
        CancellationToken token;
        lock (_gate)
        {
            if (_disposed || _operationRunning || _available is null ||
                _platformId is null || _installRoot is null)
            {
                return;
            }

            update = _available;
            platformId = _platformId;
            installRoot = _installRoot;
            _operationRunning = true;
            _operationCts = new CancellationTokenSource();
            token = _operationCts.Token;
        }

        SetState(DownloadingState(update, 0, "Preparing update..."));
        _ = Task.Run(() => InstallAsync(update, platformId, installRoot, token));
    }

    /// <summary>
    /// Starts the generated helper script. Must be called on the main thread;
    /// after this returns true the caller should quit so the script can replace
    /// the executable and relaunch the updated build.
    /// </summary>
    public bool TryLaunchUpdater(out string error)
    {
        UpdateLaunchPlan? plan;
        lock (_gate)
        {
            plan = _launchPlan;
            _launchPlan = null;
        }

        if (plan is null)
        {
            error = string.Empty;
            return false;
        }

        try
        {
            UpdatePackageService.StartUpdateScript(plan);
            error = string.Empty;
            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            var update = _available;
            SetState(new UpdatePromptState(
                UpdatePromptPhase.Error,
                _currentVersion,
                update?.VersionLabel,
                "UPDATE FAILED",
                Shorten(error),
                0,
                update is not null && AutoUpdateSupported ? UpdatePromptAction.Install : UpdatePromptAction.Check,
                update is not null && AutoUpdateSupported ? "TRY AGAIN" : "CHECK AGAIN",
                update is not null && !string.IsNullOrWhiteSpace(update.ReleaseUrl)
                    ? UpdatePromptAction.OpenRelease
                    : UpdatePromptAction.None,
                update is not null && !string.IsNullOrWhiteSpace(update.ReleaseUrl) ? "OPEN RELEASE PAGE" : string.Empty,
                update?.ReleaseUrl));
            return false;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _operationCts?.Cancel();
            _operationCts?.Dispose();
            _operationCts = null;
        }

        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _releaseClient.CheckForUpdateAsync(_currentVersion, cancellationToken)
                .ConfigureAwait(false);
            if (result.Update is null)
            {
                lock (_gate)
                {
                    _available = null;
                }

                SetState(new UpdatePromptState(
                    UpdatePromptPhase.UpToDate,
                    _currentVersion,
                    null,
                    "UP TO DATE",
                    $"Vibecraft {_currentVersion} is the latest stable release (nightly builds are ignored).",
                    0,
                    UpdatePromptAction.Check,
                    "CHECK AGAIN",
                    UpdatePromptAction.None,
                    string.Empty,
                    null));
                return;
            }

            var update = result.Update;
            lock (_gate)
            {
                _available = update;
            }

            SetState(AvailableState(update));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Disposed/cancelled; no UI update required.
        }
        catch (Exception exception)
        {
            SetState(new UpdatePromptState(
                UpdatePromptPhase.Error,
                _currentVersion,
                null,
                "UPDATE CHECK FAILED",
                Shorten(FriendlyError(exception)),
                0,
                UpdatePromptAction.Check,
                "TRY AGAIN",
                UpdatePromptAction.None,
                string.Empty,
                null));
        }
        finally
        {
            CompleteOperation();
        }
    }

    private async Task InstallAsync(
        AvailableUpdate update,
        string platformId,
        string installRoot,
        CancellationToken cancellationToken)
    {
        var stagingRoot = Path.Combine(
            Path.GetTempPath(),
            "VibecraftUpdate",
            $"{SanitizeDirectoryName(update.VersionLabel)}-{Guid.NewGuid():N}");
        try
        {
            var prepared = await UpdatePackageService.DownloadAndPrepareAsync(
                update,
                platformId,
                stagingRoot,
                _httpClient,
                progress => SetState(DownloadingState(update, progress.Fraction, progress.Message)),
                cancellationToken).ConfigureAwait(false);

            var plan = UpdatePackageService.CreateLaunchPlan(prepared, installRoot, Environment.ProcessId);
            lock (_gate)
            {
                _launchPlan = plan;
            }

            SetState(new UpdatePromptState(
                UpdatePromptPhase.ReadyToRestart,
                _currentVersion,
                update.VersionLabel,
                $"RESTARTING TO v{update.VersionLabel}",
                "Update downloaded and verified. Relaunching Vibecraft...",
                1,
                UpdatePromptAction.None,
                string.Empty,
                UpdatePromptAction.None,
                string.Empty,
                update.ReleaseUrl));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Disposed/cancelled.
        }
        catch (Exception exception)
        {
            TryDeleteDirectory(stagingRoot);
            SetState(new UpdatePromptState(
                UpdatePromptPhase.Error,
                _currentVersion,
                update.VersionLabel,
                "UPDATE FAILED",
                Shorten(FriendlyError(exception)),
                0,
                AutoUpdateSupported ? UpdatePromptAction.Install : UpdatePromptAction.OpenRelease,
                AutoUpdateSupported ? "TRY AGAIN" : "OPEN RELEASE PAGE",
                !string.IsNullOrWhiteSpace(update.ReleaseUrl)
                    ? UpdatePromptAction.OpenRelease
                    : UpdatePromptAction.None,
                !string.IsNullOrWhiteSpace(update.ReleaseUrl) ? "OPEN RELEASE PAGE" : string.Empty,
                update.ReleaseUrl));
        }
        finally
        {
            CompleteOperation();
        }
    }

    private UpdatePromptState AvailableState(AvailableUpdate update)
    {
        if (AutoUpdateSupported)
        {
            return new UpdatePromptState(
                UpdatePromptPhase.Available,
                _currentVersion,
                update.VersionLabel,
                $"UPDATE AVAILABLE · v{update.VersionLabel}",
                $"Vibecraft {update.VersionLabel} is available on GitHub. Download, verify, and restart in one click.",
                0,
                UpdatePromptAction.Install,
                "UPDATE NOW",
                UpdatePromptAction.OpenRelease,
                "RELEASE NOTES",
                update.ReleaseUrl);
        }

        return new UpdatePromptState(
            UpdatePromptPhase.Available,
            _currentVersion,
            update.VersionLabel,
            $"UPDATE AVAILABLE · v{update.VersionLabel}",
            $"Vibecraft {update.VersionLabel} is available. Auto-update requires a packaged release build; open GitHub to download it.",
            0,
            UpdatePromptAction.OpenRelease,
            "OPEN RELEASE PAGE",
            UpdatePromptAction.Check,
            "CHECK AGAIN",
            update.ReleaseUrl);
    }

    private UpdatePromptState DownloadingState(AvailableUpdate update, double fraction, string message) => new(
        UpdatePromptPhase.Downloading,
        _currentVersion,
        update.VersionLabel,
        $"UPDATING TO v{update.VersionLabel}",
        message,
        Math.Clamp(fraction, 0d, 1d),
        UpdatePromptAction.None,
        string.Empty,
        UpdatePromptAction.None,
        string.Empty,
        update.ReleaseUrl);

    private void SetState(UpdatePromptState state)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _state = state;
        }
    }

    private void CompleteOperation()
    {
        lock (_gate)
        {
            _operationRunning = false;
            _operationCts?.Dispose();
            _operationCts = null;
        }
    }

    private static string FriendlyError(Exception exception) => exception switch
    {
        UpdateException => exception.Message,
        HttpRequestException => "Could not reach GitHub: " + exception.Message,
        OperationCanceledException => "The update request timed out.",
        _ => exception.Message
    };

    private static string Shorten(string text, int maxLength = 170)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "Unknown update error.";
        }

        var collapsed = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length <= maxLength ? collapsed : collapsed[..(maxLength - 1)] + "…";
    }

    private static string SanitizeDirectoryName(string value)
    {
        var chars = value.Select(character =>
            char.IsLetterOrDigit(character) || character is '.' or '-' or '_' ? character : '_').ToArray();
        return new string(chars);
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup of the temporary staging directory.
        }
    }
}
