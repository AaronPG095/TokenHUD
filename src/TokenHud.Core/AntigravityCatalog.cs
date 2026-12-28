using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TokenHud.Core;

public sealed class AntigravityPaths
{
    public AntigravityPaths(string? antigravityHome = null)
    {
        Home = string.IsNullOrWhiteSpace(antigravityHome)
            ? Environment.GetEnvironmentVariable("ANTIGRAVITY_HOME")
              ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "antigravity")
            : antigravityHome;
    }

    public string Home { get; }
    public string Brain => Path.Combine(Home, "brain");
    public string Annotations => Path.Combine(Home, "annotations");
}

public sealed partial class AntigravityCatalog
{
    private sealed record AnnotationInfo(string Title, bool Archived);

    [GeneratedRegex(@"title\s*:\s*""((?:\\.|[^""\\])*)""", RegexOptions.Compiled)]
    private static partial Regex PbtxtTitleRegex();

    [GeneratedRegex(@"\barchived\s*:\s*true\b", RegexOptions.Compiled)]
    private static partial Regex PbtxtArchivedRegex();

    private readonly AntigravityPaths _paths;

    public AntigravityCatalog(AntigravityPaths paths)
    {
        _paths = paths;
    }

    public async Task<CatalogResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_paths.Brain))
        {
            return new CatalogResult([], false, "Antigravity brain directory not found.");
        }

        var annotations = await LoadAnnotationsAsync(cancellationToken).ConfigureAwait(false);
        var subagentParents = await LoadSubagentParentsAsync(cancellationToken).ConfigureAwait(false);
        var threads = new List<ThreadRecord>();

        foreach (var dir in Directory.EnumerateDirectories(_paths.Brain))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var folderName = Path.GetFileName(dir);
            if (!Guid.TryParse(folderName, out _))
            {
                continue;
            }

            var transcriptPath = Path.Combine(dir, ".system_generated", "logs", "transcript.jsonl");
            if (!File.Exists(transcriptPath))
            {
                continue;
            }

            var info = new FileInfo(transcriptPath);
            var createdAt = new DateTimeOffset(info.CreationTimeUtc, TimeSpan.Zero);
            var updatedAt = new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero);
            annotations.TryGetValue(folderName, out var annotation);
            subagentParents.TryGetValue(folderName, out var parent);

            threads.Add(new ThreadRecord(
                folderName,
                transcriptPath,
                createdAt,
                updatedAt,
                string.Empty,
                annotation?.Title ?? string.Empty,
                0,
                Archived: annotation?.Archived ?? false,
                Model: null,
                ReasoningEffort: null,
                AgentNickname: null,
                AgentRole: parent.Role,
                ParentThreadId: parent.ParentId,
                SpawnStatus: null,
                Provider: "Antigravity"));
        }

        var ordered = threads.OrderByDescending(t => t.UpdatedAt).ToArray();
        return new CatalogResult(ordered, true, $"Reading Antigravity ({ordered.Length} chats)");
    }

    private async Task<Dictionary<string, AnnotationInfo>> LoadAnnotationsAsync(CancellationToken cancellationToken)
    {
        var annotations = new Dictionary<string, AnnotationInfo>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(_paths.Annotations))
        {
            return annotations;
        }

        foreach (var path in Directory.EnumerateFiles(_paths.Annotations, "*.pbtxt", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = Path.GetFileNameWithoutExtension(path);
            if (!Guid.TryParse(id, out _))
            {
                continue;
            }

            try
            {
                var content = await ReadSharedTextAsync(path, cancellationToken).ConfigureAwait(false);
                var titleMatch = PbtxtTitleRegex().Match(content);
                var title = titleMatch.Success ? UnescapePbtxtString(titleMatch.Groups[1].Value) : string.Empty;
                var archived = PbtxtArchivedRegex().IsMatch(content);
                annotations[id] = new AnnotationInfo(title, archived);
            }
            catch (IOException)
            {
                // Skip locked or transient annotation files.
            }
        }

        return annotations;
    }

    private async Task<Dictionary<string, (string ParentId, string? Role)>> LoadSubagentParentsAsync(CancellationToken cancellationToken)
    {
        var parents = new Dictionary<string, (string ParentId, string? Role)>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(_paths.Brain))
        {
            return parents;
        }

        foreach (var dir in Directory.EnumerateDirectories(_paths.Brain))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parentId = Path.GetFileName(dir);
            if (!Guid.TryParse(parentId, out _))
            {
                continue;
            }

            var subagentsDir = Path.Combine(dir, ".system_generated", "subagents");
            if (!Directory.Exists(subagentsDir))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(subagentsDir, "*.json", SearchOption.TopDirectoryOnly))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var childId = Path.GetFileNameWithoutExtension(file);
                if (!Guid.TryParse(childId, out _) || string.Equals(childId, parentId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string? role = null;
                try
                {
                    var json = await ReadSharedTextAsync(file, cancellationToken).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        using var doc = JsonDocument.Parse(json);
                        if (doc.RootElement.ValueKind == JsonValueKind.Object)
                        {
                            role = TryGetString(doc.RootElement, "role")
                                   ?? TryGetString(doc.RootElement, "name")
                                   ?? TryGetString(doc.RootElement, "type");
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException)
                {
                    // Subagent metadata file may be empty or mid-write; parent link is still valid.
                }

                parents[childId] = (parentId, role);
            }
        }

        return parents;
    }

    private static async Task<string> ReadSharedTextAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    [GeneratedRegex(@"\\([""\\n])", RegexOptions.Compiled)]
    private static partial Regex PbtxtUnescapeRegex();

    private static string UnescapePbtxtString(string raw) =>
        PbtxtUnescapeRegex().Replace(raw, static match => match.Groups[1].Value switch
        {
            "n" => " ",
            _ => match.Groups[1].Value,
        }).Trim();

    private static string? TryGetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;
}
