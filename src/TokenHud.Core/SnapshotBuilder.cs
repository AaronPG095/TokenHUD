namespace TokenHud.Core;

public sealed class SnapshotBuilder
{
    private readonly CodexCatalog _catalog;
    private readonly AntigravityCatalog? _antigravityCatalog;
    private readonly UsageCache _usage;

    public SnapshotBuilder(CodexCatalog catalog, UsageCache usage, AntigravityCatalog? antigravityCatalog = null)
    {
        _catalog = catalog;
        _antigravityCatalog = antigravityCatalog;
        _usage = usage;
    }

    public async Task<HudSnapshot> BuildAsync(
        string? pinnedThreadId,
        BudgetPolicy policy,
        bool includeArchived,
        string? search,
        CancellationToken cancellationToken = default,
        ContextBudgetProfiles? profiles = null)
    {
        profiles ??= new ContextBudgetProfiles();
        var codexTask = _catalog.LoadAsync(cancellationToken);
        var agyTask = _antigravityCatalog?.LoadAsync(cancellationToken);
        var codexCatalog = await codexTask.ConfigureAwait(false);
        var agyCatalog = agyTask is not null ? await agyTask.ConfigureAwait(false) : null;

        var mergedThreads = agyCatalog is null
            ? codexCatalog.Threads
            : codexCatalog.Threads
                .Concat(agyCatalog.Threads)
                .DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        var databaseAvailable = codexCatalog.DatabaseAvailable || (agyCatalog?.DatabaseAvailable ?? false);
        var status = agyCatalog is not null && agyCatalog.Threads.Count > 0
            ? $"{codexCatalog.Status} · {agyCatalog.Status}"
            : codexCatalog.Status;

        var catalog = new CatalogResult(mergedThreads, databaseAvailable, status);
        var byId = catalog.Threads.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var children = catalog.Threads
            .Where(item => item.ParentThreadId is not null)
            .GroupBy(item => item.ParentThreadId!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(item => item.CreatedAt).ToArray(), StringComparer.Ordinal);

        var roots = catalog.Threads
            .Where(item => item.IsTopLevel)
            .OrderByDescending(item => Flatten(item, children).Max(entry => entry.Thread.UpdatedAt))
            .ToArray();
        var recentRoots = roots.Where(item => !item.Archived).Take(6).ToList();

        ThreadRecord? pinned = null;
        if (!string.IsNullOrWhiteSpace(pinnedThreadId) && byId.TryGetValue(pinnedThreadId, out var pinnedRecord))
        {
            pinned = FindRoot(pinnedRecord, byId);
        }

        var trackedRoot = pinned ?? recentRoots.FirstOrDefault();
        var observedAt = DateTimeOffset.UtcNow;
        var usageTasks = recentRoots
            .DistinctBy(item => item.Id)
            .Select(root => BuildChatUsageAsync(root, children, policy, profiles, observedAt, cancellationToken))
            .ToArray();
        var sampled = await Task.WhenAll(usageTasks).ConfigureAwait(false);
        var recent = sampled.Select(item => item.Chat).ToArray();

        ChatUsage? tracked = null;
        if (trackedRoot is not null)
        {
            tracked = recent.FirstOrDefault(item => item.Root.Id == trackedRoot.Id)
                ?? (await BuildChatUsageAsync(trackedRoot, children, policy, profiles, observedAt, cancellationToken).ConfigureAwait(false)).Chat;
        }

        var normalizedSearch = search?.Trim();
        var searchable = roots
            .Where(item => includeArchived || !item.Archived)
            .Where(item => string.IsNullOrWhiteSpace(normalizedSearch) ||
                item.Title.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                item.Id.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                item.Cwd.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                item.Provider.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase))
            .Take(200)
            .ToArray();

        var refreshedAt = DateTimeOffset.Now;
        var latestQuota = AccountQuota.LatestFrom(sampled.SelectMany(item => item.QuotaObservations), refreshedAt);
        var parsedCount = recent.SelectMany(item => item.Threads).Count(item => item.Latest is not null);

        return new HudSnapshot(
            tracked,
            recent,
            searchable,
            latestQuota,
            refreshedAt,
            catalog.DatabaseAvailable,
            parsedCount,
            catalog.Status);
    }

    private async Task<(ChatUsage Chat, UsageSnapshot[] QuotaObservations)> BuildChatUsageAsync(
        ThreadRecord root,
        IReadOnlyDictionary<string, ThreadRecord[]> children,
        BudgetPolicy policy,
        ContextBudgetProfiles profiles,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        var flattened = Flatten(root, children);
        var histories = await Task.WhenAll(flattened.Select(async item =>
            (item.Thread, item.Depth, History: item.Depth == 0 || item.Thread.IsActivelyRunning(observedAt)
                ? await _usage.GetAsync(item.Thread.RolloutPath, item.Thread.Provider, cancellationToken).ConfigureAwait(false)
                : (IReadOnlyList<UsageSnapshot>)[]))).ConfigureAwait(false);

        var breakdown = histories.Select(item =>
        {
            var latest = item.History.LastOrDefault();
            var modelLimit = item.History
                .OrderBy(sample => sample.Timestamp)
                .LastOrDefault(sample => sample.ModelContextWindow >= 2)?.ModelContextWindow;
            var budget = profiles.Resolve(policy.Budget, root.Id, modelLimit);
            var effectivePolicy = policy with { Budget = budget.EffectiveTokens };
            return new ThreadBreakdown(item.Thread, latest, BudgetAnalyzer.Analyze(item.History, effectivePolicy), item.Depth)
            {
                Budget = budget,
            };
        }).ToArray();

        var rootBreakdown = breakdown[0];
        var treeConsumption = breakdown.Aggregate(TokenBreakdown.Empty, (total, item) =>
            total + (item.Latest is { HasSessionTotal: true } latest
                ? latest.SessionTotal
                : new TokenBreakdown(0, 0, 0, 0, 0, item.Thread.CatalogTokensUsed)));
        var highestChild = breakdown
            .Skip(1)
            .Where(item => item.Analysis.Zone != BudgetZone.Unavailable && item.Thread.IsActivelyRunning(observedAt))
            .OrderByDescending(item => item.Analysis.Load)
            .FirstOrDefault();
        var lastActivity = breakdown
            .Select(item => Max(item.Thread.UpdatedAt, item.Latest?.Timestamp ?? DateTimeOffset.MinValue))
            .Max();

        var chat = new ChatUsage(
            root,
            rootBreakdown.Latest,
            rootBreakdown.Analysis,
            treeConsumption,
            breakdown,
            highestChild,
            lastActivity)
        {
            Budget = rootBreakdown.Budget,
        };
        var quotaObservations = histories.SelectMany(item => item.History)
            .Where(item => item.Quota is not null)
            .ToArray();
        return (chat, quotaObservations);
    }

    private static IReadOnlyList<(ThreadRecord Thread, int Depth)> Flatten(
        ThreadRecord root,
        IReadOnlyDictionary<string, ThreadRecord[]> children)
    {
        var output = new List<(ThreadRecord, int)> { (root, 0) };
        var visited = new HashSet<string>(StringComparer.Ordinal) { root.Id };

        void AddChildren(ThreadRecord parent, int depth)
        {
            if (!children.TryGetValue(parent.Id, out var directChildren))
            {
                return;
            }

            foreach (var child in directChildren)
            {
                if (!visited.Add(child.Id))
                {
                    continue;
                }

                output.Add((child, depth));
                AddChildren(child, depth + 1);
            }
        }

        AddChildren(root, 1);
        return output;
    }

    private static ThreadRecord FindRoot(ThreadRecord record, IReadOnlyDictionary<string, ThreadRecord> byId)
    {
        var current = record;
        var visited = new HashSet<string>(StringComparer.Ordinal) { current.Id };
        while (current.ParentThreadId is { } parentId && byId.TryGetValue(parentId, out var parent) && visited.Add(parent.Id))
        {
            current = parent;
        }

        return current;
    }

    private static DateTimeOffset Max(DateTimeOffset left, DateTimeOffset right) => left > right ? left : right;
}
