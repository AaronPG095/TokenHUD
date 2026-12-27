using System.Text;
using System.Text.Json;

namespace TokenHud.Core.Handoff;

public sealed class ClaudeCodeTranscriptReader : ISessionTranscriptReader
{
    private const int MaxStoredTurnChars = 4_000;
    private const int MaxPendingCalls = 256;

    public string ProviderName => "Claude Code";

    public async Task<TranscriptDocument> ReadAsync(
        string path,
        TranscriptMetadata? hint = null,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        var metadata = hint ?? new TranscriptMetadata(ProviderName, null, null, null, null, null, null);

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            warnings.Add("Claude Code transcript file was not found.");
            return new TranscriptDocument(metadata, [], [], 0, warnings);
        }

        var turns = new List<TranscriptTurn>();
        var activities = new List<ToolActivity>();
        var pendingCalls = new Dictionary<string, (string Name, string? Input, DateTimeOffset? Timestamp)>(StringComparer.Ordinal);
        long totalRawChars = 0;
        long? latestMeasuredContext = metadata.MeasuredContextTokens;
        string? model = metadata.Model;
        string? workspace = metadata.WorkspacePath;
        string? branch = metadata.GitBranch;
        DateTimeOffset? lastActivity = metadata.LastActivityAt;
        var malformedLines = 0;

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        if (stream.Length == 0)
        {
            warnings.Add("Claude Code transcript file is empty.");
            return new TranscriptDocument(metadata, [], [], 0, warnings);
        }

        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024, leaveOpen: true);
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            totalRawChars += line.Length + 1;

            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var timestamp = TryGetTimestamp(root, "timestamp");
                if (timestamp is not null && (lastActivity is null || timestamp > lastActivity))
                {
                    lastActivity = timestamp;
                }

                workspace ??= GetString(root, "cwd");
                branch ??= GetString(root, "gitBranch");

                var entryType = GetString(root, "type");
                if (entryType is not ("user" or "assistant"))
                {
                    continue;
                }

                if (!root.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (entryType == "assistant")
                {
                    model = GetString(message, "model") ?? model;
                    if (TryReadUsageContextTokens(message, out var contextTokens))
                    {
                        latestMeasuredContext = contextTokens;
                    }
                }

                var role = entryType == "user" ? TranscriptRole.User : TranscriptRole.Assistant;
                ProcessMessageContent(message, role, timestamp, turns, activities, pendingCalls);
            }
            catch (JsonException)
            {
                malformedLines++;
            }
        }

        foreach (var leftover in pendingCalls.Values)
        {
            RecordToolActivity(leftover.Name, leftover.Input, null, leftover.Timestamp, activities);
        }

        if (malformedLines > 0)
        {
            warnings.Add($"Skipped {malformedLines} malformed or partial JSONL line(s).");
        }

        var updatedMeta = metadata with
        {
            Provider = string.IsNullOrWhiteSpace(metadata.Provider) ? ProviderName : metadata.Provider,
            Model = model,
            WorkspacePath = workspace,
            GitBranch = branch,
            MeasuredContextTokens = metadata.MeasuredContextTokens ?? latestMeasuredContext,
            LastActivityAt = lastActivity,
        };

        var estimatedRawTokens = (long)Math.Ceiling(totalRawChars / 4.0);
        return new TranscriptDocument(updatedMeta, turns, activities, estimatedRawTokens, warnings);
    }

    private static void ProcessMessageContent(
        JsonElement message,
        TranscriptRole role,
        DateTimeOffset? timestamp,
        List<TranscriptTurn> turns,
        List<ToolActivity> activities,
        Dictionary<string, (string Name, string? Input, DateTimeOffset? Timestamp)> pendingCalls)
    {
        if (!message.TryGetProperty("content", out var content))
        {
            return;
        }

        if (content.ValueKind == JsonValueKind.String)
        {
            var cleaned = TranscriptSanitizer.StripAnsiAndNoise(content.GetString());
            if (!string.IsNullOrEmpty(cleaned))
            {
                turns.Add(new TranscriptTurn(role, TranscriptSanitizer.TruncateMiddleOrTail(cleaned, MaxStoredTurnChars), timestamp));
            }

            return;
        }

        if (content.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        var textBuilder = new StringBuilder();
        foreach (var block in content.EnumerateArray())
        {
            if (block.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var blockType = GetString(block, "type");
            switch (blockType)
            {
                case "thinking":
                    continue;

                case "text":
                    var text = GetString(block, "text");
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        if (textBuilder.Length > 0)
                        {
                            textBuilder.Append('\n');
                        }

                        textBuilder.Append(text);
                    }

                    break;

                case "tool_use":
                    var toolName = GetString(block, "name") ?? "tool";
                    var toolId = GetString(block, "id");
                    var rawInput = block.TryGetProperty("input", out var inputEl)
                        ? (inputEl.ValueKind == JsonValueKind.String ? inputEl.GetString() : inputEl.GetRawText())
                        : null;
                    if (!string.IsNullOrWhiteSpace(toolId))
                    {
                        if (pendingCalls.Count >= MaxPendingCalls)
                        {
                            var oldestKey = pendingCalls.Keys.First();
                            var oldest = pendingCalls[oldestKey];
                            pendingCalls.Remove(oldestKey);
                            RecordToolActivity(oldest.Name, oldest.Input, null, oldest.Timestamp, activities);
                        }

                        pendingCalls[toolId] = (toolName, rawInput, timestamp);
                    }
                    else
                    {
                        RecordToolActivity(toolName, rawInput, null, timestamp, activities);
                    }

                    break;

                case "tool_result":
                    var useId = GetString(block, "tool_use_id");
                    var rawOutput = ExtractToolResultText(block);
                    var isError = block.TryGetProperty("is_error", out var errEl) && errEl.ValueKind == JsonValueKind.True;
                    if (isError && !string.IsNullOrWhiteSpace(rawOutput) && !rawOutput.Contains("error:", StringComparison.OrdinalIgnoreCase))
                    {
                        rawOutput = $"Error: {rawOutput}";
                    }

                    if (!string.IsNullOrWhiteSpace(useId) && pendingCalls.Remove(useId, out var call))
                    {
                        RecordToolActivity(call.Name, call.Input, rawOutput, timestamp ?? call.Timestamp, activities);
                    }
                    else
                    {
                        RecordToolActivity("tool", null, rawOutput, timestamp, activities);
                    }

                    break;
            }
        }

        var cleanedText = TranscriptSanitizer.StripAnsiAndNoise(textBuilder.ToString());
        if (!string.IsNullOrEmpty(cleanedText))
        {
            turns.Add(new TranscriptTurn(role, TranscriptSanitizer.TruncateMiddleOrTail(cleanedText, MaxStoredTurnChars), timestamp));
        }
    }

    private static string? ExtractToolResultText(JsonElement block)
    {
        if (!block.TryGetProperty("content", out var content))
        {
            return null;
        }

        if (content.ValueKind == JsonValueKind.String)
        {
            return content.GetString();
        }

        if (content.ValueKind != JsonValueKind.Array)
        {
            return content.GetRawText();
        }

        var sb = new StringBuilder();
        foreach (var item in content.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object && GetString(item, "text") is { } txt && !string.IsNullOrWhiteSpace(txt))
            {
                if (sb.Length > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(txt);
            }
        }

        return sb.ToString();
    }

    private static void RecordToolActivity(
        string name,
        string? rawInput,
        string? rawOutput,
        DateTimeOffset? timestamp,
        List<ToolActivity> activities)
    {
        var (kind, paths, commandSummary, exitCode, errorExcerpt) =
            TranscriptSanitizer.ClassifyToolActivity(name, rawInput, rawOutput);

        if (paths.Count == 0)
        {
            activities.Add(new ToolActivity(name, kind, null, commandSummary, exitCode, errorExcerpt, timestamp));
            return;
        }

        foreach (var path in paths)
        {
            activities.Add(new ToolActivity(name, kind, path, commandSummary, exitCode, errorExcerpt, timestamp));
        }
    }

    private static bool TryReadUsageContextTokens(JsonElement message, out long totalTokens)
    {
        totalTokens = 0;
        if (!message.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var hasAny = false;
        hasAny |= TryReadNonNegativeInt64(usage, "input_tokens", out var input);
        hasAny |= TryReadNonNegativeInt64(usage, "cache_read_input_tokens", out var cacheRead);
        hasAny |= TryReadNonNegativeInt64(usage, "cache_creation_input_tokens", out var cacheCreate);
        hasAny |= TryReadNonNegativeInt64(usage, "output_tokens", out var output);

        if (!hasAny)
        {
            return false;
        }

        totalTokens = input + cacheRead + cacheCreate + output;
        return true;
    }

    private static bool TryReadNonNegativeInt64(JsonElement element, string name, out long value)
    {
        value = 0;
        return element.TryGetProperty(name, out var prop) &&
               prop.ValueKind == JsonValueKind.Number &&
               prop.TryGetInt64(out value) &&
               value >= 0;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static DateTimeOffset? TryGetTimestamp(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String &&
        DateTimeOffset.TryParse(value.GetString(), out var parsed)
            ? parsed
            : null;
}
