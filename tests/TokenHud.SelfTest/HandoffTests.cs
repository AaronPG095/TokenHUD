using System.Text.Json;
using TokenHud.Core;
using TokenHud.Core.Handoff;

internal static class HandoffTests
{
    public static async Task GeneratesLeanStatePacketFromCodexRolloutAsync()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tokenhud-handoff-{Guid.NewGuid():N}.jsonl");
        try
        {
            var hugeDump = new string('X', 12_000);
            var lines = new[]
            {
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:00Z",
                    type = "session_meta",
                    payload = new
                    {
                        cwd = @"C:\Work\SampleRepo",
                        git = new { branch = "feat/auth-refresh" },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:01Z",
                    type = "turn_context",
                    payload = new
                    {
                        cwd = @"C:\Work\SampleRepo",
                        model = "gpt-5.4-codex",
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:02Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "message",
                        role = "developer",
                        content = new[] { new { type = "input_text", text = "SECRET_DEVELOPER_SYSTEM_INSTRUCTION" } },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:03Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "reasoning",
                        summary = new[] { "SECRET_REASONING_TRACE" },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:04Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "message",
                        role = "user",
                        content = new[] { new { type = "input_text", text = "Implement token refresh rotation in src/Auth.cs." } },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:05Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "custom_tool_call",
                        call_id = "call_read_1",
                        name = "read_file",
                        input = "{\"path\":\"README.md\"}",
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:06Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "custom_tool_call_output",
                        call_id = "call_read_1",
                        output = hugeDump,
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:07Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "custom_tool_call",
                        call_id = "call_patch_1",
                        name = "apply_patch",
                        input = "*** Begin Patch\n*** Update File: src/Auth.cs\n@@\n-old\n+new\n*** End Patch",
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:08Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "custom_tool_call_output",
                        call_id = "call_patch_1",
                        output = "Updated src/Auth.cs",
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:09Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "custom_tool_call",
                        call_id = "call_test_1",
                        name = "exec_command",
                        input = "{\"cmd\":\"dotnet test\"}",
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:10Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "custom_tool_call_output",
                        call_id = "call_test_1",
                        output = "\u001b[31mError: RefreshTokenExpiredException in AuthTests\u001b[0m\nProcess exited with code 1",
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:11Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "message",
                        role = "user",
                        content = new[] { new { type = "input_text", text = "Keep sliding expiration disabled; fix the test instead." } },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:12Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "message",
                        role = "user",
                        content = new[] { new { type = "input_text", text = "Also add a regression test for revoked tokens." } },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:13Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "message",
                        role = "assistant",
                        content = new[] { new { type = "output_text", text = "Decided to keep sliding expiration off and updated src/Auth.cs. Next: fix AuthTests and add the revoked-token test." } },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:14Z",
                    type = "event_msg",
                    payload = new
                    {
                        type = "token_count",
                        info = new
                        {
                            last_token_usage = new
                            {
                                input_tokens = 90_000,
                                cached_input_tokens = 60_000,
                                cache_write_input_tokens = 0,
                                output_tokens = 6_000,
                                reasoning_output_tokens = 1_000,
                                total_tokens = 96_000,
                            },
                        },
                    },
                }),
            };

            await File.WriteAllLinesAsync(tempFile, lines);

            var reader = new CodexRolloutTranscriptReader();
            var doc = await reader.ReadAsync(
                tempFile,
                new TranscriptMetadata("Codex", "Auth Refresh Rotation", null, null, null, null, null));
            var packet = new DeterministicHandoffGenerator().Generate(doc);

            Require(packet.Markdown.Contains("## Goal", StringComparison.Ordinal), "Missing Goal section.");
            Require(packet.Markdown.Contains("## Current State", StringComparison.Ordinal), "Missing Current State section.");
            Require(packet.Markdown.Contains("## Files Touched", StringComparison.Ordinal), "Missing Files Touched section.");
            Require(packet.Markdown.Contains("## Key Decisions", StringComparison.Ordinal), "Missing Key Decisions section.");
            Require(packet.Markdown.Contains("## Open Blockers", StringComparison.Ordinal), "Missing Open Blockers section.");
            Require(packet.Markdown.Contains("## Exact Next Step", StringComparison.Ordinal), "Missing Exact Next Step section.");
            Require(!packet.Markdown.Contains("SECRET_DEVELOPER_SYSTEM_INSTRUCTION", StringComparison.Ordinal), "Developer prompt leaked.");
            Require(!packet.Markdown.Contains("SECRET_REASONING_TRACE", StringComparison.Ordinal), "Reasoning trace leaked.");
            Require(!packet.Markdown.Contains("\u001b[", StringComparison.Ordinal), "ANSI escape sequence was not stripped.");
            Require(!packet.Markdown.Contains(hugeDump, StringComparison.Ordinal), "Raw tool dump was not stripped.");
            Require(packet.Markdown.Contains("`src/Auth.cs` (modified)", StringComparison.Ordinal), "Modified file tag missing.");
            Require(packet.Markdown.Contains("`README.md` (read/referenced)", StringComparison.Ordinal), "Referenced file tag missing.");
            Require(packet.Markdown.Contains("RefreshTokenExpiredException", StringComparison.Ordinal), "Error excerpt missing.");
            Require(packet.BeforeTokens == 95_000, $"Expected 95,000 before tokens, got {packet.BeforeTokens}.");
            Require(packet.EstimatedHandoffTokens is > 50 and <= 2_500, $"Handoff token count out of range: {packet.EstimatedHandoffTokens}.");
            Require(packet.ReductionPercent > 90, $"Expected >90% reduction, got {packet.ReductionPercent}.");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    public static async Task EnforcesMaxTokenBudgetAsync()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tokenhud-budget-{Guid.NewGuid():N}.jsonl");
        try
        {
            var longPrompt = string.Join(' ', Enumerable.Repeat("requirement", 500));
            var longReply = string.Join(' ', Enumerable.Repeat("implementation", 800));
            var lines = new[]
            {
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:00Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "message",
                        role = "user",
                        content = new[] { new { type = "input_text", text = longPrompt } },
                    },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:01Z",
                    type = "response_item",
                    payload = new
                    {
                        type = "message",
                        role = "assistant",
                        content = new[] { new { type = "output_text", text = longReply } },
                    },
                }),
            };

            await File.WriteAllLinesAsync(tempFile, lines);
            var doc = await new CodexRolloutTranscriptReader().ReadAsync(tempFile);
            var packet = new DeterministicHandoffGenerator().Generate(doc, new HandoffOptions(MaxEstimatedTokens: 600));

            Require(packet.EstimatedHandoffTokens <= 600, $"Expected <= 600 tokens, got {packet.EstimatedHandoffTokens}.");
            Require(packet.Markdown.Contains("# Session Handoff", StringComparison.Ordinal), "Header missing after budget trim.");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    public static async Task HandlesMissingEmptyAndMalformedRolloutsAsync()
    {
        var reader = new CodexRolloutTranscriptReader();
        var generator = new DeterministicHandoffGenerator();

        var missingDoc = await reader.ReadAsync(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.jsonl"));
        Require(missingDoc.Warnings.Count > 0, "Missing file should produce a warning.");
        var missingPacket = generator.Generate(missingDoc);
        Require(missingPacket.Markdown.Contains("## Goal", StringComparison.Ordinal), "Missing file packet should still be valid Markdown.");

        var emptyFile = Path.Combine(Path.GetTempPath(), $"tokenhud-empty-{Guid.NewGuid():N}.jsonl");
        var malformedFile = Path.Combine(Path.GetTempPath(), $"tokenhud-malformed-{Guid.NewGuid():N}.jsonl");
        try
        {
            await File.WriteAllTextAsync(emptyFile, string.Empty);
            var emptyDoc = await reader.ReadAsync(emptyFile);
            Require(emptyDoc.Warnings.Count > 0, "Empty file should produce a warning.");

            await File.WriteAllLinesAsync(malformedFile,
            [
                "{not-valid-json",
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:00Z",
                    type = "response_item",
                    payload = new { type = "message", role = "user", content = "Valid line after partial line" },
                }),
            ]);
            var malformedDoc = await reader.ReadAsync(malformedFile);
            Require(malformedDoc.Warnings.Any(w => w.Contains("malformed", StringComparison.OrdinalIgnoreCase)), "Malformed line warning missing.");
            Require(malformedDoc.Turns.Count == 1, "Valid turn after malformed line was not preserved.");
        }
        finally
        {
            File.Delete(emptyFile);
            File.Delete(malformedFile);
        }
    }

    public static async Task PreservesPassivePrivacyBoundaryAsync()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"tokenhud-privacy-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var rolloutFile = Path.Combine(tempDir, "rollout.jsonl");
        try
        {
            await File.WriteAllLinesAsync(rolloutFile,
            [
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:00Z",
                    type = "response_item",
                    payload = new { type = "message", role = "user", content = "SENSITIVE_PROMPT_TEXT_DO_NOT_CACHE" },
                }),
                JsonSerializer.Serialize(new
                {
                    timestamp = "2026-11-20T10:00:01Z",
                    type = "event_msg",
                    payload = new
                    {
                        type = "token_count",
                        info = new
                        {
                            last_token_usage = new { total_tokens = 12_000, reasoning_output_tokens = 0 },
                        },
                    },
                }),
            ]);

            var snapshots = await new RolloutReader().ReadRecentUsageAsync(rolloutFile);
            Require(snapshots.Count == 1 && snapshots[0].Context.TotalTokens == 12_000, "Passive RolloutReader failed to read token count.");

            var appPaths = new AppDataPaths(tempDir);
            var diagnostics = new RollingDiagnostics(appPaths);
            await diagnostics.WriteAsync(
                "handoff.generated",
                DiagnosticLevel.Info,
                new Dictionary<string, long>
                {
                    ["before_tokens"] = 12_000,
                    ["handoff_tokens"] = 450,
                });
            var logFile = Directory.EnumerateFiles(appPaths.Diagnostics, "token-hud-*.jsonl").Single();
            var logText = await File.ReadAllTextAsync(logFile);
            Require(!logText.Contains("SENSITIVE_PROMPT_TEXT_DO_NOT_CACHE", StringComparison.Ordinal), "Prompt text leaked to diagnostics.");
            Require(!logText.Contains(rolloutFile, StringComparison.Ordinal), "File path leaked to diagnostics.");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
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
