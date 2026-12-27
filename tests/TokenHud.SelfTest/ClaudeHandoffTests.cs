using System.Text.Json;
using TokenHud.Core.Handoff;

internal static class ClaudeHandoffTests
{
    public static async Task GeneratesLeanStatePacketFromClaudeTranscriptAsync()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tokenhud-claude-{Guid.NewGuid():N}.jsonl");
        try
        {
            var hugeDump = new string('Z', 10_000);
            var lines = new[]
            {
                JsonSerializer.Serialize(new
                {
                    type = "system",
                    timestamp = "2026-12-27T10:00:00Z",
                    message = new { role = "system", content = "HIDDEN_CLAUDE_SYSTEM_NOTE" },
                }),
                JsonSerializer.Serialize(new
                {
                    type = "user",
                    cwd = @"C:\Work\SampleApp",
                    gitBranch = "feat/cache-layer",
                    timestamp = "2026-12-27T10:00:01Z",
                    message = new
                    {
                        role = "user",
                        content = "Add retry backoff to src/HttpClientWrapper.cs.",
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    type = "assistant",
                    timestamp = "2026-12-27T10:00:05Z",
                    message = new
                    {
                        role = "assistant",
                        model = "claude-sonnet-4-5",
                        content = new object[]
                        {
                            new { type = "thinking", thinking = "SECRET_THINKING_TRACE" },
                            new
                            {
                                type = "tool_use",
                                id = "toolu_edit_1",
                                name = "Edit",
                                input = new { file_path = "src/HttpClientWrapper.cs" },
                            },
                            new
                            {
                                type = "tool_use",
                                id = "toolu_bash_1",
                                name = "Bash",
                                input = new { command = "dotnet test" },
                            },
                        },
                        usage = new
                        {
                            input_tokens = 1_500,
                            cache_read_input_tokens = 80_000,
                            cache_creation_input_tokens = 4_000,
                            output_tokens = 500,
                        },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    type = "user",
                    timestamp = "2026-12-27T10:00:06Z",
                    message = new
                    {
                        role = "user",
                        content = new object[]
                        {
                            new { type = "tool_result", tool_use_id = "toolu_edit_1", content = hugeDump },
                            new
                            {
                                type = "tool_result",
                                tool_use_id = "toolu_bash_1",
                                is_error = true,
                                content = "\u001b[31mError: TimeoutException in RetryTests\u001b[0m\nProcess exited with code 1",
                            },
                        },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    type = "assistant",
                    timestamp = "2026-12-27T10:00:09Z",
                    message = new
                    {
                        role = "assistant",
                        model = "claude-sonnet-4-5",
                        content = new object[]
                        {
                            new
                            {
                                type = "text",
                                text = "Decided to use exponential backoff capped at 30s. Next: update RetryTests timeout assertion.",
                            },
                        },
                        usage = new
                        {
                            input_tokens = 2_000,
                            cache_read_input_tokens = 84_000,
                            cache_creation_input_tokens = 1_000,
                            output_tokens = 400,
                        },
                    },
                }),
            };

            await File.WriteAllLinesAsync(tempFile, lines);

            var doc = await new ClaudeCodeTranscriptReader().ReadAsync(
                tempFile,
                new TranscriptMetadata("Claude Code", "Retry Backoff", null, null, null, null, null));
            var packet = new DeterministicHandoffGenerator().Generate(doc);

            Require(doc.Metadata.Model == "claude-sonnet-4-5", $"Expected model claude-sonnet-4-5, got '{doc.Metadata.Model}'.");
            Require(doc.Metadata.GitBranch == "feat/cache-layer", $"Expected gitBranch feat/cache-layer, got '{doc.Metadata.GitBranch}'.");
            Require(packet.Markdown.Contains("Claude Code", StringComparison.Ordinal), "Provider name missing.");
            Require(packet.Markdown.Contains("## Goal", StringComparison.Ordinal), "Goal section missing.");
            Require(packet.Markdown.Contains("## Current State", StringComparison.Ordinal), "Current State section missing.");
            Require(packet.Markdown.Contains("## Files Touched", StringComparison.Ordinal), "Files Touched section missing.");
            Require(packet.Markdown.Contains("## Key Decisions", StringComparison.Ordinal), "Key Decisions section missing.");
            Require(packet.Markdown.Contains("## Open Blockers", StringComparison.Ordinal), "Open Blockers section missing.");
            Require(packet.Markdown.Contains("## Exact Next Step", StringComparison.Ordinal), "Exact Next Step section missing.");
            Require(!packet.Markdown.Contains("HIDDEN_CLAUDE_SYSTEM_NOTE", StringComparison.Ordinal), "System entry leaked.");
            Require(!packet.Markdown.Contains("SECRET_THINKING_TRACE", StringComparison.Ordinal), "Thinking trace leaked.");
            Require(!packet.Markdown.Contains("\u001b[", StringComparison.Ordinal), "ANSI escape not stripped.");
            Require(!packet.Markdown.Contains(hugeDump, StringComparison.Ordinal), "Raw tool dump leaked.");
            Require(packet.Markdown.Contains("`src/HttpClientWrapper.cs` (modified)", StringComparison.Ordinal), "Modified file tag missing.");
            Require(packet.Markdown.Contains("TimeoutException", StringComparison.Ordinal), "Error excerpt missing.");
            Require(packet.BeforeTokens == 87_400, $"Expected 87,400 before tokens, got {packet.BeforeTokens}.");
            Require(packet.EstimatedHandoffTokens <= 2_200, $"Handoff exceeded budget: {packet.EstimatedHandoffTokens}.");
            Require(packet.ReductionPercent > 90, $"Expected >90% reduction, got {packet.ReductionPercent}.");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    public static async Task HandlesMissingEmptyAndMalformedClaudeLogsAsync()
    {
        var reader = new ClaudeCodeTranscriptReader();

        var missingDoc = await reader.ReadAsync(Path.Combine(Path.GetTempPath(), $"missing-claude-{Guid.NewGuid():N}.jsonl"));
        Require(missingDoc.Warnings.Count > 0, "Missing Claude file should produce a warning.");

        var emptyFile = Path.Combine(Path.GetTempPath(), $"tokenhud-claude-empty-{Guid.NewGuid():N}.jsonl");
        var malformedFile = Path.Combine(Path.GetTempPath(), $"tokenhud-claude-bad-{Guid.NewGuid():N}.jsonl");
        try
        {
            await File.WriteAllTextAsync(emptyFile, string.Empty);
            var emptyDoc = await reader.ReadAsync(emptyFile);
            Require(emptyDoc.Warnings.Count > 0, "Empty Claude file should produce a warning.");

            await File.WriteAllLinesAsync(malformedFile,
            [
                "{broken-json",
                JsonSerializer.Serialize(new
                {
                    type = "user",
                    timestamp = "2026-12-27T10:00:00Z",
                    message = new { role = "user", content = "Valid Claude message after broken line" },
                }),
            ]);
            var malformedDoc = await reader.ReadAsync(malformedFile);
            Require(malformedDoc.Warnings.Any(w => w.Contains("malformed", StringComparison.OrdinalIgnoreCase)), "Malformed warning missing.");
            Require(malformedDoc.Turns.Count == 1, "Valid Claude turn after malformed line was lost.");
        }
        finally
        {
            File.Delete(emptyFile);
            File.Delete(malformedFile);
        }
    }

    public static async Task EnforcesClaudeHandoffMaxTokenBudgetAsync()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tokenhud-claude-budget-{Guid.NewGuid():N}.jsonl");
        try
        {
            var longText = string.Join(' ', Enumerable.Repeat("constraint", 600));
            var lines = new[]
            {
                JsonSerializer.Serialize(new
                {
                    type = "user",
                    timestamp = "2026-12-27T10:00:00Z",
                    message = new { role = "user", content = longText },
                }),
                JsonSerializer.Serialize(new
                {
                    type = "assistant",
                    timestamp = "2026-12-27T10:00:01Z",
                    message = new
                    {
                        role = "assistant",
                        content = new[] { new { type = "text", text = longText } },
                    },
                }),
            };

            await File.WriteAllLinesAsync(tempFile, lines);
            var doc = await new ClaudeCodeTranscriptReader().ReadAsync(tempFile);
            var packet = new DeterministicHandoffGenerator().Generate(doc, new HandoffOptions(MaxEstimatedTokens: 550));
            Require(packet.EstimatedHandoffTokens <= 550, $"Expected <= 550 tokens, got {packet.EstimatedHandoffTokens}.");
        }
        finally
        {
            File.Delete(tempFile);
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
