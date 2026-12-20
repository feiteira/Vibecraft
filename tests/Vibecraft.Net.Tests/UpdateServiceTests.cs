using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Vibecraft.Net.Updates;

namespace Vibecraft.Net.Tests;

public class UpdateServiceTests
{
    [Fact]
    public void GameVersion_ParsesTagsAndComparesNumerically()
    {
        Assert.True(GameVersion.TryParse("0.1.1-dev-7", out var dev));
        Assert.Equal("0.1.1", dev.ToDisplayString());
        Assert.True(GameVersion.TryParseReleaseTag("v0.1.2", out var tagged));
        Assert.Equal("0.1.2", tagged.ToDisplayString());
        Assert.False(GameVersion.TryParseReleaseTag("nightly", out _));
        Assert.False(GameVersion.TryParseReleaseTag("v0.1.2-rc1", out _));
        Assert.False(GameVersion.TryParse("not-a-version", out _));

        Assert.True(GameVersion.TryParse("0.1.10", out var newer));
        Assert.True(GameVersion.TryParse("0.1.9", out var older));
        Assert.True(newer > older);
        Assert.True(new GameVersion(1, 0, 0, 0) > new GameVersion(0, 99, 99, 99));
    }

    [Fact]
    public void GitHubReleaseEvaluation_IgnoresNightlyDraftAndPrerelease()
    {
        const string releases = """
        [
          {"tag_name":"nightly","name":"Nightly","draft":false,"prerelease":true,"html_url":"https://example.test/nightly","body":"nightly build","assets":[]},
          {"tag_name":"v100.0.0","name":"Nightly","draft":false,"prerelease":true,"html_url":"https://example.test/pre","body":"pre","assets":[]},
          {"tag_name":"v101.0.0","name":"Draft","draft":true,"prerelease":false,"html_url":"https://example.test/draft","body":"draft","assets":[]},
          {"tag_name":"v0.1.9","name":"Older","draft":false,"prerelease":false,"html_url":"https://example.test/old","body":"older","assets":[]},
          {"tag_name":"v0.1.10","name":"Vibecraft 0.1.10","draft":false,"prerelease":false,"html_url":"https://example.test/latest","body":"notes","assets":[
            {"name":"release-manifest.json","browser_download_url":"https://example.test/release-manifest.json","size":128}
          ]}
        ]
        """;

        var result = GitHubReleaseClient.EvaluateReleases(releases, "0.1.9");
        Assert.NotNull(result.Update);
        Assert.Equal("0.1.10", result.Update!.VersionLabel);
        Assert.Equal("v0.1.10", result.Update.TagName);
        Assert.Equal("Vibecraft 0.1.10", result.Update.ReleaseName);
        Assert.Equal("https://example.test/latest", result.Update.ReleaseUrl);
        Assert.NotNull(result.Update.FindAsset("release-manifest.json"));

        var upToDate = GitHubReleaseClient.EvaluateReleases(releases, "0.1.10");
        Assert.Null(upToDate.Update);
        Assert.False(upToDate.IsUpdateAvailable);
    }

    [Fact]
    public void ReleaseManifest_ParsesArtifactsAndValidatesHash()
    {
        var sha = new string('a', 64);
        var manifest = ReleaseManifest.Parse($$"""
        {
          "version": "0.2.0",
          "godotTemplateVersion": "4.7.2.stable.mono",
          "generatedAtUtc": "2026-12-20T00:00:00Z",
          "artifacts": [
            {"platform":"linux","packageRoot":"Vibecraft-0.2.0-linux-x86_64","launcher":"Vibecraft.sh","archive":"Vibecraft-0.2.0-linux-x86_64.tar.gz","sha256":"{{sha}}","bytes":11},
            {"platform":"windows","packageRoot":"Vibecraft-0.2.0-windows-x86_64","launcher":"Vibecraft.bat","archive":"Vibecraft-0.2.0-windows-x86_64.zip","sha256":"{{sha}}","bytes":12},
            {"platform":"macos","packageRoot":"Vibecraft-0.2.0-macos-universal","launcher":"Vibecraft.command","archive":"Vibecraft-0.2.0-macos-universal.zip","sha256":"{{sha}}","bytes":13}
          ]
        }
        """);

        Assert.Equal("0.2.0", manifest.Version);
        Assert.Equal(3, manifest.Artifacts.Count);
        Assert.Equal("Vibecraft-0.2.0-linux-x86_64.tar.gz", manifest.FindPlatform("linux")?.Archive);
        Assert.Equal(12, manifest.FindPlatform("windows")?.Bytes);
        Assert.NotNull(manifest.FindPlatform("macos"));

        Assert.Throws<UpdateException>(() => ReleaseManifest.Parse(
            """{"version":"0.2.0","artifacts":[{"platform":"linux","archive":"a.tar.gz","sha256":"nope","bytes":1}]}"""));
    }

    [Fact]
    public async Task DownloadAndPrepare_VerifiesZipAndStagesWindowsPackage()
    {
        var zipBytes = BuildZip(new Dictionary<string, string>
        {
            ["Vibecraft-999.0.0-windows-x86_64/Vibecraft.exe"] = "exe",
            ["Vibecraft-999.0.0-windows-x86_64/Vibecraft.pck"] = "pck",
            ["Vibecraft-999.0.0-windows-x86_64/Vibecraft.bat"] = "bat",
            ["Vibecraft-999.0.0-windows-x86_64/data/sample.txt"] = "data"
        });
        var sha = Convert.ToHexString(SHA256.HashData(zipBytes)).ToLowerInvariant();
        var manifestJson = $$"""
        {
          "version": "999.0.0",
          "artifacts": [
            {"platform":"windows","packageRoot":"Vibecraft-999.0.0-windows-x86_64","launcher":"Vibecraft.bat","archive":"Vibecraft-999.0.0-windows-x86_64.zip","sha256":"{{sha}}","bytes":{{zipBytes.Length}}}
          ]
        }
        """;
        var manifestBytes = Encoding.UTF8.GetBytes(manifestJson);
        var archiveUrl = "https://example.test/Vibecraft-999.0.0-windows-x86_64.zip";
        var manifestUrl = "https://example.test/release-manifest.json";
        var handler = new StubHandler(new Dictionary<string, byte[]>
        {
            [manifestUrl] = manifestBytes,
            [archiveUrl] = zipBytes
        });
        using var httpClient = new HttpClient(handler);
        var update = new AvailableUpdate(
            new GameVersion(999, 0, 0, 0),
            "999.0.0",
            "v999.0.0",
            "Vibecraft 999.0.0",
            "https://example.test/release",
            "notes",
            null,
            new[]
            {
                new ReleaseAssetInfo("release-manifest.json", manifestUrl, manifestBytes.Length, null),
                new ReleaseAssetInfo("Vibecraft-999.0.0-windows-x86_64.zip", archiveUrl, zipBytes.Length, null)
            });
        var staging = Path.Combine(Path.GetTempPath(), $"vibecraft-update-test-{Guid.NewGuid():N}");
        var stages = new List<UpdateProgressStage>();
        try
        {
            var prepared = await UpdatePackageService.DownloadAndPrepareAsync(
                update,
                UpdateInstallLayout.Windows,
                staging,
                httpClient,
                progress => stages.Add(progress.Stage));

            Assert.Equal(Path.Combine(staging, "extracted", "Vibecraft-999.0.0-windows-x86_64"), prepared.PackageRoot);
            Assert.True(File.Exists(Path.Combine(prepared.PackageRoot, "Vibecraft.exe")));
            Assert.True(File.Exists(Path.Combine(prepared.PackageRoot, "Vibecraft.pck")));
            Assert.True(File.Exists(Path.Combine(prepared.PackageRoot, "data", "sample.txt")));
            Assert.True(File.Exists(prepared.ArchivePath));
            Assert.Contains(UpdateProgressStage.DownloadingArchive, stages);
            Assert.Contains(UpdateProgressStage.Extracting, stages);
            Assert.Contains(UpdateProgressStage.Ready, stages);
            Assert.NotNull(prepared.Manifest.FindPlatform(UpdateInstallLayout.Windows));
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    [Fact]
    public async Task DownloadAndPrepare_ExtractsLinuxTarGzAndPreservesLauncherMode()
    {
        var tarBytes = BuildTarGz(new Dictionary<string, (string Content, UnixFileMode Mode)>
        {
            ["Vibecraft-999.0.0-linux-x86_64/Vibecraft.x86_64"] = ("exe", UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute),
            ["Vibecraft-999.0.0-linux-x86_64/Vibecraft.pck"] = ("pck", UnixFileMode.UserRead | UnixFileMode.UserWrite),
            ["Vibecraft-999.0.0-linux-x86_64/Vibecraft.sh"] = ("#!/bin/sh\nexec ./Vibecraft.x86_64\n", UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute),
            ["Vibecraft-999.0.0-linux-x86_64/data/sample.txt"] = ("data", UnixFileMode.UserRead | UnixFileMode.UserWrite)
        });
        var sha = Convert.ToHexString(SHA256.HashData(tarBytes)).ToLowerInvariant();
        var manifestBytes = Encoding.UTF8.GetBytes($$"""
        {"version":"999.0.0","artifacts":[{"platform":"linux","packageRoot":"Vibecraft-999.0.0-linux-x86_64","launcher":"Vibecraft.sh","archive":"Vibecraft-999.0.0-linux-x86_64.tar.gz","sha256":"{{sha}}","bytes":{{tarBytes.Length}}}]}
        """);
        var manifestUrl = "https://example.test/release-manifest.json";
        var archiveUrl = "https://example.test/Vibecraft-999.0.0-linux-x86_64.tar.gz";
        var handler = new StubHandler(new Dictionary<string, byte[]>
        {
            [manifestUrl] = manifestBytes,
            [archiveUrl] = tarBytes
        });
        using var httpClient = new HttpClient(handler);
        var update = new AvailableUpdate(
            new GameVersion(999, 0, 0, 0),
            "999.0.0",
            "v999.0.0",
            "Vibecraft 999.0.0",
            "https://example.test/release",
            "notes",
            null,
            new[]
            {
                new ReleaseAssetInfo("release-manifest.json", manifestUrl, manifestBytes.Length, null),
                new ReleaseAssetInfo("Vibecraft-999.0.0-linux-x86_64.tar.gz", archiveUrl, tarBytes.Length, null)
            });
        var root = Path.Combine(Path.GetTempPath(), $"vibecraft-update-linux-{Guid.NewGuid():N}");
        var staging = Path.Combine(root, "staging");
        var installRoot = Path.Combine(root, "install");
        try
        {
            var prepared = await UpdatePackageService.DownloadAndPrepareAsync(
                update,
                UpdateInstallLayout.Linux,
                staging,
                httpClient);
            Assert.Equal(
                Path.Combine(staging, "extracted", "Vibecraft-999.0.0-linux-x86_64"),
                prepared.PackageRoot);
            Assert.True(File.Exists(Path.Combine(prepared.PackageRoot, "Vibecraft.x86_64")));
            Assert.True(File.Exists(Path.Combine(prepared.PackageRoot, "Vibecraft.pck")));
            if (!OperatingSystem.IsWindows())
            {
                var launcherMode = File.GetUnixFileMode(Path.Combine(prepared.PackageRoot, "Vibecraft.sh"));
                Assert.True((launcherMode & UnixFileMode.UserExecute) != 0);
            }

            Directory.CreateDirectory(installRoot);
            Directory.CreateDirectory(Path.Combine(installRoot, "data"));
            File.WriteAllText(Path.Combine(installRoot, "Vibecraft.x86_64"), "old");
            File.WriteAllText(Path.Combine(installRoot, "Vibecraft.pck"), "old");
            File.WriteAllText(Path.Combine(installRoot, "Vibecraft.sh"), "old");
            var plan = UpdatePackageService.CreateLaunchPlan(prepared, installRoot, 4321);
            Assert.Equal("/bin/bash", plan.FileName);
            var script = File.ReadAllText(plan.ScriptPath);
            Assert.Contains("kill -0 4321", script);
            Assert.Contains("cp -Rf", script);
            Assert.Contains("Vibecraft.sh", script);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task DownloadAndPrepare_RejectsChecksumMismatchAndUnsafeEntries()
    {
        var badZip = BuildZip(new Dictionary<string, string>
        {
            ["Vibecraft-999.0.0-windows-x86_64/Vibecraft.exe"] = "exe",
            ["Vibecraft-999.0.0-windows-x86_64/Vibecraft.pck"] = "pck"
        });
        var badSha = new string('0', 64);
        var manifestJson = $$"""
        {"version":"999.0.0","artifacts":[{"platform":"windows","archive":"Vibecraft-999.0.0-windows-x86_64.zip","sha256":"{{badSha}}","bytes":{{badZip.Length}}}]}
        """;
        var manifestBytes = Encoding.UTF8.GetBytes(manifestJson);
        var manifestUrl = "https://example.test/release-manifest.json";
        var archiveUrl = "https://example.test/Vibecraft-999.0.0-windows-x86_64.zip";
        var handler = new StubHandler(new Dictionary<string, byte[]>
        {
            [manifestUrl] = manifestBytes,
            [archiveUrl] = badZip
        });
        using var httpClient = new HttpClient(handler);
        var update = new AvailableUpdate(
            new GameVersion(999, 0, 0, 0),
            "999.0.0",
            "v999.0.0",
            "Vibecraft 999.0.0",
            "https://example.test/release",
            "notes",
            null,
            new[]
            {
                new ReleaseAssetInfo("release-manifest.json", manifestUrl, manifestBytes.Length, null),
                new ReleaseAssetInfo("Vibecraft-999.0.0-windows-x86_64.zip", archiveUrl, badZip.Length, null)
            });
        var staging = Path.Combine(Path.GetTempPath(), $"vibecraft-update-bad-{Guid.NewGuid():N}");
        await Assert.ThrowsAsync<UpdateException>(() => UpdatePackageService.DownloadAndPrepareAsync(
            update,
            UpdateInstallLayout.Windows,
            staging,
            httpClient));
        Assert.False(Directory.Exists(staging));

        // Unsafe traversal entries must be rejected before writing outside staging.
        var maliciousZip = BuildZip(new Dictionary<string, string>
        {
            ["../escaped.txt"] = "nope",
            ["Vibecraft-999.0.0-windows-x86_64/Vibecraft.exe"] = "exe"
        });
        var maliciousSha = Convert.ToHexString(SHA256.HashData(maliciousZip)).ToLowerInvariant();
        var maliciousManifest = Encoding.UTF8.GetBytes($$"""
        {"version":"999.0.0","artifacts":[{"platform":"windows","archive":"Vibecraft-999.0.0-windows-x86_64.zip","sha256":"{{maliciousSha}}","bytes":{{maliciousZip.Length}}}]}
        """);
        var maliciousHandler = new StubHandler(new Dictionary<string, byte[]>
        {
            [manifestUrl] = maliciousManifest,
            [archiveUrl] = maliciousZip
        });
        using var maliciousClient = new HttpClient(maliciousHandler);
        var maliciousUpdate = update with
        {
            Assets = new[]
            {
                new ReleaseAssetInfo("release-manifest.json", manifestUrl, maliciousManifest.Length, null),
                new ReleaseAssetInfo("Vibecraft-999.0.0-windows-x86_64.zip", archiveUrl, maliciousZip.Length, null)
            }
        };
        var maliciousStaging = Path.Combine(Path.GetTempPath(), $"vibecraft-update-evil-{Guid.NewGuid():N}");
        await Assert.ThrowsAsync<UpdateException>(() => UpdatePackageService.DownloadAndPrepareAsync(
            maliciousUpdate,
            UpdateInstallLayout.Windows,
            maliciousStaging,
            maliciousClient));
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "escaped.txt")));
        Assert.False(Directory.Exists(maliciousStaging));
    }

    [Fact]
    public void InstallLayout_RecognizesPackagedLayoutsAndCreatesLaunchPlan()
    {
        var root = Path.Combine(Path.GetTempPath(), $"vibecraft-layout-{Guid.NewGuid():N}");
        try
        {
            var linuxRoot = Path.Combine(root, "linux");
            Directory.CreateDirectory(linuxRoot);
            Directory.CreateDirectory(Path.Combine(linuxRoot, "data"));
            File.WriteAllText(Path.Combine(linuxRoot, "Vibecraft.x86_64"), "exe");
            File.WriteAllText(Path.Combine(linuxRoot, "Vibecraft.pck"), "pck");
            File.WriteAllText(Path.Combine(linuxRoot, "Vibecraft.sh"), "#!/bin/sh\n");
            Assert.True(UpdateInstallLayout.ValidateInstallRoot(UpdateInstallLayout.Linux, linuxRoot));
            Assert.Equal(linuxRoot, UpdateInstallLayout.ResolveInstallRoot(
                UpdateInstallLayout.Linux,
                Path.Combine(linuxRoot, "Vibecraft.x86_64")));

            var macRoot = Path.Combine(root, "macos");
            var macApp = Path.Combine(macRoot, "Vibecraft.app");
            var macResources = Path.Combine(macApp, "Contents", "Resources");
            var macMacOs = Path.Combine(macApp, "Contents", "MacOS");
            Directory.CreateDirectory(macResources);
            Directory.CreateDirectory(macMacOs);
            Directory.CreateDirectory(Path.Combine(macRoot, "data"));
            File.WriteAllText(Path.Combine(macResources, "Vibecraft.pck"), "pck");
            File.WriteAllText(Path.Combine(macRoot, "Vibecraft.command"), "#!/bin/sh\n");
            var macExe = Path.Combine(macMacOs, "Vibecraft");
            File.WriteAllText(macExe, "exe");
            Assert.Equal(macRoot, UpdateInstallLayout.ResolveInstallRoot(UpdateInstallLayout.MacOS, macExe));

            var windowsRoot = Path.Combine(root, "windows");
            Directory.CreateDirectory(windowsRoot);
            Directory.CreateDirectory(Path.Combine(windowsRoot, "data"));
            File.WriteAllText(Path.Combine(windowsRoot, "Vibecraft.exe"), "exe");
            File.WriteAllText(Path.Combine(windowsRoot, "Vibecraft.pck"), "pck");
            File.WriteAllText(Path.Combine(windowsRoot, "Vibecraft.bat"), "@echo off\r\n");
            Assert.True(UpdateInstallLayout.ValidateInstallRoot(UpdateInstallLayout.Windows, windowsRoot));
            Assert.Null(UpdateInstallLayout.ResolveInstallRoot(
                UpdateInstallLayout.Windows,
                Path.Combine(root, "godot.exe")));

            var staging = Path.Combine(root, "staging");
            var packageRoot = Path.Combine(staging, "extracted", "Vibecraft-999.0.0-windows-x86_64");
            Directory.CreateDirectory(packageRoot);
            Directory.CreateDirectory(Path.Combine(packageRoot, "data"));
            File.WriteAllText(Path.Combine(packageRoot, "Vibecraft.exe"), "new-exe");
            File.WriteAllText(Path.Combine(packageRoot, "Vibecraft.pck"), "new-pck");
            File.WriteAllText(Path.Combine(packageRoot, "Vibecraft.bat"), "@echo off\r\n");
            var prepared = new PreparedUpdate(
                new AvailableUpdate(new GameVersion(999, 0, 0, 0), "999.0.0", "v999.0.0", "Vibecraft", "https://example.test", "", null, Array.Empty<ReleaseAssetInfo>()),
                new ReleaseManifest("999.0.0", "", "", Array.Empty<ReleaseArtifactInfo>()),
                new ReleaseArtifactInfo("windows", "Vibecraft-999.0.0-windows-x86_64", "Vibecraft.bat", "Vibecraft-999.0.0-windows-x86_64.zip", new string('a', 64), 1),
                UpdateInstallLayout.Windows,
                Path.Combine(staging, "Vibecraft-999.0.0-windows-x86_64.zip"),
                Path.Combine(staging, "extracted"),
                packageRoot,
                staging);
            var plan = UpdatePackageService.CreateLaunchPlan(prepared, windowsRoot, 1234);
            Assert.Equal("powershell.exe", plan.FileName);
            Assert.True(File.Exists(plan.ScriptPath));
            var script = File.ReadAllText(plan.ScriptPath);
            Assert.Contains("Wait-Process -Id 1234", script);
            Assert.Contains("robocopy.exe", script);
            Assert.Contains("Vibecraft.exe", script);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static byte[] BuildTarGz(IReadOnlyDictionary<string, (string Content, UnixFileMode Mode)> entries)
    {
        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.Fastest, leaveOpen: true))
        using (var writer = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: true))
        {
            foreach (var (name, (content, mode)) in entries)
            {
                var entry = new PaxTarEntry(TarEntryType.RegularFile, name)
                {
                    DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content)),
                    Mode = mode
                };
                writer.WriteEntry(entry);
            }
        }

        return stream.ToArray();
    }

    private static byte[] BuildZip(IReadOnlyDictionary<string, string> entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8, leaveOpen: false);
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, byte[]> _responses;

        public StubHandler(Dictionary<string, byte[]> responses)
        {
            _responses = responses;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri is not null &&
                _responses.TryGetValue(request.RequestUri.ToString(), out var body))
            {
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(body)
                };
                response.Content.Headers.ContentLength = body.Length;
                return Task.FromResult(response);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
