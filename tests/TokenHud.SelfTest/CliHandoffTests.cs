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

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
