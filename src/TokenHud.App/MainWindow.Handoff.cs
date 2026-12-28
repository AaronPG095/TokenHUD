using System.IO;
using System.Windows;
using TokenHud.Core;
using TokenHud.Core.Handoff;

namespace TokenHud.App;

public partial class MainWindow
{
    private static readonly System.Net.Http.HttpClient SharedRefinerHttpClient = new();
    private readonly CodexRolloutTranscriptReader _transcriptReader = new();
    private readonly AntigravityTranscriptReader _antigravityTranscriptReader = new();
    private readonly DeterministicHandoffGenerator _handoffGenerator = new();
    private string? _lastHandoffThreadId;
    private bool _handoffBusy;

    private void UpdateHandoffActions(ChatUsage? tracked)
    {
        var threadId = tracked?.Root.Id;
        if (!string.Equals(_lastHandoffThreadId, threadId, StringComparison.Ordinal))
        {
            _lastHandoffThreadId = threadId;
            HandoffStatusLabel.Text = string.Empty;
            HandoffStatusLabel.Visibility = Visibility.Collapsed;
        }

        var rolloutPath = tracked?.Root.RolloutPath;
        var hasReadableRollout = !_demo && !string.IsNullOrWhiteSpace(rolloutPath) && File.Exists(rolloutPath);
        var canExecute = hasReadableRollout && !_handoffBusy;

        CopyHandoffButton.IsEnabled = canExecute;
        SaveHandoffButton.IsEnabled = canExecute;

        var elevate = hasReadableRollout && tracked?.Analysis.Zone is BudgetZone.Critical or BudgetZone.OverBudget;
        CopyHandoffButton.Style = (System.Windows.Style)FindResource(elevate ? "PrimaryButton" : "QuietButton");

        if (_demo)
        {
            const string demoReason = "Handoff requires a local Codex rollout file.";
            CopyHandoffButton.ToolTip = demoReason;
            SaveHandoffButton.ToolTip = demoReason;
        }
        else if (!hasReadableRollout)
        {
            const string missingReason = "Select a local chat with a readable rollout file.";
            CopyHandoffButton.ToolTip = missingReason;
            SaveHandoffButton.ToolTip = missingReason;
        }
        else if (_settings.PrivacyMode)
        {
            CopyHandoffButton.ToolTip = "Copies unmasked local handoff packet to clipboard.";
            SaveHandoffButton.ToolTip = "Saves unmasked local handoff packet to a Markdown file.";
        }
        else
        {
            CopyHandoffButton.ToolTip = "Generate and copy a lean Markdown State Packet to clipboard.";
            SaveHandoffButton.ToolTip = "Generate and save a lean Markdown State Packet to a file.";
        }
    }

    private async void CopyHandoffButton_Click(object sender, RoutedEventArgs e)
    {
        if (_handoffBusy || _snapshot?.Tracked is not { } tracked)
        {
            return;
        }

        _handoffBusy = true;
        UpdateHandoffActions(tracked);
        try
        {
            var packet = await GenerateHandoffAsync(tracked);
            System.Windows.Clipboard.SetText(packet.Markdown);
            ShowHandoffResult("Handoff copied", packet);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowHandoffError("Could not read local rollout file.");
        }
        finally
        {
            _handoffBusy = false;
            UpdateHandoffActions(_snapshot?.Tracked);
        }
    }

    private async void SaveHandoffButton_Click(object sender, RoutedEventArgs e)
    {
        if (_handoffBusy || _snapshot?.Tracked is not { } tracked)
        {
            return;
        }

        _handoffBusy = true;
        UpdateHandoffActions(tracked);
        try
        {
            var packet = await GenerateHandoffAsync(tracked);
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Save Session Handoff",
                Filter = "Markdown files (*.md)|*.md|All files (*.*)|*.*",
                DefaultExt = ".md",
                FileName = $"handoff-{MakeSafeFileSlug(tracked.Root.Title)}.md",
            };

            if (dialog.ShowDialog(this) == true)
            {
                await File.WriteAllTextAsync(dialog.FileName, packet.Markdown, System.Text.Encoding.UTF8);
                ShowHandoffResult("Handoff saved", packet);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowHandoffError("Could not read or write handoff file.");
        }
        finally
        {
            _handoffBusy = false;
            UpdateHandoffActions(_snapshot?.Tracked);
        }
    }

    private async Task<HandoffPacket> GenerateHandoffAsync(ChatUsage tracked)
    {
        var measuredLoad = tracked.Analysis.Zone != BudgetZone.Unavailable ? tracked.Analysis.Load : (long?)null;
        var provider = string.IsNullOrWhiteSpace(tracked.Root.Provider) ? "Codex" : tracked.Root.Provider;
        var hint = new TranscriptMetadata(
            provider,
            string.IsNullOrWhiteSpace(tracked.Root.Title) ? null : tracked.Root.Title,
            tracked.Root.Model,
            string.IsNullOrWhiteSpace(tracked.Root.Cwd) ? null : tracked.Root.Cwd,
            null,
            measuredLoad,
            tracked.LastObservedActivity);

        var path = tracked.Root.RolloutPath;
        ISessionTranscriptReader reader = string.Equals(provider, "Antigravity", StringComparison.OrdinalIgnoreCase)
            ? _antigravityTranscriptReader
            : _transcriptReader;
        var handoffOptions = new HandoffOptions();
        var refinerOptions = new HandoffRefinerOptions(
            _settings.HandoffRefinerEnabled,
            _settings.HandoffRefinerEndpoint,
            _settings.HandoffRefinerModel);
        var packet = await Task.Run(async () =>
        {
            var document = await reader.ReadAsync(path, hint).ConfigureAwait(false);
            var draft = _handoffGenerator.Generate(document, handoffOptions);
            if (!refinerOptions.Enabled)
            {
                return draft;
            }

            var refiner = new HttpHandoffRefiner(refinerOptions, SharedRefinerHttpClient);
            return await refiner.RefineAsync(draft, document, handoffOptions).ConfigureAwait(false);
        });

        await _diagnostics.WriteAsync(
            "handoff.generated",
            DiagnosticLevel.Info,
            new Dictionary<string, long>
            {
                ["before_tokens"] = packet.BeforeTokens,
                ["handoff_tokens"] = packet.EstimatedHandoffTokens,
            });
        return packet;
    }

    private void ShowHandoffResult(string verb, HandoffPacket packet)
    {
        var beforeLabel = packet.BeforeTokens > 0 ? FormatTokens(packet.BeforeTokens) : "—";
        var afterLabel = FormatTokens(packet.EstimatedHandoffTokens);
        HandoffStatusLabel.Text = $"{verb} · Before: ~{beforeLabel} -> Handoff: ~{afterLabel} tokens (~{packet.ReductionPercent:0.#}% smaller)";
        HandoffStatusLabel.Visibility = Visibility.Visible;
    }

    private void ShowHandoffError(string message)
    {
        HandoffStatusLabel.Text = message;
        HandoffStatusLabel.Visibility = Visibility.Visible;
    }

    private static string MakeSafeFileSlug(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return "session";
        }

        var invalid = Path.GetInvalidFileNameChars();
        var chars = title.Trim()
            .Select(ch => invalid.Contains(ch) || char.IsWhiteSpace(ch) ? '-' : char.ToLowerInvariant(ch))
            .ToArray();
        var slug = new string(chars).Trim('-');
        while (slug.Contains("--", StringComparison.Ordinal))
        {
            slug = slug.Replace("--", "-", StringComparison.Ordinal);
        }

        if (slug.Length > 40)
        {
            slug = slug[..40].TrimEnd('-');
        }

        return string.IsNullOrEmpty(slug) ? "session" : slug;
    }
}
