# Provider Contracts (Cross-Platform)

Provider-neutral contracts shared by Windows (`TokenHud.App` / WPF), the headless CLI (`TokenHud.Cli`), and future native shells (e.g., macOS SwiftUI) per [ADR 0003](adr/0003-native-platform-shells.md).

## Architectural Boundaries

1. **Local-first & metadata-only passive boundary ([ADR 0001](adr/0001-local-first-data-boundary.md)):**
   - Passive monitors (`CodexCatalog`, `RolloutReader`, `AntigravityCatalog`, `AntigravityUsageReader`, `UsageCache`, `SnapshotBuilder`, `RollingDiagnostics`) **never** read, cache, display, or log prompt/transcript text.
   - Transcript content is read **only** on explicit user action (**Copy handoff**, **Save handoff…**, or `tokenhud-cli handoff`), processed transiently in memory, and immediately discarded.
2. **Provider capability ladder ([ADR 0002](adr/0002-provider-capability-ladder.md)):**
   - Every provider adapter declares its support level and fails closed on unsupported actions.
   - Undocumented local-storage adapters remain visibly **Experimental** and read-only.

## Core Telemetry Records (`TokenHud.Core`)

- **`ThreadRecord`**: Provider-neutral session descriptor (`Id`, `RolloutPath`, `CreatedAt`, `UpdatedAt`, `Cwd`, `Title`, `CatalogTokensUsed`, `Archived`, `Model`, `ReasoningEffort`, `AgentNickname`, `AgentRole`, `ParentThreadId`, `SpawnStatus`, `Provider`).
- **`TokenBreakdown`**: Exact reported token fields flagged via `TokenFields` (`Input`, `CachedInput`, `CacheWrite`, `Output`, `Reasoning`, `Total`). Missing fields remain distinguishable from measured zero.
- **`UsageSnapshot`**: Timestamped `SessionTotal`, latest `Context`, optional `ModelContextWindow`, and optional `AccountQuota` (five-hour and weekly windows classified strictly by duration, never position).
- **`ContextOriginEstimate`**: Broad, explicitly estimated `InstructionsTokens` vs `WorkingContextTokens` split (`IsEstimated = true`, exact sum invariant equal to `ContextLoad`, zero prompt/rule names).

## On-Demand Session Handoff Contracts (`TokenHud.Core.Handoff`)

- **`ISessionTranscriptReader`**:
  - `ProviderName` (`"Codex"`, `"Antigravity"`, `"Claude Code"`)
  - `ReadAsync(path, hint?, cancellationToken?) -> Task<TranscriptDocument>`
  - Implementations must open active files read-only (`FileShare.ReadWrite | FileShare.Delete`), skip reasoning/developer/system traces, strip ANSI/base64 dumps, and return warnings on missing/empty/malformed lines without throwing.
- **`IHandoffGenerator`**:
  - `Generate(document, options?) -> HandoffPacket`
  - Emits the 6-section Markdown State Packet (`Goal`, `Current State`, `Files Touched`, `Key Decisions`, `Open Blockers`, `Exact Next Step`) capped strictly to `options.MaxEstimatedTokens`.
- **`IHandoffRefiner`** (opt-in v0.2 seam):
  - `RefineAsync(draft, document, options, cancellationToken?) -> Task<HandoffPacket>`
  - `HttpHandoffRefiner` sends only `draft.Markdown` (never raw transcripts) to an explicitly configured `http(s)` OpenAI-compatible endpoint and fails closed to `draft` on any error or timeout.
- **`HandoffAutoDetector`**:
  - Resolves the appropriate `ISessionTranscriptReader` by explicit override, path convention, or JSONL marker sniffing.

## Current Provider Matrix

| Provider | Passive Monitoring | On-Demand Handoff | Support Level |
| --- | --- | --- | --- |
| Codex | SQLite metadata + `token_count` JSONL tail | `CodexRolloutTranscriptReader` | Experimental (read-only) |
| Antigravity | `brain/*/transcript.jsonl` `PLANNER_RESPONSE` + `.pbtxt` titles/archived + `.system_generated/subagents/` | `AntigravityTranscriptReader` | Experimental (read-only) |
| Claude Code | Status-line feed (`VendorStatusLine`) | `ClaudeCodeTranscriptReader` | Local observation / Experimental |
| Cursor | Explicit local telemetry import (`CursorTelemetryImport`) | _Planned_ | Local observation |
