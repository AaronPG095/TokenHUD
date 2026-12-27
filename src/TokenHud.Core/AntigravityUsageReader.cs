using System.Text.Json;

namespace TokenHud.Core;

public sealed class AntigravityUsageReader
{
    private const int DefaultTailBytes = 4 * 1024 * 1024;

    public async Task<IReadOnlyList<UsageSnapshot>> ReadRecentUsageAsync(
        string path,
        int maxEvents = 64,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return [];
        }

        var events = new Queue<UsageSnapshot>(maxEvents);
        var runningInput = 0L;
        var runningCached = 0L;
        var runningOutput = 0L;

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        var start = Math.Max(0, stream.Length - DefaultTailBytes);
        stream.Seek(start, SeekOrigin.Begin);
        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024, leaveOpen: true);

        if (start > 0)
        {
            _ = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        }

        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!line.Contains("\"PLANNER_RESPONSE\"", StringComparison.Ordinal) ||
                !line.Contains("\"input_tokens\"", StringComparison.Ordinal))
            {
                continue;
            }

            var parsed = TryParseUsage(line, ref runningInput, ref runningCached, ref runningOutput);
            if (parsed is null)
            {
                continue;
            }

            if (events.Count == maxEvents)
            {
                _ = events.Dequeue();
            }

            events.Enqueue(parsed);
        }

        return events.ToArray();
    }

    private static UsageSnapshot? TryParseUsage(
        string jsonLine,
        ref long runningInput,
        ref long runningCached,
        ref long runningOutput)
    {
        try
        {
            using var document = JsonDocument.Parse(jsonLine);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("type", out var typeElement) ||
                typeElement.ValueKind != JsonValueKind.String ||
                typeElement.GetString() != "PLANNER_RESPONSE")
            {
                return null;
            }

            if (!TryGetNonNegativeInt64(root, "input_tokens", out var input))
            {
                return null;
            }

            _ = TryGetNonNegativeInt64(root, "cache_read_tokens", out var cacheRead);
            _ = TryGetNonNegativeInt64(root, "output_tokens", out var output);

            var timestamp = root.TryGetProperty("created_at", out var tsElement) &&
                            tsElement.ValueKind == JsonValueKind.String &&
                            DateTimeOffset.TryParse(tsElement.GetString(), out var parsedTs)
                ? parsedTs
                : DateTimeOffset.UtcNow;

            var totalInput = input + cacheRead;
            var total = totalInput + output;
            var fields = TokenFields.Input | TokenFields.CachedInput | TokenFields.CacheWrite | TokenFields.Output | TokenFields.Total;
            var context = new TokenBreakdown(totalInput, cacheRead, 0, output, 0, total) { ReportedFields = fields };

            runningInput += totalInput;
            runningCached += cacheRead;
            runningOutput += output;
            var sessionTotal = new TokenBreakdown(
                runningInput,
                runningCached,
                0,
                runningOutput,
                0,
                runningInput + runningOutput)
            {
                ReportedFields = fields,
            };

            return new UsageSnapshot(timestamp, sessionTotal, context, ModelContextWindow: null, Quota: null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryGetNonNegativeInt64(JsonElement element, string name, out long value)
    {
        value = 0;
        return element.TryGetProperty(name, out var prop) &&
               prop.ValueKind == JsonValueKind.Number &&
               prop.TryGetInt64(out value) &&
               value >= 0;
    }
}
