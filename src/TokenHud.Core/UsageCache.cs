using System.Collections.Concurrent;

namespace TokenHud.Core;

public sealed class UsageCache
{
    private sealed record Entry(long Length, DateTime LastWriteUtc, IReadOnlyList<UsageSnapshot> History);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly RolloutReader _reader;
    private readonly AntigravityUsageReader _antigravityReader;

    public UsageCache(RolloutReader reader, AntigravityUsageReader? antigravityReader = null)
    {
        _reader = reader;
        _antigravityReader = antigravityReader ?? new AntigravityUsageReader();
    }

    public Task<IReadOnlyList<UsageSnapshot>> GetAsync(string path, CancellationToken cancellationToken = default) =>
        GetAsync(path, "Codex", cancellationToken);

    public async Task<IReadOnlyList<UsageSnapshot>> GetAsync(
        string path,
        string provider,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return [];
        }

        var info = new FileInfo(path);
        if (_entries.TryGetValue(path, out var cached) &&
            cached.Length == info.Length &&
            cached.LastWriteUtc == info.LastWriteTimeUtc)
        {
            return cached.History;
        }

        var history = string.Equals(provider, "Antigravity", StringComparison.OrdinalIgnoreCase)
            ? await _antigravityReader.ReadRecentUsageAsync(path, cancellationToken: cancellationToken).ConfigureAwait(false)
            : await _reader.ReadRecentUsageAsync(path, cancellationToken: cancellationToken).ConfigureAwait(false);
        _entries[path] = new Entry(info.Length, info.LastWriteTimeUtc, history);
        return history;
    }

    public void Invalidate(string path) => _entries.TryRemove(path, out _);
}
