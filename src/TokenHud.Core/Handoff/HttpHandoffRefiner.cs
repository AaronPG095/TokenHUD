using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace TokenHud.Core.Handoff;

public sealed record HandoffRefinerOptions(
    bool Enabled,
    string? Endpoint,
    string? Model,
    int TimeoutSeconds = 15,
    string? ApiKey = null);

public sealed class HttpHandoffRefiner : IHandoffRefiner
{
    private const string SystemPrompt =
        "Refine the provided Markdown Session Handoff State Packet to be crisp, accurate, and concise. " +
        "Preserve all 6 Markdown headings (Goal, Current State, Files Touched, Key Decisions, Open Blockers, Exact Next Step). " +
        "Do not invent facts, paths, or errors that are not in the draft. Output Markdown only.";

    private readonly HandoffRefinerOptions _options;
    private readonly HttpClient _httpClient;

    public HttpHandoffRefiner(HandoffRefinerOptions options, HttpClient? httpClient = null)
    {
        _options = options;
        _httpClient = httpClient ?? new HttpClient();
    }

    public async Task<HandoffPacket> RefineAsync(
        HandoffPacket draft,
        TranscriptDocument document,
        HandoffOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(options);

        if (!_options.Enabled)
        {
            return draft;
        }

        if (string.IsNullOrWhiteSpace(_options.Endpoint) ||
            !Uri.TryCreate(_options.Endpoint.Trim(), UriKind.Absolute, out var endpointUri) ||
            (endpointUri.Scheme != Uri.UriSchemeHttp && endpointUri.Scheme != Uri.UriSchemeHttps))
        {
            return WithWarning(draft, "Refiner skipped: endpoint must be a valid http(s) URL.");
        }

        var timeoutSeconds = Math.Clamp(_options.TimeoutSeconds, 1, 120);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        try
        {
            var payload = new
            {
                model = string.IsNullOrWhiteSpace(_options.Model) ? "default" : _options.Model.Trim(),
                temperature = 0.1,
                messages = new[]
                {
                    new { role = "system", content = SystemPrompt },
                    new { role = "user", content = draft.Markdown },
                },
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, endpointUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            };

            if (!string.IsNullOrWhiteSpace(_options.ApiKey))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());
            }

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return WithWarning(draft, $"Refiner failed (HTTP {(int)response.StatusCode}); using deterministic draft.");
            }

            var responseBody = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            var refinedContent = ExtractAssistantContent(responseBody);
            if (string.IsNullOrWhiteSpace(refinedContent))
            {
                return WithWarning(draft, "Refiner returned empty content; using deterministic draft.");
            }

            var cleaned = TranscriptSanitizer.StripAnsiAndNoise(refinedContent);
            var maxChars = Math.Max(150, options.MaxEstimatedTokens) * 4;
            if (cleaned.Length > maxChars)
            {
                cleaned = TranscriptSanitizer.TruncateEnd(cleaned, maxChars);
            }

            var estimatedAfter = TranscriptSanitizer.EstimateTokens(cleaned);
            var reduction = draft.BeforeTokens > 0
                ? Math.Clamp((1.0 - (double)estimatedAfter / draft.BeforeTokens) * 100.0, 0, 99.9)
                : 0;

            return new HandoffPacket(
                cleaned,
                draft.BeforeTokens,
                draft.BeforeTokensEstimated,
                estimatedAfter,
                Math.Round(reduction, 1),
                draft.Warnings);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return WithWarning(draft, "Refiner timed out; using deterministic draft.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            return WithWarning(draft, $"Refiner unavailable ({ex.GetType().Name}); using deterministic draft.");
        }
    }

    private static string? ExtractAssistantContent(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (root.TryGetProperty("choices", out var choices) &&
            choices.ValueKind == JsonValueKind.Array &&
            choices.GetArrayLength() > 0)
        {
            var first = choices[0];
            if (first.ValueKind == JsonValueKind.Object &&
                first.TryGetProperty("message", out var message) &&
                message.ValueKind == JsonValueKind.Object &&
                message.TryGetProperty("content", out var content) &&
                content.ValueKind == JsonValueKind.String)
            {
                return content.GetString();
            }
        }

        return null;
    }

    private static HandoffPacket WithWarning(HandoffPacket draft, string warning)
    {
        var updated = new List<string>(draft.Warnings.Count + 1);
        updated.AddRange(draft.Warnings);
        updated.Add(warning);
        return draft with { Warnings = updated };
    }
}
