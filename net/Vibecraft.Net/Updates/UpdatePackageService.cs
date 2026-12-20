using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Vibecraft.Net.Updates;

public enum UpdateProgressStage
{
    Preparing,
    DownloadingArchive,
    Verifying,
    Extracting,
    Ready
}

public sealed record UpdateProgress(
    UpdateProgressStage Stage,
    double Fraction,
    string Message);

public sealed record PreparedUpdate(
    AvailableUpdate Update,
    ReleaseManifest Manifest,
    ReleaseArtifactInfo Artifact,
    string PlatformId,
    string ArchivePath,
    string ExtractRoot,
    string PackageRoot,
    string StagingRoot);

public sealed record UpdateLaunchPlan(
    string PlatformId,
    string ScriptPath,
    string LogPath,
    string FileName,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory);

/// <summary>Platform layout helpers for packaged Vibecraft releases.</summary>
public static class UpdateInstallLayout
{
    public const string Linux = "linux";
    public const string Windows = "windows";
    public const string MacOS = "macos";

    public static string? CurrentPlatformId() =>
        OperatingSystem.IsWindows()
            ? Windows
            : OperatingSystem.IsMacOS()
                ? MacOS
                : OperatingSystem.IsLinux()
                    ? Linux
                    : null;

    public static bool IsSupportedPlatform(string? platformId) =>
        platformId is Linux or Windows or MacOS;

    /// <summary>
    /// Resolves the package root around a running packaged executable. Returns
    /// null for development launches (Godot editor binary, source checkout),
    /// where in-place auto-update is intentionally unavailable.
    /// </summary>
    public static string? ResolveInstallRoot(string platformId, string executablePath)
    {
        if (!IsSupportedPlatform(platformId) || string.IsNullOrWhiteSpace(executablePath))
        {
            return null;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(executablePath);
        }
        catch
        {
            return null;
        }

        if (platformId == MacOS)
        {
            var directory = new DirectoryInfo(Path.GetDirectoryName(fullPath) ?? string.Empty);
            while (directory is not null)
            {
                if (directory.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                {
                    var root = directory.Parent?.FullName;
                    if (root is not null && ValidateInstallRoot(platformId, root))
                    {
                        return root;
                    }
                }

                directory = directory.Parent;
            }

            return null;
        }

        var rootDirectory = Path.GetDirectoryName(fullPath);
        return rootDirectory is not null && ValidateInstallRoot(platformId, rootDirectory)
            ? rootDirectory
            : null;
    }

    public static bool ValidateInstallRoot(string platformId, string installRoot)
    {
        if (!IsSupportedPlatform(platformId) || string.IsNullOrWhiteSpace(installRoot) ||
            !Directory.Exists(installRoot))
        {
            return false;
        }

        var hasData = Directory.Exists(Path.Combine(installRoot, "data"));
        return platformId switch
        {
            Linux =>
                hasData &&
                File.Exists(Path.Combine(installRoot, "Vibecraft.x86_64")) &&
                File.Exists(Path.Combine(installRoot, "Vibecraft.pck")) &&
                File.Exists(Path.Combine(installRoot, "Vibecraft.sh")),
            Windows =>
                hasData &&
                File.Exists(Path.Combine(installRoot, "Vibecraft.exe")) &&
                File.Exists(Path.Combine(installRoot, "Vibecraft.pck")) &&
                File.Exists(Path.Combine(installRoot, "Vibecraft.bat")),
            MacOS =>
                hasData &&
                Directory.Exists(Path.Combine(installRoot, "Vibecraft.app")) &&
                File.Exists(Path.Combine(installRoot, "Vibecraft.app", "Contents", "Resources", "Vibecraft.pck")) &&
                File.Exists(Path.Combine(installRoot, "Vibecraft.command")),
            _ => false
        };
    }
}

/// <summary>
/// Downloads, verifies, safely extracts, and stages a GitHub release package,
/// then writes a small platform script that swaps the staged files into the
/// install directory after the game exits and relaunches it.
/// </summary>
public static class UpdatePackageService
{
    public const string ManifestAssetName = "release-manifest.json";

    public static async Task<PreparedUpdate> DownloadAndPrepareAsync(
        AvailableUpdate update,
        string platformId,
        string stagingRoot,
        HttpClient httpClient,
        Action<UpdateProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        ArgumentNullException.ThrowIfNull(httpClient);
        if (!UpdateInstallLayout.IsSupportedPlatform(platformId))
        {
            throw new UpdateException($"Unsupported update platform '{platformId}'.");
        }

        if (string.IsNullOrWhiteSpace(stagingRoot))
        {
            throw new UpdateException("Update staging directory was empty.");
        }

        stagingRoot = Path.GetFullPath(stagingRoot);
        Directory.CreateDirectory(stagingRoot);
        try
        {
            progress?.Invoke(new UpdateProgress(UpdateProgressStage.Preparing, 0.01, "Checking release manifest..."));
            var manifestAsset = update.FindAsset(ManifestAssetName)
                ?? throw new UpdateException("Release is missing release-manifest.json.");
            var manifestJson = await DownloadStringAsync(httpClient, manifestAsset.BrowserDownloadUrl, cancellationToken)
                .ConfigureAwait(false);
            var manifest = ReleaseManifest.Parse(manifestJson);
            if (GameVersion.TryParse(manifest.Version, out var manifestVersion) &&
                manifestVersion != update.Version)
            {
                throw new UpdateException(
                    $"Release manifest version {manifest.Version} does not match release {update.VersionLabel}.");
            }

            var artifact = manifest.FindPlatform(platformId)
                ?? throw new UpdateException($"Release manifest has no {platformId} package.");
            if (string.IsNullOrWhiteSpace(artifact.Archive) ||
                !string.Equals(Path.GetFileName(artifact.Archive), artifact.Archive, StringComparison.Ordinal))
            {
                throw new UpdateException("Release manifest archive name was unsafe.");
            }

            var archiveAsset = update.FindAsset(artifact.Archive)
                ?? throw new UpdateException($"Release is missing asset {artifact.Archive}.");
            var archivePath = Path.Combine(stagingRoot, artifact.Archive);
            await DownloadArchiveAsync(
                httpClient,
                archiveAsset,
                archivePath,
                artifact,
                update.VersionLabel,
                progress,
                cancellationToken).ConfigureAwait(false);

            progress?.Invoke(new UpdateProgress(UpdateProgressStage.Verifying, 0.82, "Verifying SHA-256..."));
            var actualHash = await ComputeSha256Async(archivePath, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(actualHash, artifact.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new UpdateException("Downloaded update failed SHA-256 verification.");
            }

            var digest = archiveAsset.Sha256;
            if (!string.IsNullOrWhiteSpace(digest) &&
                !string.Equals(actualHash, digest, StringComparison.OrdinalIgnoreCase))
            {
                throw new UpdateException("Downloaded update did not match the GitHub asset digest.");
            }

            var fileLength = new FileInfo(archivePath).Length;
            if (artifact.Bytes > 0 && fileLength != artifact.Bytes)
            {
                throw new UpdateException(
                    $"Downloaded update size {fileLength} did not match manifest size {artifact.Bytes}.");
            }

            progress?.Invoke(new UpdateProgress(UpdateProgressStage.Extracting, 0.85, "Extracting update..."));
            var extractRoot = Path.Combine(stagingRoot, "extracted");
            if (Directory.Exists(extractRoot))
            {
                Directory.Delete(extractRoot, recursive: true);
            }

            Directory.CreateDirectory(extractRoot);
            if (artifact.Archive.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) ||
                artifact.Archive.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase))
            {
                await ExtractTarGzAsync(archivePath, extractRoot, progress, cancellationToken).ConfigureAwait(false);
            }
            else if (artifact.Archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                await ExtractZipAsync(archivePath, extractRoot, progress, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                throw new UpdateException($"Unsupported update archive format '{artifact.Archive}'.");
            }

            var packageRoot = FindPackageRoot(platformId, extractRoot);
            progress?.Invoke(new UpdateProgress(UpdateProgressStage.Ready, 0.99, "Update ready to install."));
            return new PreparedUpdate(
                update,
                manifest,
                artifact,
                platformId,
                archivePath,
                extractRoot,
                packageRoot,
                stagingRoot);
        }
        catch
        {
            TryDeleteDirectory(stagingRoot);
            throw;
        }
    }

    public static UpdateLaunchPlan CreateLaunchPlan(
        PreparedUpdate prepared,
        string installRoot,
        int waitForProcessId)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        if (!UpdateInstallLayout.ValidateInstallRoot(prepared.PlatformId, installRoot))
        {
            throw new UpdateException("The current installation does not look like a packaged Vibecraft release.");
        }

        if (!Directory.Exists(prepared.PackageRoot) ||
            !UpdateInstallLayout.ValidateInstallRoot(prepared.PlatformId, prepared.PackageRoot))
        {
            throw new UpdateException("The staged update package is incomplete.");
        }

        installRoot = Path.GetFullPath(installRoot);
        var stagingRoot = Path.GetFullPath(prepared.StagingRoot);
        var packageRoot = Path.GetFullPath(prepared.PackageRoot);
        var archivePath = Path.GetFullPath(prepared.ArchivePath);
        var extractRoot = Path.GetFullPath(prepared.ExtractRoot);
        var logPath = Path.Combine(stagingRoot, "update.log");

        if (prepared.PlatformId == UpdateInstallLayout.Windows)
        {
            var scriptPath = Path.Combine(stagingRoot, "apply-update.ps1");
            var content = BuildWindowsScript(
                waitForProcessId,
                packageRoot,
                installRoot,
                archivePath,
                extractRoot,
                logPath);
            File.WriteAllText(scriptPath, content, new UTF8Encoding(false));
            return new UpdateLaunchPlan(
                prepared.PlatformId,
                scriptPath,
                logPath,
                "powershell.exe",
                new[]
                {
                    "-NoProfile",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-WindowStyle",
                    "Hidden",
                    "-File",
                    scriptPath
                },
                stagingRoot);
        }

        var shellScriptPath = Path.Combine(stagingRoot, "apply-update.sh");
        var shellContent = BuildUnixScript(
            prepared.PlatformId,
            waitForProcessId,
            packageRoot,
            installRoot,
            archivePath,
            extractRoot,
            logPath);
        File.WriteAllText(shellScriptPath, shellContent, new UTF8Encoding(false));
        TrySetExecutable(shellScriptPath);
        return new UpdateLaunchPlan(
            prepared.PlatformId,
            shellScriptPath,
            logPath,
            "/bin/bash",
            new[] { shellScriptPath },
            stagingRoot);
    }

    public static void StartUpdateScript(UpdateLaunchPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var startInfo = new ProcessStartInfo
        {
            FileName = plan.FileName,
            WorkingDirectory = plan.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false
        };
        foreach (var argument in plan.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = Process.Start(startInfo)
            ?? throw new UpdateException("Could not start the update helper process.");
        process.Dispose();
    }

    private static async Task<string> DownloadStringAsync(
        HttpClient httpClient,
        string url,
        CancellationToken cancellationToken)
    {
        ValidateHttpsUrl(url);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(20));
        var requestToken = timeoutCts.Token;
        using var response = await httpClient.GetAsync(
            url,
            HttpCompletionOption.ResponseHeadersRead,
            requestToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new UpdateException(
                $"Could not download release manifest ({(int)response.StatusCode} {response.ReasonPhrase}).");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(requestToken).ConfigureAwait(false);
        if (stream.CanSeek && stream.Length > 1024 * 1024)
        {
            throw new UpdateException("Release manifest was unexpectedly large.");
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync(requestToken).ConfigureAwait(false);
    }

    private static async Task DownloadArchiveAsync(
        HttpClient httpClient,
        ReleaseAssetInfo archiveAsset,
        string archivePath,
        ReleaseArtifactInfo artifact,
        string versionLabel,
        Action<UpdateProgress>? progress,
        CancellationToken cancellationToken)
    {
        ValidateHttpsUrl(archiveAsset.BrowserDownloadUrl);
        if (archiveAsset.Size > 0 && artifact.Bytes > 0 && archiveAsset.Size != artifact.Bytes)
        {
            throw new UpdateException("Release asset size did not match the manifest.");
        }

        var expectedBytes = artifact.Bytes > 0 ? artifact.Bytes : archiveAsset.Size;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromMinutes(15));
        var requestToken = timeoutCts.Token;
        using var response = await httpClient.GetAsync(
            archiveAsset.BrowserDownloadUrl,
            HttpCompletionOption.ResponseHeadersRead,
            requestToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new UpdateException(
                $"Could not download Vibecraft {versionLabel} ({(int)response.StatusCode} {response.ReasonPhrase}).");
        }

        var totalBytes = response.Content.Headers.ContentLength;
        if (expectedBytes <= 0 && totalBytes is > 0)
        {
            expectedBytes = totalBytes.Value;
        }

        await using var httpStream = await response.Content.ReadAsStreamAsync(requestToken).ConfigureAwait(false);
        await using var fileStream = new FileStream(
            archivePath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);
        var buffer = new byte[81920];
        long received = 0;
        var lastPercent = -1;
        progress?.Invoke(new UpdateProgress(
            UpdateProgressStage.DownloadingArchive,
            0.05,
            $"Downloading Vibecraft {versionLabel}... 0%"));
        while (true)
        {
            var read = await httpStream.ReadAsync(buffer, requestToken).ConfigureAwait(false);
            if (read <= 0)
            {
                break;
            }

            await fileStream.WriteAsync(buffer.AsMemory(0, read), requestToken).ConfigureAwait(false);
            received += read;
            if (expectedBytes > 0)
            {
                var ratio = Math.Clamp(received / (double)expectedBytes, 0d, 1d);
                var percent = (int)Math.Floor(ratio * 100d);
                if (percent != lastPercent)
                {
                    lastPercent = percent;
                    progress?.Invoke(new UpdateProgress(
                        UpdateProgressStage.DownloadingArchive,
                        0.05 + ratio * 0.75,
                        $"Downloading Vibecraft {versionLabel}... {percent}%"));
                }
            }
        }

        if (expectedBytes > 0 && received != expectedBytes)
        {
            throw new UpdateException(
                $"Downloaded update was incomplete ({received} of {expectedBytes} bytes).");
        }
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static async Task ExtractTarGzAsync(
        string archivePath,
        string destination,
        Action<UpdateProgress>? progress,
        CancellationToken cancellationToken)
    {
        await using var fileStream = new FileStream(
            archivePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);
        await using var gzip = new GZipStream(fileStream, CompressionMode.Decompress);
        using var reader = new TarReader(gzip, leaveOpen: false);
        var entries = 0;
        while (true)
        {
            var entry = await reader.GetNextEntryAsync(copyData: false, cancellationToken).ConfigureAwait(false);
            if (entry is null)
            {
                break;
            }

            var destinationPath = ResolveSafeEntryPath(destination, entry.Name);
            switch (entry.EntryType)
            {
                case TarEntryType.Directory:
                    Directory.CreateDirectory(destinationPath);
                    break;
                case TarEntryType.RegularFile:
                case TarEntryType.V7RegularFile:
                case TarEntryType.ContiguousFile:
                    Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                    await using (var output = new FileStream(
                                     destinationPath,
                                     FileMode.Create,
                                     FileAccess.Write,
                                     FileShare.None,
                                     bufferSize: 81920,
                                     useAsync: true))
                    {
                        if (entry.DataStream is not null)
                        {
                            await entry.DataStream.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
                        }
                    }

                    ApplyUnixMode(destinationPath, entry.Mode, isDirectory: false);
                    break;
                default:
                    throw new UpdateException(
                        $"Unsupported tar entry type '{entry.EntryType}' for '{entry.Name}'.");
            }

            entries++;
            if (entries == 1)
            {
                progress?.Invoke(new UpdateProgress(UpdateProgressStage.Extracting, 0.9, "Extracting update..."));
            }
        }
    }

    private static async Task ExtractZipAsync(
        string archivePath,
        string destination,
        Action<UpdateProgress>? progress,
        CancellationToken cancellationToken)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        var total = Math.Max(1, archive.Entries.Count);
        for (var i = 0; i < archive.Entries.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = archive.Entries[i];
            var destinationPath = ResolveSafeEntryPath(destination, entry.FullName);
            var isDirectory = string.IsNullOrEmpty(entry.Name) ||
                              entry.FullName.EndsWith('/') ||
                              entry.FullName.EndsWith('\\');
            if (isDirectory)
            {
                Directory.CreateDirectory(destinationPath);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            await using (var input = entry.Open())
            await using (var output = new FileStream(
                             destinationPath,
                             FileMode.Create,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 81920,
                             useAsync: true))
            {
                await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
            }

            ApplyUnixMode(destinationPath, ZipUnixMode(entry), isDirectory: false);
            if (i % 25 == 0)
            {
                var fraction = 0.85 + 0.14 * ((i + 1) / (double)total);
                progress?.Invoke(new UpdateProgress(
                    UpdateProgressStage.Extracting,
                    fraction,
                    "Extracting update..."));
            }
        }
    }

    private static string FindPackageRoot(string platformId, string extractRoot)
    {
        foreach (var candidate in Directory.EnumerateDirectories(extractRoot)
                     .OrderBy(path => path, StringComparer.Ordinal)
                     .Append(extractRoot))
        {
            if (UpdateInstallLayout.ValidateInstallRoot(platformId, candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        throw new UpdateException("The update archive did not contain a valid Vibecraft package.");
    }

    private static string ResolveSafeEntryPath(string root, string entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName) || entryName.IndexOf('\0') >= 0)
        {
            throw new UpdateException("Update archive contained an invalid entry path.");
        }

        var normalized = entryName.Replace('\\', '/');
        if (normalized.StartsWith('/') ||
            (normalized.Length >= 2 && normalized[1] == ':') ||
            Uri.TryCreate(normalized, UriKind.Absolute, out var absolute) && absolute.IsFile)
        {
            throw new UpdateException($"Update archive entry '{entryName}' escaped the staging directory.");
        }

        var fullRoot = Path.GetFullPath(root);
        var rootWithSeparator = fullRoot.EndsWith(Path.DirectorySeparatorChar)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;
        var current = fullRoot;
        foreach (var segment in normalized.Split('/'))
        {
            if (segment.Length == 0 || segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                throw new UpdateException($"Update archive entry '{entryName}' escaped the staging directory.");
            }

            current = Path.Combine(current, segment);
        }

        var fullPath = Path.GetFullPath(current);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!fullPath.StartsWith(rootWithSeparator, comparison) &&
            !string.Equals(fullPath, fullRoot, comparison))
        {
            throw new UpdateException($"Update archive entry '{entryName}' escaped the staging directory.");
        }

        return fullPath;
    }

    private static UnixFileMode ZipUnixMode(ZipArchiveEntry entry)
    {
        var attributes = entry.ExternalAttributes;
        var mode = (attributes >> 16) & 0xFFF;
        return (UnixFileMode)mode;
    }

    private static void ApplyUnixMode(string path, UnixFileMode mode, bool isDirectory)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        const UnixFileMode permissions =
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
        var effective = mode & permissions;
        if (effective == 0)
        {
            effective = isDirectory
                ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                  UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                  UnixFileMode.OtherRead | UnixFileMode.OtherExecute
                : UnixFileMode.UserRead | UnixFileMode.UserWrite |
                  UnixFileMode.GroupRead | UnixFileMode.OtherRead;
        }

        try
        {
            File.SetUnixFileMode(path, effective);
        }
        catch
        {
            // Best-effort permission preservation; known launchers are chmod'd by the update script.
        }
    }

    private static void TrySetExecutable(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }
        catch
        {
            // The script is invoked through bash, so missing +x is non-fatal.
        }
    }

    private static void ValidateHttpsUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new UpdateException("Update downloads must use HTTPS.");
        }
    }

    private static string BuildUnixScript(
        string platformId,
        int waitForProcessId,
        string packageRoot,
        string installRoot,
        string archivePath,
        string extractRoot,
        string logPath)
    {
        var script = new StringBuilder();
        script.AppendLine("#!/usr/bin/env bash");
        script.AppendLine("set -u");
        script.AppendLine($"exec >> {Sh(logPath)} 2>&1");
        script.AppendLine($"echo \"[update] waiting for pid {waitForProcessId}\"");
        script.AppendLine("for _ in $(seq 1 600); do");
        script.AppendLine($"  if ! kill -0 {waitForProcessId} 2>/dev/null; then break; fi");
        script.AppendLine("  sleep 0.2");
        script.AppendLine("done");
        script.AppendLine($"if kill -0 {waitForProcessId} 2>/dev/null; then");
        script.AppendLine("  echo \"[update] warning: game process did not exit within 120s; applying anyway\"");
        script.AppendLine("fi");
        script.AppendLine($"echo \"[update] copying {packageRoot} to {installRoot}\"");
        script.AppendLine($"if ! cp -Rf {Sh(packageRoot)}/. {Sh(installRoot)}/; then");
        script.AppendLine("  echo \"[update] copy failed\"");
        script.AppendLine("  exit 1");
        script.AppendLine("fi");

        if (platformId == UpdateInstallLayout.Linux)
        {
            script.AppendLine($"chmod +x {Sh(Path.Combine(installRoot, "Vibecraft.x86_64"))} 2>/dev/null || true");
            script.AppendLine($"chmod +x {Sh(Path.Combine(installRoot, "Vibecraft.sh"))} 2>/dev/null || true");
            script.AppendLine($"cd {Sh(installRoot)} || exit 1");
            script.AppendLine("if [ -x ./Vibecraft.sh ]; then");
            script.AppendLine("  nohup ./Vibecraft.sh >/dev/null 2>&1 &");
            script.AppendLine("elif [ -x ./Vibecraft.x86_64 ]; then");
            script.AppendLine("  nohup ./Vibecraft.x86_64 >/dev/null 2>&1 &");
            script.AppendLine("else");
            script.AppendLine("  echo \"[update] no Linux launcher found\"");
            script.AppendLine("  exit 1");
            script.AppendLine("fi");
        }
        else
        {
            var appPath = Path.Combine(installRoot, "Vibecraft.app");
            script.AppendLine($"chmod +x {Sh(Path.Combine(installRoot, "Vibecraft.command"))} 2>/dev/null || true");
            script.AppendLine($"chmod +x {Sh(appPath)}/Contents/MacOS/* 2>/dev/null || true");
            script.AppendLine($"if [ -d {Sh(appPath)} ]; then");
            script.AppendLine($"  if ! open {Sh(appPath)}; then");
            script.AppendLine($"    nohup {Sh(Path.Combine(appPath, "Contents", "MacOS", "Vibecraft"))} >/dev/null 2>&1 &");
            script.AppendLine("  fi");
            script.AppendLine("else");
            script.AppendLine("  echo \"[update] macOS app bundle missing\"");
            script.AppendLine("  exit 1");
            script.AppendLine("fi");
        }

        script.AppendLine($"rm -f {Sh(archivePath)} 2>/dev/null || true");
        script.AppendLine($"rm -rf {Sh(extractRoot)} 2>/dev/null || true");
        script.AppendLine("echo \"[update] done\"");
        return script.ToString();
    }

    private static string BuildWindowsScript(
        int waitForProcessId,
        string packageRoot,
        string installRoot,
        string archivePath,
        string extractRoot,
        string logPath)
    {
        var script = new StringBuilder();
        script.AppendLine("$ErrorActionPreference = 'Stop'");
        script.AppendLine($"$log = {Ps(logPath)}");
        script.AppendLine("function Write-UpdateLog([string]$message) {");
        script.AppendLine("  Add-Content -Path $log -Value (\"[{0}] {1}\" -f (Get-Date -Format o), $message)");
        script.AppendLine("}");
        script.AppendLine($"Write-UpdateLog 'waiting for pid {waitForProcessId}'");
        script.AppendLine($"Wait-Process -Id {waitForProcessId} -ErrorAction SilentlyContinue");
        script.AppendLine("Start-Sleep -Milliseconds 400");
        script.AppendLine("try {");
        script.AppendLine($"  Write-UpdateLog 'copying {packageRoot} to {installRoot}'");
        script.AppendLine($"  & robocopy.exe {Ps(packageRoot)} {Ps(installRoot)} /E /IS /NFL /NDL /NJH /NJS /NP | Out-Null");
        script.AppendLine("  if ($LASTEXITCODE -ge 8) {");
        script.AppendLine("    throw \"robocopy failed with exit code $LASTEXITCODE\"");
        script.AppendLine("  }");
        script.AppendLine($"  Write-UpdateLog 'launching {installRoot}\\Vibecraft.exe'");
        script.AppendLine($"  Start-Process -FilePath {Ps(Path.Combine(installRoot, "Vibecraft.exe"))} -WorkingDirectory {Ps(installRoot)}");
        script.AppendLine("  Write-UpdateLog 'done'");
        script.AppendLine($"  Remove-Item -Force -ErrorAction SilentlyContinue {Ps(archivePath)}");
        script.AppendLine($"  Remove-Item -Recurse -Force -ErrorAction SilentlyContinue {Ps(extractRoot)}");
        script.AppendLine("} catch {");
        script.AppendLine("  Write-UpdateLog (\"error: \" + $_.Exception.ToString())");
        script.AppendLine("  exit 1");
        script.AppendLine("}");
        return script.ToString();
    }

    private static string Sh(string value) => "'" + value.Replace("'", "'\"'\"'") + "'";

    private static string Ps(string value) => "'" + value.Replace("'", "''") + "'";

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
