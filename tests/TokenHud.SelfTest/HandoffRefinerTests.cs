using System.Net;
using System.Text;
using System.Text.Json;
using TokenHud.Core;
using TokenHud.Core.Handoff;

internal static class HandoffRefinerTests
{
    public static async Task RefinesDraftAndEnforcesBudgetAsync()
    {
        string? capturedBody = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            capturedBody = req.Content is null ? null : req.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var refinedMarkdown =
                "# Session Handoff — Sample\n\n## Goal\nShip refiner.\n\n## Current State\nCore done.\n\n" +
                "## Files Touched\n- `src/Refiner.cs` (modified)\n\n## Key Decisions\n- Keep passive mode metadata-only.\n\n" +
                "## Open Blockers\n- None.\n\n## Exact Next Step\nRun SelfTest.\n" +
                new string('x', 4_000);
            var json = JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { role = "assistant", content = refinedMarkdown } },
                },
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        });

        using var client = new HttpClient(handler);
        var doc = SampleDocument();
        var draft = new DeterministicHandoffGenerator().Generate(doc);
        var options = new HandoffOptions(MaxEstimatedTokens: 400);
        var refiner = new HttpHandoffRefiner(
            new HandoffRefinerOptions(true, "http://127.0.0.1:4141/v1/chat/completions", "local-fast"),
            client);

        var refined = await refiner.RefineAsync(draft, doc, options);

        Require(capturedBody is not null && capturedBody.Contains("local-fast", StringComparison.Ordinal), "Model missing from request.");
        Require(!capturedBody!.Contains("RAW_DUMP_DO_NOT_SEND", StringComparison.Ordinal), "Raw transcript content leaked to refiner.");
        Require(refined.EstimatedHandoffTokens <= 400, $"Expected <= 400 tokens, got {refined.EstimatedHandoffTokens}.");
        Require(refined.Markdown.Contains("Ship refiner.", StringComparison.Ordinal), "Refined content missing.");
    }

    public static async Task FailsClosedOnDisabledInvalidOrErrorAsync()
    {
        var doc = SampleDocument();
        var draft = new DeterministicHandoffGenerator().Generate(doc);
        var opts = new HandoffOptions();

        // Disabled -> returns exact draft with no warning.
        var disabled = await new HttpHandoffRefiner(new HandoffRefinerOptions(false, "http://127.0.0.1:9", "m"))
            .RefineAsync(draft, doc, opts);
        Require(disabled.Markdown == draft.Markdown, "Disabled refiner should return draft unchanged.");

        // Non-HTTP scheme -> fails closed with warning.
        var badScheme = await new HttpHandoffRefiner(new HandoffRefinerOptions(true, "file:///C:/secret.txt", "m"))
            .RefineAsync(draft, doc, opts);
        Require(badScheme.Markdown == draft.Markdown, "Non-HTTP endpoint should fall back to draft.");
        Require(badScheme.Warnings.Any(w => w.Contains("http", StringComparison.OrdinalIgnoreCase)), "Scheme warning missing.");

        // HTTP 500 -> fails closed with warning.
        using var errClient = new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        var serverErr = await new HttpHandoffRefiner(new HandoffRefinerOptions(true, "http://127.0.0.1:4141/v1/chat/completions", "m"), errClient)
            .RefineAsync(draft, doc, opts);
        Require(serverErr.Markdown == draft.Markdown, "HTTP 500 should fall back to draft.");
        Require(serverErr.Warnings.Any(w => w.Contains("500", StringComparison.Ordinal)), "HTTP 500 warning missing.");

        // Empty content -> fails closed with warning.
        using var emptyClient = new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"\"}}]}", Encoding.UTF8, "application/json"),
        }));
        var emptyResp = await new HttpHandoffRefiner(new HandoffRefinerOptions(true, "http://127.0.0.1:4141/v1/chat/completions", "m"), emptyClient)
            .RefineAsync(draft, doc, opts);
        Require(emptyResp.Markdown == draft.Markdown, "Empty response should fall back to draft.");
        Require(emptyResp.Warnings.Any(w => w.Contains("empty", StringComparison.OrdinalIgnoreCase)), "Empty warning missing.");

        // Invalid JSON -> fails closed with warning.
        using var badJsonClient = new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{not-json", Encoding.UTF8, "application/json"),
        }));
        var badJsonResp = await new HttpHandoffRefiner(new HandoffRefinerOptions(true, "http://127.0.0.1:4141/v1/chat/completions", "m"), badJsonClient)
            .RefineAsync(draft, doc, opts);
        Require(badJsonResp.Markdown == draft.Markdown, "Invalid JSON should fall back to draft.");
        Require(badJsonResp.Warnings.Any(w => w.Contains("unavailable", StringComparison.OrdinalIgnoreCase)), "Invalid JSON warning missing.");

        // Timeout -> fails closed with warning.
        using var timeoutClient = new HttpClient(new StubHttpMessageHandler(_ => throw new TaskCanceledException("Simulated timeout")));
        var timeoutResp = await new HttpHandoffRefiner(new HandoffRefinerOptions(true, "http://127.0.0.1:4141/v1/chat/completions", "m"), timeoutClient)
            .RefineAsync(draft, doc, opts);
        Require(timeoutResp.Markdown == draft.Markdown, "Timeout should fall back to draft.");
        Require(timeoutResp.Warnings.Any(w => w.Contains("timed out", StringComparison.OrdinalIgnoreCase)), "Timeout warning missing.");
    }

    public static async Task PreservesOptInSettingsDefaultsAsync()
    {
        var tempDir = Directory.CreateTempSubdirectory("tokenhud-refiner-settings-");
        try
        {
            var appPaths = new AppDataPaths(tempDir.FullName);
            await File.WriteAllTextAsync(appPaths.Settings, "{\"ContextBudget\":150000}");
            var loaded = await new SettingsStore(appPaths).LoadAsync();
            Require(!loaded.HandoffRefinerEnabled, "HandoffRefinerEnabled must default to false.");
            Require(loaded.HandoffRefinerEndpoint is null, "HandoffRefinerEndpoint must default to null.");
            Require(loaded.HandoffRefinerModel is null, "HandoffRefinerModel must default to null.");
        }
        finally
        {
            tempDir.Delete(recursive: true);
        }
    }

    private static TranscriptDocument SampleDocument() =>
        new(
            new TranscriptMetadata("Codex", "Sample", "gpt-6-luna", @"C:\Work\Sample", "main", 50_000, DateTimeOffset.UtcNow),
            [new TranscriptTurn(TranscriptRole.User, "Ship refiner.", DateTimeOffset.UtcNow)],
            [new ToolActivity("RAW_DUMP_DO_NOT_SEND", ToolActivityKind.Other, null, null, null, null, DateTimeOffset.UtcNow)],
            50_000,
            []);

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
