using System.Globalization;
using System.Text;

namespace TokenHud.Core.Handoff;

public sealed class DeterministicHandoffGenerator : IHandoffGenerator
{
    private static readonly string[] DecisionMarkers =
    [
        "decided",
        "agreed",
        "decision",
        "instead of",
        "must ",
        "never ",
        "keep ",
        "use ",
        "plan:",
        "adr",
    ];

    public HandoffPacket Generate(TranscriptDocument document, HandoffOptions? options = null)
    {
        options ??= new HandoffOptions();
        var maxTokens = Math.Max(150, options.MaxEstimatedTokens);
        var maxChars = maxTokens * 4;

        var goalText = BuildGoal(document.Turns);
        var currentStateText = BuildCurrentState(document.Turns);
        var filesTouched = BuildFilesTouched(document.ToolActivities);
        var keyDecisions = BuildKeyDecisions(document.Turns, filesTouched);
        var openBlockers = BuildOpenBlockers(document.ToolActivities);
        var nextStepText = BuildNextStep(document.Turns, openBlockers);

        var beforeTokens = document.Metadata.MeasuredContextTokens is > 0
            ? document.Metadata.MeasuredContextTokens.Value
            : document.EstimatedRawTokens;
        var beforeEstimated = document.Metadata.MeasuredContextTokens is not > 0;

        // First assembly pass to compute size and apply progressive section trimming if over budget.
        var markdown = AssembleMarkdown(
            document.Metadata,
            options,
            beforeTokens,
            estimatedAfterPlaceholder: 0,
            goalText,
            currentStateText,
            filesTouched,
            keyDecisions,
            openBlockers,
            nextStepText);

        if (markdown.Length > maxChars)
        {
            currentStateText = TranscriptSanitizer.TruncateEnd(currentStateText, Math.Max(200, maxChars / 5));
            keyDecisions = keyDecisions.Take(3).ToList();
            filesTouched = filesTouched.Take(8).ToList();
            openBlockers = openBlockers.Take(3).ToList();

            markdown = AssembleMarkdown(
                document.Metadata,
                options,
                beforeTokens,
                estimatedAfterPlaceholder: 0,
                goalText,
                currentStateText,
                filesTouched,
                keyDecisions,
                openBlockers,
                nextStepText);
        }

        // Replace compaction line with accurate after-token estimate, then enforce hard ceiling.
        var estimatedAfter = TranscriptSanitizer.EstimateTokens(markdown);
        markdown = AssembleMarkdown(
            document.Metadata,
            options,
            beforeTokens,
            estimatedAfter,
            goalText,
            currentStateText,
            filesTouched,
            keyDecisions,
            openBlockers,
            nextStepText);

        if (markdown.Length > maxChars)
        {
            markdown = TranscriptSanitizer.TruncateEnd(markdown, maxChars);
            estimatedAfter = TranscriptSanitizer.EstimateTokens(markdown);
        }

        var reduction = beforeTokens > 0
            ? Math.Clamp((1.0 - (double)estimatedAfter / beforeTokens) * 100.0, 0, 99.9)
            : 0;

        return new HandoffPacket(
            markdown,
            beforeTokens,
            beforeEstimated,
            estimatedAfter,
            Math.Round(reduction, 1),
            document.Warnings);
    }

    private static string BuildGoal(IReadOnlyList<TranscriptTurn> turns)
    {
        var userTurns = turns.Where(t => t.Role == TranscriptRole.User).ToList();
        if (userTurns.Count == 0)
        {
            return "_No user goal captured in transcript._";
        }

        var initial = TranscriptSanitizer.TruncateEnd(userTurns[0].Text, 600);
        if (userTurns.Count >= 3)
        {
            var latest = TranscriptSanitizer.TruncateEnd(userTurns[^1].Text, 400);
            if (!string.Equals(initial, latest, StringComparison.Ordinal))
            {
                return $"{initial}\n\n- **Latest direction:** {latest}";
            }
        }

        return initial;
    }

    private static string BuildCurrentState(IReadOnlyList<TranscriptTurn> turns)
    {
        var assistantTurns = turns.Where(t => t.Role == TranscriptRole.Assistant).ToList();
        if (assistantTurns.Count == 0)
        {
            return "_No assistant response captured yet._";
        }

        var latest = assistantTurns[^1].Text;
        return TranscriptSanitizer.TruncateMiddleOrTail(latest, 900);
    }

    private static List<string> BuildFilesTouched(IReadOnlyList<ToolActivity> activities)
    {
        var fileKinds = new Dictionary<string, ToolActivityKind>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();

        for (var i = activities.Count - 1; i >= 0; i--)
        {
            var activity = activities[i];
            if (string.IsNullOrWhiteSpace(activity.TargetPath))
            {
                continue;
            }

            if (!fileKinds.TryGetValue(activity.TargetPath, out var existing))
            {
                fileKinds[activity.TargetPath] = activity.Kind;
                order.Add(activity.TargetPath);
            }
            else if (existing != ToolActivityKind.Write && activity.Kind == ToolActivityKind.Write)
            {
                fileKinds[activity.TargetPath] = ToolActivityKind.Write;
            }
        }

        return order
            .Take(15)
            .Select(path => $"`{path}` ({(fileKinds[path] == ToolActivityKind.Write ? "modified" : "read/referenced")})")
            .ToList();
    }

    private static List<string> BuildKeyDecisions(IReadOnlyList<TranscriptTurn> turns, IReadOnlyList<string> filesTouched)
    {
        var decisions = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in filesTouched)
        {
            if (file.Contains(".plan.md", StringComparison.OrdinalIgnoreCase) ||
                file.Contains("adr", StringComparison.OrdinalIgnoreCase))
            {
                var entry = $"Referenced plan/ADR artifact: {file}";
                if (seen.Add(entry))
                {
                    decisions.Add(entry);
                }
            }
        }

        foreach (var turn in turns.TakeLast(12))
        {
            var lines = turn.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var line in lines)
            {
                if (line.Length < 18 || line.Length > 240)
                {
                    continue;
                }

                if (DecisionMarkers.Any(marker => line.Contains(marker, StringComparison.OrdinalIgnoreCase)))
                {
                    var normalized = line.TrimStart('-', '*', ' ');
                    if (seen.Add(normalized))
                    {
                        decisions.Add(TranscriptSanitizer.TruncateEnd(normalized, 200));
                    }

                    if (decisions.Count >= 6)
                    {
                        return decisions;
                    }
                }
            }
        }

        return decisions;
    }

    private static List<string> BuildOpenBlockers(IReadOnlyList<ToolActivity> activities)
    {
        var blockers = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = activities.Count - 1; i >= 0; i--)
        {
            var activity = activities[i];
            if (activity.ExitCode is null or 0 && string.IsNullOrWhiteSpace(activity.ErrorExcerpt))
            {
                continue;
            }

            var prefix = !string.IsNullOrWhiteSpace(activity.CommandSummary)
                ? $"`{activity.CommandSummary}`"
                : $"`{activity.Name}`";
            var codeSuffix = activity.ExitCode is not null and not 0 ? $" (exit {activity.ExitCode})" : string.Empty;
            var detail = string.IsNullOrWhiteSpace(activity.ErrorExcerpt)
                ? string.Empty
                : $": {activity.ErrorExcerpt}";
            var line = $"{prefix}{codeSuffix}{detail}";
            if (seen.Add(line))
            {
                blockers.Add(TranscriptSanitizer.TruncateEnd(line, 260));
            }

            if (blockers.Count >= 5)
            {
                break;
            }
        }

        return blockers;
    }

    private static string BuildNextStep(IReadOnlyList<TranscriptTurn> turns, IReadOnlyList<string> openBlockers)
    {
        if (turns.Count == 0)
        {
            return openBlockers.Count > 0
                ? "Resolve the open blocker above and re-run verification."
                : "_No next step recorded._";
        }

        var lastUser = turns.LastOrDefault(t => t.Role == TranscriptRole.User);
        var lastAssistant = turns.LastOrDefault(t => t.Role == TranscriptRole.Assistant);

        if (lastAssistant is not null && turns[^1].Role == TranscriptRole.Assistant)
        {
            var lines = lastAssistant.Text
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(l => l.Contains("next", StringComparison.OrdinalIgnoreCase) || l.EndsWith('?'))
                .TakeLast(2)
                .ToArray();
            if (lines.Length > 0)
            {
                return TranscriptSanitizer.TruncateEnd(string.Join(" ", lines), 400);
            }
        }

        if (lastUser is not null)
        {
            return $"Continue from latest user request: {TranscriptSanitizer.TruncateEnd(lastUser.Text, 400)}";
        }

        return "Continue from Current State above.";
    }

    private static string AssembleMarkdown(
        TranscriptMetadata meta,
        HandoffOptions options,
        long beforeTokens,
        int estimatedAfterPlaceholder,
        string goal,
        string currentState,
        IReadOnlyList<string> filesTouched,
        IReadOnlyList<string> keyDecisions,
        IReadOnlyList<string> openBlockers,
        string nextStep)
    {
        var sb = new StringBuilder();
        var title = string.IsNullOrWhiteSpace(meta.ChatName) ? "Untitled chat" : meta.ChatName.Trim();
        sb.AppendLine($"# Session Handoff — {title}");

        var sourceParts = new List<string>
        {
            string.IsNullOrWhiteSpace(meta.Model) ? meta.Provider : $"{meta.Provider} (`{meta.Model}`)",
        };
        if (options.IncludeWorkspacePath && !string.IsNullOrWhiteSpace(meta.WorkspacePath))
        {
            sourceParts.Add($"**Workspace:** `{meta.WorkspacePath}`");
        }

        if (!string.IsNullOrWhiteSpace(meta.GitBranch))
        {
            sourceParts.Add($"**Branch:** `{meta.GitBranch}`");
        }

        sourceParts.Add($"**Generated:** {DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"- **Source:** {string.Join(" · ", sourceParts)}");

        var afterTokens = Math.Max(1, estimatedAfterPlaceholder);
        var pct = beforeTokens > 0
            ? Math.Clamp((1.0 - (double)afterTokens / beforeTokens) * 100.0, 0, 99.9)
            : 0;
        sb.AppendLine($"- **Compaction:** Before: ~{FormatTokenCount(beforeTokens)} tokens -> Handoff: ~{FormatTokenCount(afterTokens)} tokens (~{pct:0.#}% smaller)");
        sb.AppendLine();

        sb.AppendLine("## Goal");
        sb.AppendLine(goal);
        sb.AppendLine();

        sb.AppendLine("## Current State");
        sb.AppendLine(currentState);
        sb.AppendLine();

        sb.AppendLine("## Files Touched");
        if (filesTouched.Count == 0)
        {
            sb.AppendLine("- _None observed in tool calls._");
        }
        else
        {
            foreach (var file in filesTouched)
            {
                sb.AppendLine($"- {file}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Key Decisions");
        if (keyDecisions.Count == 0)
        {
            sb.AppendLine("- _None explicitly extracted._");
        }
        else
        {
            foreach (var decision in keyDecisions)
            {
                sb.AppendLine($"- {decision}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Open Blockers");
        if (openBlockers.Count == 0)
        {
            sb.AppendLine("- _None observed._");
        }
        else
        {
            foreach (var blocker in openBlockers)
            {
                sb.AppendLine($"- {blocker}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Exact Next Step");
        sb.Append(nextStep);
        return sb.ToString();
    }

    private static string FormatTokenCount(long tokens) => tokens switch
    {
        >= 1_000_000 => $"{tokens / 1_000_000.0:0.0}M",
        >= 10_000 => $"{tokens / 1_000.0:0}k",
        >= 1_000 => $"{tokens / 1_000.0:0.0}k",
        _ => tokens.ToString(CultureInfo.InvariantCulture),
    };
}
