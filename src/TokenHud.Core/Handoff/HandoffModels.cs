namespace TokenHud.Core.Handoff;

public enum TranscriptRole
{
    User,
    Assistant,
}

public enum ToolActivityKind
{
    Read,
    Write,
    Command,
    Other,
}

public sealed record TranscriptMetadata(
    string Provider,
    string? ChatName,
    string? Model,
    string? WorkspacePath,
    string? GitBranch,
    long? MeasuredContextTokens,
    DateTimeOffset? LastActivityAt);

public sealed record TranscriptTurn(
    TranscriptRole Role,
    string Text,
    DateTimeOffset? Timestamp);

public sealed record ToolActivity(
    string Name,
    ToolActivityKind Kind,
    string? TargetPath,
    string? CommandSummary,
    int? ExitCode,
    string? ErrorExcerpt,
    DateTimeOffset? Timestamp);

public sealed record TranscriptDocument(
    TranscriptMetadata Metadata,
    IReadOnlyList<TranscriptTurn> Turns,
    IReadOnlyList<ToolActivity> ToolActivities,
    long EstimatedRawTokens,
    IReadOnlyList<string> Warnings);

public sealed record HandoffOptions(
    int MaxEstimatedTokens = 2_200,
    bool IncludeWorkspacePath = true);

public sealed record HandoffPacket(
    string Markdown,
    long BeforeTokens,
    bool BeforeTokensEstimated,
    int EstimatedHandoffTokens,
    double ReductionPercent,
    IReadOnlyList<string> Warnings);

public interface ISessionTranscriptReader
{
    string ProviderName { get; }

    Task<TranscriptDocument> ReadAsync(
        string path,
        TranscriptMetadata? hint = null,
        CancellationToken cancellationToken = default);
}

public interface IHandoffGenerator
{
    HandoffPacket Generate(TranscriptDocument document, HandoffOptions? options = null);
}

/// <summary>
/// Extension seam for v0.2 optional local or cheap-model refinement of a deterministic handoff draft.
/// </summary>
public interface IHandoffRefiner
{
    Task<HandoffPacket> RefineAsync(
        HandoffPacket draft,
        TranscriptDocument document,
        HandoffOptions options,
        CancellationToken cancellationToken = default);
}
