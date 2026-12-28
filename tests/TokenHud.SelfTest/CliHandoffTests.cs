using System.Diagnostics;
using TokenHud.Core.Handoff;

internal static class CliHandoffTests
{
    public static async Task AutoDetectsAllSupportedProvidersAsync()
    {
        var tempDir = Directory.CreateTempSubdirectory("tokenhud-autodetect-");
        try
        {
            var codexFile = Path.Combine(tempDir.FullName, "a.jsonl");
            var agyFile = Path.Combine(tempDir.FullName, "b.jsonl");
            var claudeFile = Path.Combine(tempDir.FullName, "c.jsonl");

            await File.WriteAllTextAsync(codexFile, "{\"type\":\"session_meta\",\"payload\":{\"cwd\":\"C:/work\"}}\n");
            await File.WriteAllTextAsync(agyFile, "{\"type\":\"PLANNER_RESPONSE\",\"input_tokens\":100}\n");
            await File.WriteAllTextAsync(claudeFile, "{\"type\":\"user\",\"message\":{\"role\":\"user\",\"content\":\"hi\"}}\n");

            Require(HandoffAutoDetector.ResolveReader(codexFile).ProviderName == "Codex", "Codex auto-detection failed.");
            Require(HandoffAutoDetector.ResolveReader(agyFile).ProviderName == "Antigravity", "Antigravity auto-detection failed.");
            Require(HandoffAutoDetector.ResolveReader(claudeFile).ProviderName == "Claude Code", "Claude Code auto-detection failed.");

            Require(HandoffAutoDetector.ResolveReader(codexFile, "antigravity").ProviderName == "Antigravity", "Explicit override failed.");

            var threw = false;
            try
            {
                _ = HandoffAutoDetector.ResolveReader(codexFile, "unknown-client");
            }
            catch (ArgumentException)
            {
                threw = true;
            }

            Require(threw, "Unknown provider should throw ArgumentException.");
        }
        finally
        {
            tempDir.Delete(recursive: true);
        }
    }

    public static async Task RunsTokenHudCliEndToEndAsync()
    {
        var cliDll = FindCliDll();
        Require(cliDll is not null, "Built tokenhud-cli.dll was not found.");

        var tempDir = Directory.CreateTempSubdirectory("tokenhud-cli-e2e-");
        try
        {
            var inputFile = Path.Combine(tempDir.FullName, "codex.jsonl");
            var outFile = Path.Combine(tempDir.FullName, "packet.md");
            await File.WriteAllLinesAsync(inputFile,
            [
                "{\"type\":\"session_meta\",\"payload\":{\"cwd\":\"C:/Work/Demo\"}}",
                "{\"type\":\"response_item\",\"payload\":{\"type\":\"message\",\"role\":\"user\",\"content\":[{\"type\":\"input_text\",\"text\":\"Verify CLI end-to-end.\"}]}}",
                "{\"type\":\"response_item\",\"payload\":{\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"output_text\",\"text\":\"CLI verified cleanly. Next: run release checks.\"}]}}",
            ]);

            var okExit = await RunDotnetAsync($"\"{cliDll}\" handoff \"{inputFile}\" --title \"CLI E2E\" --out \"{outFile}\"");
            Require(okExit == 0, $"Expected tokenhud-cli exit 0, got {okExit}.");
            Require(File.Exists(outFile), "Expected --out Markdown file to be written.");
            var markdown = await File.ReadAllTextAsync(outFile);
            Require(markdown.Contains("# Session Handoff — CLI E2E", StringComparison.Ordinal), "CLI output header missing.");
            Require(markdown.Contains("## Goal", StringComparison.Ordinal) && markdown.Contains("## Exact Next Step", StringComparison.Ordinal),
                "CLI output missing required Markdown sections.");

            var missingExit = await RunDotnetAsync($"\"{cliDll}\" handoff \"{Path.Combine(tempDir.FullName, "missing.jsonl")}\"");
            Require(missingExit != 0, "Expected non-zero exit code for missing input file.");
        }
        finally
        {
            tempDir.Delete(recursive: true);
        }
    }

    private static string? FindCliDll()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "TokenHud.Cli", "bin", "Debug", "net10.0", "tokenhud-cli.dll");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private static async Task<int> RunDotnetAsync(string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        }) ?? throw new InvalidOperationException("Failed to start dotnet process.");

        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
