using System.Globalization;
using System.Text.Json;
using Vibecraft.Sim.Data;

namespace Vibecraft.Tools.DataValidation;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            var options = Options.Parse(args);
            if (options.ShowHelp)
            {
                PrintUsage();
                return 0;
            }

            var dataRoot = ResolveDataRoot(options.DataRoot);
            if (options.WriteGoldenPath is not null)
            {
                var report = DataValidator.ValidateDataRoot(dataRoot);
                PrintReport(report, dataRoot, options.Quiet, options.Json);
                if (!report.Ok || report.SnapshotJson is null)
                {
                    return 1;
                }

                var goldenPath = Path.GetFullPath(options.WriteGoldenPath);
                var directory = Path.GetDirectoryName(goldenPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(goldenPath, report.SnapshotJson);
                if (!options.Quiet)
                {
                    Console.WriteLine($"golden snapshot written: {goldenPath} sha256={report.SnapshotHash}");
                }

                return 0;
            }

            var goldenToCheck = options.NoGolden
                ? null
                : options.GoldenPath ?? Path.Combine(dataRoot, "validation", "golden_snapshot.json");
            var validationReport = DataValidator.ValidateDataRoot(dataRoot, goldenToCheck);
            PrintReport(validationReport, dataRoot, options.Quiet, options.Json);
            if (options.SnapshotOutPath is not null && validationReport.SnapshotJson is not null)
            {
                var outPath = Path.GetFullPath(options.SnapshotOutPath);
                var directory = Path.GetDirectoryName(outPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(outPath, validationReport.SnapshotJson);
                if (!options.Quiet)
                {
                    Console.WriteLine($"snapshot written: {outPath}");
                }
            }

            return validationReport.Ok ? 0 : 1;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 2;
        }
    }

    private static void PrintReport(DataValidationReport report, string dataRoot, bool quiet, bool json)
    {
        if (json)
        {
            var payload = new
            {
                ok = report.Ok,
                dataRoot = Path.GetFullPath(dataRoot),
                snapshotHash = report.SnapshotHash,
                errorCount = report.ErrorCount,
                warningCount = report.WarningCount,
                issues = report.Issues.Select(issue => new
                {
                    severity = issue.Severity.ToString().ToLowerInvariant(),
                    code = issue.Code,
                    path = issue.Path,
                    message = issue.Message
                }).ToArray()
            };
            Console.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            return;
        }

        if (!quiet || !report.Ok)
        {
            foreach (var issue in report.Issues)
            {
                Console.WriteLine(
                    $"{issue.Severity.ToString().ToUpperInvariant()} [{issue.Code}] {issue.Path}: {issue.Message}");
            }
        }

        if (!quiet || !report.Ok)
        {
            Console.WriteLine(
                $"data-validator: {(report.Ok ? "ok" : "FAILED")} root={Path.GetFullPath(dataRoot)} " +
                $"errors={report.ErrorCount} warnings={report.WarningCount} snapshot={report.SnapshotHash}");
        }
    }

    private static string ResolveDataRoot(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "data"),
            Path.Combine(Directory.GetCurrentDirectory(), "data")
        };
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            candidates.Add(Path.Combine(directory.FullName, "data"));
            directory = directory.Parent;
        }

        directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            candidates.Add(Path.Combine(directory.FullName, "data"));
            directory = directory.Parent;
        }

        foreach (var candidate in candidates)
        {
            if (File.Exists(Path.Combine(candidate, "terrain", "movement_classes.json")))
            {
                return Path.GetFullPath(candidate);
            }
        }

        throw new DirectoryNotFoundException("Could not locate the data directory. Pass --data <path>.");
    }

    private static void PrintUsage()
    {
        Console.WriteLine(
            "Vibecraft.DataValidator - data and map validation CLI\n" +
            "\n" +
            "Usage:\n" +
            "  dotnet run --project tools/Vibecraft.DataValidator -- [options]\n" +
            "\n" +
            "Options:\n" +
            "  --data <path>          Data root to validate (default: copied data or ./data)\n" +
            "  --golden <path>        Golden snapshot file to compare (default: <data>/validation/golden_snapshot.json)\n" +
            "  --no-golden            Validate loaders/rules without golden snapshot comparison\n" +
            "  --write-golden <path>  Validate and write the current deterministic snapshot to <path>\n" +
            "  --snapshot-out <path>  Write the deterministic snapshot to <path>\n" +
            "  --json                 Emit the validation report as JSON\n" +
            "  --quiet                Only print issues/summary on failure (or when --write-golden)\n" +
            "  --help                 Show this help\n" +
            "\n" +
            "Exit codes: 0 = valid, 1 = validation errors or golden mismatch, 2 = usage/runtime error.");
    }

    private sealed class Options
    {
        public string? DataRoot { get; private set; }
        public string? GoldenPath { get; private set; }
        public bool NoGolden { get; private set; }
        public string? WriteGoldenPath { get; private set; }
        public string? SnapshotOutPath { get; private set; }
        public bool Json { get; private set; }
        public bool Quiet { get; private set; }
        public bool ShowHelp { get; private set; }

        public static Options Parse(string[] args)
        {
            var options = new Options();
            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--data":
                        options.DataRoot = ReadValue(args, ref i, "--data");
                        break;
                    case "--golden":
                        options.GoldenPath = ReadValue(args, ref i, "--golden");
                        break;
                    case "--no-golden":
                        options.NoGolden = true;
                        break;
                    case "--write-golden":
                        options.WriteGoldenPath = ReadValue(args, ref i, "--write-golden");
                        break;
                    case "--snapshot-out":
                        options.SnapshotOutPath = ReadValue(args, ref i, "--snapshot-out");
                        break;
                    case "--json":
                        options.Json = true;
                        break;
                    case "--quiet":
                        options.Quiet = true;
                        break;
                    case "--help":
                    case "-h":
                        options.ShowHelp = true;
                        break;
                    default:
                        throw new ArgumentException($"Unknown argument '{args[i]}'.");
                }
            }

            return options;
        }

        private static string ReadValue(string[] args, ref int index, string name)
        {
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"{name} expects a value.");
            }

            index++;
            return args[index];
        }
    }
}
