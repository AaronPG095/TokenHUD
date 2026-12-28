using System.Text.Json;
using TokenHud.Core;
using TokenHud.Core.Handoff;

internal static class AntigravityTests
{
    public static async Task DiscoversAntigravityCatalogAndTitlesAsync()
    {
        var tempHome = Path.Combine(Path.GetTempPath(), $"tokenhud-agy-cat-{Guid.NewGuid():N}");
        var convId = Guid.NewGuid().ToString();
        var childId = Guid.NewGuid().ToString();
        try
        {
            var logsDir = Path.Combine(tempHome, "brain", convId, ".system_generated", "logs");
            var subagentsDir = Path.Combine(tempHome, "brain", convId, ".system_generated", "subagents");
            var childLogsDir = Path.Combine(tempHome, "brain", childId, ".system_generated", "logs");
            var annotationsDir = Path.Combine(tempHome, "annotations");
            Directory.CreateDirectory(logsDir);
            Directory.CreateDirectory(subagentsDir);
            Directory.CreateDirectory(childLogsDir);
            Directory.CreateDirectory(annotationsDir);

            await File.WriteAllTextAsync(Path.Combine(logsDir, "transcript.jsonl"), "{}\n");
            await File.WriteAllTextAsync(Path.Combine(childLogsDir, "transcript.jsonl"), "{}\n");
            await File.WriteAllTextAsync(Path.Combine(subagentsDir, $"{childId}.json"), "{\"role\":\"Researcher\"}");
            await File.WriteAllTextAsync(
                Path.Combine(annotationsDir, $"{convId}.pbtxt"),
                "title:\"Refactor \\\\ \\\"Auth\\\" Middleware\" archived:true last_user_view_time:{seconds:1794588706}\n");

            var catalog = await new AntigravityCatalog(new AntigravityPaths(tempHome)).LoadAsync();
            Require(catalog.DatabaseAvailable, "Antigravity catalog should report available when brain directory exists.");
            Require(catalog.Threads.Count == 2, $"Expected 2 Antigravity threads, got {catalog.Threads.Count}.");

            var parent = catalog.Threads.Single(t => t.Id == convId);
            Require(parent.Provider == "Antigravity", $"Expected Provider=Antigravity, got {parent.Provider}.");
            Require(parent.Title == "Refactor \\ \"Auth\" Middleware", $"Expected unescaped title, got '{parent.Title}'.");
            Require(parent.Archived, "Expected archived:true to be parsed.");

            var child = catalog.Threads.Single(t => t.Id == childId);
            Require(child.ParentThreadId == convId, $"Expected subagent ParentThreadId={convId}, got '{child.ParentThreadId}'.");
            Require(child.AgentRole == "Researcher", $"Expected subagent role, got '{child.AgentRole}'.");
        }
        finally
        {
            Directory.Delete(tempHome, recursive: true);
        }
    }

    public static async Task ReadsAntigravityUsageMetadataOnlyAsync()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tokenhud-agy-usage-{Guid.NewGuid():N}.jsonl");
        try
        {
            var lines = new[]
            {
                JsonSerializer.Serialize(new
                {
                    type = "SYSTEM_MESSAGE",
                    source = "SYSTEM",
                    created_at = "2026-11-26T10:00:00Z",
                    content = "SYSTEM_SECRET_SHOULD_BE_IGNORED",
                }),
                JsonSerializer.Serialize(new
                {
                    type = "USER_INPUT",
                    source = "USER_EXPLICIT",
                    created_at = "2026-11-26T10:00:01Z",
                    content = "USER_SECRET_SHOULD_BE_IGNORED",
                }),
                JsonSerializer.Serialize(new
                {
                    type = "PLANNER_RESPONSE",
                    source = "MODEL",
                    model = "gemini-4-hydrogen-medium",
                    input_tokens = 42_000,
                    cache_read_tokens = 12_000,
                    output_tokens = 800,
                    created_at = "2026-11-26T10:00:05Z",
                    content = "ASSISTANT_TEXT_IGNORED_IN_PASSIVE_MODE",
                }),
            };

            await File.WriteAllLinesAsync(tempFile, lines);
            var snapshots = await new AntigravityUsageReader().ReadRecentUsageAsync(tempFile);
            Require(snapshots.Count == 1, $"Expected 1 snapshot, got {snapshots.Count}.");
            var latest = snapshots[0];
            Require(latest.Context.InputTokens == 54_000, $"Expected 54,000 total input tokens, got {latest.Context.InputTokens}.");
            Require(latest.Context.CachedInputTokens == 12_000, $"Expected 12,000 cached tokens, got {latest.Context.CachedInputTokens}.");
            Require(latest.Context.NewInputTokens == 42_000, $"Expected 42,000 new input tokens, got {latest.Context.NewInputTokens}.");
            Require(latest.Context.OutputTokens == 800, $"Expected 800 output tokens, got {latest.Context.OutputTokens}.");
            Require(latest.Context.TotalTokens == 54_800, $"Expected 54,800 total tokens, got {latest.Context.TotalTokens}.");
            Require(!latest.Context.Reports(TokenFields.Reasoning), "Reasoning should not be marked reported.");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    public static async Task GeneratesHandoffFromAntigravityTranscriptAsync()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tokenhud-agy-handoff-{Guid.NewGuid():N}.jsonl");
        try
        {
            var lines = new[]
            {
                JsonSerializer.Serialize(new
                {
                    type = "SYSTEM_MESSAGE",
                    source = "SYSTEM",
                    created_at = "2026-11-26T10:00:00Z",
                    content = "HIDDEN_SYSTEM_DIRECTIVE",
                }),
                JsonSerializer.Serialize(new
                {
                    type = "USER_INPUT",
                    source = "USER_EXPLICIT",
                    created_at = "2026-11-26T10:00:01Z",
                    content = new[] { new { text = "Add Antigravity adapter support to TokenHUD." } },
                }),
                JsonSerializer.Serialize(new
                {
                    type = "GENERIC",
                    source = "MODEL",
                    created_at = "2026-11-26T10:00:02Z",
                    content = new
                    {
                        name = "edit_file",
                        path = "src/TokenHud.Core/AntigravityCatalog.cs",
                        output = "\u001b[31mError: CS1002 ; expected\u001b[0m",
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    type = "PLANNER_RESPONSE",
                    source = "MODEL",
                    model = "gemini-4-hydrogen-medium",
                    input_tokens = 64_000,
                    cache_read_tokens = 20_000,
                    output_tokens = 1_200,
                    created_at = "2026-11-26T10:00:05Z",
                    content = "Decided to keep AntigravityUsageReader metadata-only. Next: run SelfTest.",
                }),
            };

            await File.WriteAllLinesAsync(tempFile, lines);
            var doc = await new AntigravityTranscriptReader().ReadAsync(
                tempFile,
                new TranscriptMetadata("Antigravity", "Antigravity Adapter", null, null, null, null, null));
            var packet = new DeterministicHandoffGenerator().Generate(doc);

            Require(packet.Markdown.Contains("Antigravity", StringComparison.Ordinal), "Provider name missing.");
            Require(packet.Markdown.Contains("## Goal", StringComparison.Ordinal), "Goal section missing.");
            Require(packet.Markdown.Contains("## Exact Next Step", StringComparison.Ordinal), "Exact Next Step section missing.");
            Require(!packet.Markdown.Contains("HIDDEN_SYSTEM_DIRECTIVE", StringComparison.Ordinal), "System message leaked.");
            Require(!packet.Markdown.Contains("\u001b[", StringComparison.Ordinal), "ANSI escape not stripped.");
            Require(packet.Markdown.Contains("CS1002", StringComparison.Ordinal), "Error excerpt missing.");
            Require(packet.BeforeTokens == 85_200, $"Expected 85,200 before tokens, got {packet.BeforeTokens}.");
            Require(packet.EstimatedHandoffTokens <= 2_200, $"Handoff exceeded budget: {packet.EstimatedHandoffTokens}.");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    public static async Task MergesCodexAndAntigravityInSnapshotAsync()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"tokenhud-merge-{Guid.NewGuid():N}");
        var codexHome = Path.Combine(tempRoot, "codex");
        var agyHome = Path.Combine(tempRoot, "agy");
        var codexId = Guid.NewGuid().ToString();
        var agyId = Guid.NewGuid().ToString();
        try
        {
            Directory.CreateDirectory(Path.Combine(codexHome, "sessions"));
            var codexRollout = Path.Combine(codexHome, "sessions", $"rollout-{codexId}.jsonl");
            await File.WriteAllTextAsync(
                codexRollout,
                "{\"timestamp\":\"2026-11-26T09:00:00Z\",\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"info\":{\"last_token_usage\":{\"total_tokens\":50000,\"reasoning_output_tokens\":0}}}}\n");
            await File.WriteAllTextAsync(
                Path.Combine(codexHome, "session_index.jsonl"),
                JsonSerializer.Serialize(new { id = codexId, thread_name = "Codex Sample", updated_at = "2026-11-26T09:00:00Z" }) + "\n");

            var agyLogs = Path.Combine(agyHome, "brain", agyId, ".system_generated", "logs");
            var agyAnnotations = Path.Combine(agyHome, "annotations");
            Directory.CreateDirectory(agyLogs);
            Directory.CreateDirectory(agyAnnotations);
            await File.WriteAllTextAsync(
                Path.Combine(agyLogs, "transcript.jsonl"),
                "{\"type\":\"PLANNER_RESPONSE\",\"input_tokens\":30000,\"cache_read_tokens\":0,\"output_tokens\":500,\"created_at\":\"2026-11-26T10:00:00Z\"}\n");
            await File.WriteAllTextAsync(
                Path.Combine(agyAnnotations, $"{agyId}.pbtxt"),
                "title: \"Antigravity Sample\"\n");

            var builder = new SnapshotBuilder(
                new CodexCatalog(new CodexPaths(codexHome)),
                new UsageCache(new RolloutReader()),
                new AntigravityCatalog(new AntigravityPaths(agyHome)));

            var snapshot = await builder.BuildAsync(null, new BudgetPolicy(), includeArchived: false, search: null);
            Require(snapshot.RecentChats.Count == 2, $"Expected 2 merged recent chats, got {snapshot.RecentChats.Count}.");
            Require(snapshot.RecentChats.Any(c => c.Root.Provider == "Codex"), "Codex chat missing from merged snapshot.");
            Require(snapshot.RecentChats.Any(c => c.Root.Provider == "Antigravity"), "Antigravity chat missing from merged snapshot.");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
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
