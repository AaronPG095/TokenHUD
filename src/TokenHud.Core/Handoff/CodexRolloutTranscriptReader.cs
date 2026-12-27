using System.Text;
using System.Text.Json;

namespace TokenHud.Core.Handoff;

public sealed class CodexRolloutTranscriptReader : ISessionTranscriptReader
{
    private const int MaxStoredTurnChars = 4_000;
    private const int MaxPendingCalls = 256;

    public string ProviderName => "Codex";

    public async Task<TranscriptDocument> ReadAsync(
        string path,
        TranscriptMetadata? hint = null,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        var metadata = hint ?? new TranscriptMetadata(ProviderName, null, null, null, null, null, null);

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            warnings.Add("Rollout file was not found.");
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
            warnings.Add("Rollout file is empty.");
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

                var topType = GetString(root, "type");
                if (!root.TryGetProperty("payload", out var payload) || payload.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                switch (topType)
                {
                    case "session_meta":
                        workspace ??= GetString(payload, "cwd");
                        if (branch is null && payload.TryGetProperty("git", out var git) && git.ValueKind == JsonValueKind.Object)
                        {
                            branch = GetString(git, "branch");
                        }

                        break;

                    case "turn_context":
                        workspace = GetString(payload, "cwd") ?? workspace;
                        model = GetString(payload, "model") ?? model;
                        break;

                    case "event_msg":
                        HandleEventMessage(payload, timestamp, turns, ref latestMeasuredContext);
                        break;

                    case "response_item":
                        HandleResponseItem(payload, timestamp, turns, activities, pendingCalls);
                        break;
                }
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

    private static void HandleEventMessage(
        JsonElement payload,
        DateTimeOffset? timestamp,
        List<TranscriptTurn> turns,
        ref long? latestMeasuredContext)
    {
        var payloadType = GetString(payload, "type");
        if (payloadType == "token_count" &&
            payload.TryGetProperty("info", out var info) &&
            info.ValueKind == JsonValueKind.Object &&
            info.TryGetProperty("last_token_usage", out var lastUsage) &&
            lastUsage.ValueKind == JsonValueKind.Object &&
            lastUsage.TryGetProperty("total_tokens", out var totalElement) &&
            totalElement.ValueKind == JsonValueKind.Number &&
            totalElement.TryGetInt64(out var totalTokens))
        {
            var reasoning = 0L;
            if (lastUsage.TryGetProperty("reasoning_output_tokens", out var reasoningElement) &&
                reasoningElement.ValueKind == JsonValueKind.Number &&
                reasoningElement.TryGetInt64(out var parsedReasoning))
            {
                reasoning = parsedReasoning;
            }

            latestMeasuredContext = Math.Max(0, totalTokens - reasoning);
        }
        else if (payloadType == "task_complete")
        {
            var lastAgentMessage = TranscriptSanitizer.StripAnsiAndNoise(GetString(payload, "last_agent_message"));
            if (!string.IsNullOrEmpty(lastAgentMessage))
            {
                var capped = TranscriptSanitizer.TruncateMiddleOrTail(lastAgentMessage, MaxStoredTurnChars);
                var duplicate = turns.Count > 0 &&
                                turns[^1].Role == TranscriptRole.Assistant &&
                                string.Equals(turns[^1].Text, capped, StringComparison.Ordinal);
                if (!duplicate)
                {
                    turns.Add(new TranscriptTurn(TranscriptRole.Assistant, capped, timestamp));
                }
            }
        }
    }

    private static void HandleResponseItem(
        JsonElement payload,
        DateTimeOffset? timestamp,
        List<TranscriptTurn> turns,
        List<ToolActivity> activities,
        Dictionary<string, (string Name, string? Input, DateTimeOffset? Timestamp)> pendingCalls)
    {
        var itemType = GetString(payload, "type");
        switch (itemType)
        {
            case "reasoning":
                return;

            case "message":
                var role = GetString(payload, "role");
                if (role is not ("user" or "assistant"))
                {
                    return;
                }

                var rawText = ExtractMessageText(payload);
                var cleaned = TranscriptSanitizer.StripAnsiAndNoise(rawText);
                if (!string.IsNullOrEmpty(cleaned))
                {
                    var mappedRole = role == "user" ? TranscriptRole.User : TranscriptRole.Assistant;
                    turns.Add(new TranscriptTurn(
                        mappedRole,
                        TranscriptSanitizer.TruncateMiddleOrTail(cleaned, MaxStoredTurnChars),
                        timestamp));
                }

                break;

            case "custom_tool_call":
            case "function_call":
                var name = GetString(payload, "name") ?? "tool";
                var callId = GetString(payload, "call_id") ?? GetString(payload, "id");
                var input = GetString(payload, "input") ?? GetString(payload, "arguments");
                if (!string.IsNullOrWhiteSpace(callId))
                {
                    if (pendingCalls.Count >= MaxPendingCalls)
                    {
                        var oldestKey = pendingCalls.Keys.First();
                        var oldest = pendingCalls[oldestKey];
                        pendingCalls.Remove(oldestKey);
                        RecordToolActivity(oldest.Name, oldest.Input, null, oldest.Timestamp, activities);
                    }

                    pendingCalls[callId] = (name, input, timestamp);
                }
                else
                {
                    RecordToolActivity(name, input, null, timestamp, activities);
                }

                break;

            case "custom_tool_call_output":
            case "function_call_output":
                var outputCallId = GetString(payload, "call_id") ?? GetString(payload, "id");
                var output = GetString(payload, "output");
                if (!string.IsNullOrWhiteSpace(outputCallId) && pendingCalls.Remove(outputCallId, out var call))
                {
                    RecordToolActivity(call.Name, call.Input, output, timestamp ?? call.Timestamp, activities);
                }
                else
                {
                    var fallbackName = GetString(payload, "name") ?? "tool";
                    RecordToolActivity(fallbackName, null, output, timestamp, activities);
                }

                break;
        }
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

    private static string ExtractMessageText(JsonElement payload)
    {
        if (!payload.TryGetProperty("content", out var content))
        {
            return string.Empty;
        }

        if (content.ValueKind == JsonValueKind.String)
        {
            return content.GetString() ?? string.Empty;
        }

        if (content.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var part in content.EnumerateArray())
        {
            if (part.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var partType = GetString(part, "type");
            if (partType is "input_text" or "output_text" or "text" or null)
            {
                var text = GetString(part, "text");
                if (!string.IsNullOrWhiteSpace(text))
                {
                    if (sb.Length > 0)
                    {
                        sb.Append('\n');
                    }

                    sb.Append(text);
                }
            }
        }

        return sb.ToString();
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
