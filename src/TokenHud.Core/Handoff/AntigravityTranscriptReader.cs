using System.Text;
using System.Text.Json;

namespace TokenHud.Core.Handoff;

public sealed class AntigravityTranscriptReader : ISessionTranscriptReader
{
    private const int MaxStoredTurnChars = 4_000;

    public string ProviderName => "Antigravity";

    public async Task<TranscriptDocument> ReadAsync(
        string path,
        TranscriptMetadata? hint = null,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        var metadata = hint ?? new TranscriptMetadata(ProviderName, null, null, null, null, null, null);

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            warnings.Add("Antigravity transcript file was not found.");
            return new TranscriptDocument(metadata, [], [], 0, warnings);
        }

        var turns = new List<TranscriptTurn>();
        var activities = new List<ToolActivity>();
        long totalRawChars = 0;
        long? latestMeasuredContext = metadata.MeasuredContextTokens;
        string? model = metadata.Model;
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
            warnings.Add("Antigravity transcript file is empty.");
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

                var timestamp = TryGetTimestamp(root, "created_at");
                if (timestamp is not null && (lastActivity is null || timestamp > lastActivity))
                {
                    lastActivity = timestamp;
                }

                var entryType = GetString(root, "type");
                if (entryType == "SYSTEM_MESSAGE")
                {
                    continue;
                }

                switch (entryType)
                {
                    case "USER_INPUT":
                        var userText = ExtractContentText(root);
                        var cleanedUser = TranscriptSanitizer.StripAnsiAndNoise(userText);
                        if (!string.IsNullOrEmpty(cleanedUser))
                        {
                            turns.Add(new TranscriptTurn(
                                TranscriptRole.User,
                                TranscriptSanitizer.TruncateMiddleOrTail(cleanedUser, MaxStoredTurnChars),
                                timestamp));
                        }

                        break;

                    case "PLANNER_RESPONSE":
                        model = GetString(root, "model") ?? model;
                        if (TryGetNonNegativeInt64(root, "input_tokens", out var inputTokens))
                        {
                            _ = TryGetNonNegativeInt64(root, "cache_read_tokens", out var cacheReadTokens);
                            _ = TryGetNonNegativeInt64(root, "output_tokens", out var outputTokens);
                            latestMeasuredContext = inputTokens + cacheReadTokens + outputTokens;
                        }

                        var assistantText = ExtractContentText(root);
                        var cleanedAssistant = TranscriptSanitizer.StripAnsiAndNoise(assistantText);
                        if (!string.IsNullOrEmpty(cleanedAssistant))
                        {
                            turns.Add(new TranscriptTurn(
                                TranscriptRole.Assistant,
                                TranscriptSanitizer.TruncateMiddleOrTail(cleanedAssistant, MaxStoredTurnChars),
                                timestamp));
                        }

                        break;

                    case "GENERIC":
                        ExtractGenericToolActivity(root, timestamp, activities);
                        break;
                }
            }
            catch (JsonException)
            {
                malformedLines++;
            }
        }

        if (malformedLines > 0)
        {
            warnings.Add($"Skipped {malformedLines} malformed or partial JSONL line(s).");
        }

        var updatedMeta = metadata with
        {
            Provider = string.IsNullOrWhiteSpace(metadata.Provider) ? ProviderName : metadata.Provider,
            Model = model,
            MeasuredContextTokens = metadata.MeasuredContextTokens ?? latestMeasuredContext,
            LastActivityAt = lastActivity,
        };

        var estimatedRawTokens = (long)Math.Ceiling(totalRawChars / 4.0);
        return new TranscriptDocument(updatedMeta, turns, activities, estimatedRawTokens, warnings);
    }

    private static void ExtractGenericToolActivity(
        JsonElement root,
        DateTimeOffset? timestamp,
        List<ToolActivity> activities)
    {
        if (!root.TryGetProperty("content", out var content))
        {
            return;
        }

        var rawText = content.ValueKind == JsonValueKind.String
            ? content.GetString()
            : content.GetRawText();
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return;
        }

        var toolName = TryFindStringProperty(content, "name", "tool", "toolName") ?? "tool";
        var (kind, paths, commandSummary, exitCode, errorExcerpt) =
            TranscriptSanitizer.ClassifyToolActivity(toolName, rawText, rawText);

        if (paths.Count == 0)
        {
            if (exitCode is not null and not 0 || !string.IsNullOrWhiteSpace(errorExcerpt) || !string.IsNullOrWhiteSpace(commandSummary))
            {
                activities.Add(new ToolActivity(toolName, kind, null, commandSummary, exitCode, errorExcerpt, timestamp));
            }

            return;
        }

        foreach (var path in paths)
        {
            activities.Add(new ToolActivity(toolName, kind, path, commandSummary, exitCode, errorExcerpt, timestamp));
        }
    }

    private static string ExtractContentText(JsonElement root)
    {
        if (!root.TryGetProperty("content", out var content))
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        AppendTextRecursive(content, sb, depth: 0);
        return sb.ToString();
    }

    private static void AppendTextRecursive(JsonElement element, StringBuilder sb, int depth)
    {
        if (depth > 5)
        {
            return;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                var value = element.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    if (sb.Length > 0)
                    {
                        sb.Append('\n');
                    }

                    sb.Append(value);
                }

                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    AppendTextRecursive(item, sb, depth + 1);
                }

                break;

            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    if (prop.Name is "text" or "response" or "message" or "content" or "parts" or "userInput")
                    {
                        AppendTextRecursive(prop.Value, sb, depth + 1);
                    }
                }

                break;
        }
    }

    private static string? TryFindStringProperty(JsonElement element, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                return prop.GetString();
            }
        }

        return null;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool TryGetNonNegativeInt64(JsonElement element, string name, out long value)
    {
        value = 0;
        return element.TryGetProperty(name, out var prop) &&
               prop.ValueKind == JsonValueKind.Number &&
               prop.TryGetInt64(out value) &&
               value >= 0;
    }

    private static DateTimeOffset? TryGetTimestamp(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String &&
        DateTimeOffset.TryParse(value.GetString(), out var parsed)
            ? parsed
            : null;
}
