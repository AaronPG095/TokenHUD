namespace TokenHud.Core.Handoff;

public static class HandoffAutoDetector
{
    public static ISessionTranscriptReader ResolveReader(string path, string? explicitProvider = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitProvider) &&
            !string.Equals(explicitProvider, "auto", StringComparison.OrdinalIgnoreCase))
        {
            return explicitProvider.Trim().ToLowerInvariant() switch
            {
                "codex" => new CodexRolloutTranscriptReader(),
                "antigravity" or "agy" or "gemini" => new AntigravityTranscriptReader(),
                "claude" or "claude-code" or "claudecode" => new ClaudeCodeTranscriptReader(),
                _ => throw new ArgumentException(
                    $"Unsupported provider '{explicitProvider}'. Expected: auto, codex, antigravity, or claude.",
                    nameof(explicitProvider)),
            };
        }

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new CodexRolloutTranscriptReader();
        }

        var normalizedPath = path.Replace('\\', '/');
        if (normalizedPath.Contains("/.gemini/antigravity/", StringComparison.OrdinalIgnoreCase))
        {
            return new AntigravityTranscriptReader();
        }

        if (normalizedPath.Contains("/.claude/", StringComparison.OrdinalIgnoreCase))
        {
            return new ClaudeCodeTranscriptReader();
        }

        if (normalizedPath.Contains("/.codex/", StringComparison.OrdinalIgnoreCase))
        {
            return new CodexRolloutTranscriptReader();
        }

        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                4096,
                FileOptions.SequentialScan);
            using var reader = new StreamReader(stream);
            for (var i = 0; i < 16 && reader.ReadLine() is { } line; i++)
            {
                if (line.Contains("\"PLANNER_RESPONSE\"", StringComparison.Ordinal) ||
                    line.Contains("\"USER_INPUT\"", StringComparison.Ordinal))
                {
                    return new AntigravityTranscriptReader();
                }

                if (line.Contains("\"session_meta\"", StringComparison.Ordinal) ||
                    line.Contains("\"response_item\"", StringComparison.Ordinal) ||
                    line.Contains("\"event_msg\"", StringComparison.Ordinal))
                {
                    return new CodexRolloutTranscriptReader();
                }

                if ((line.Contains("\"type\":\"user\"", StringComparison.Ordinal) ||
                     line.Contains("\"type\":\"assistant\"", StringComparison.Ordinal) ||
                     line.Contains("\"type\": \"user\"", StringComparison.Ordinal) ||
                     line.Contains("\"type\": \"assistant\"", StringComparison.Ordinal)) &&
                    line.Contains("\"message\"", StringComparison.Ordinal))
                {
                    return new ClaudeCodeTranscriptReader();
                }
            }
        }
        catch (IOException)
        {
            // Fall back to Codex reader; ReadAsync will surface a clear warning.
        }

        return new CodexRolloutTranscriptReader();
    }
}
