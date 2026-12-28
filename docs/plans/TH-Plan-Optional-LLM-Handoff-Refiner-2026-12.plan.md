---
title: Plan - Feature: Optional LLM Handoff Refiner
ticket: https://app.notion.com/p/TH-Plan-Feature-Optional-LLM-Handoff-Refiner-4440b9c6786f817c91ccdc084ea7840a
status: planned
priority: 
state: 
due: 
appetite: M
version: 1.2.0
impact: minor
dependsOn: 
devTicketKey: TH:TH-Plan-Optional-LLM-Handoff-Refiner-2026-12
agent: Codex
---
# Optional LLM Handoff Refiner

## Summary

Implement the opt-in `IHandoffRefiner` (`HttpHandoffRefiner`) supporting OpenAI-compatible local/cheap-model endpoints (such as `local-llm-router` or Ollama) to polish deterministic Session Handoff State Packets without weakening TokenHUD's passive metadata-only boundary. Add opt-in settings (`HandoffRefinerEnabled`, `HandoffRefinerEndpoint`, `HandoffRefinerModel`) in `HudSettings` and wire fail-closed fallback into `MainWindow` when enabled.

## Context

- `src/TokenHud.Core/Handoff/HandoffModels.cs` already defines the `IHandoffRefiner` extension seam (`Task<HandoffPacket> RefineAsync(HandoffPacket draft, TranscriptDocument document, HandoffOptions options, CancellationToken cancellationToken = default)`).
- Passive monitoring (`CodexCatalog`, `RolloutReader`, `AntigravityCatalog`, `AntigravityUsageReader`, `UsageCache`, `SnapshotBuilder`, `RollingDiagnostics`) must remain 100% metadata-only and offline per ADR 0001.
- Opt-in refinement must NEVER send network traffic unless explicitly enabled and configured with a valid endpoint URL, and must fail closed to the deterministic draft on timeout, error, or oversized/empty responses.

## Open questions

None

## Acceptance criteria

- [ ] AC1: WHEN `HttpHandoffRefiner.RefineAsync` is invoked with a configured OpenAI-compatible endpoint THE SYSTEM SHALL POST the deterministic draft (never raw transcript dumps), parse the refined Markdown, enforce `options.MaxEstimatedTokens`, and recompute `EstimatedHandoffTokens` and `ReductionPercent`.
- [ ] AC2: WHEN refinement is disabled, unconfigured, times out, returns non-2xx/invalid JSON/empty text, or uses a non-HTTP(S) scheme THE SYSTEM SHALL fail closed and return the deterministic `draft` with an explicit warning without throwing.
- [ ] AC3: WHEN `HudSettings` loads/saves THE SYSTEM SHALL support opt-in `HandoffRefinerEnabled` (default `false`), `HandoffRefinerEndpoint`, and `HandoffRefinerModel` with full backward compatibility for existing `settings.json` files.
- [ ] AC4: WHEN `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` run THE SYSTEM SHALL build with zero warnings (`TreatWarningsAsErrors=true`) and pass all existing and anonymized `HandoffRefinerTests.cs` checks (using a fake `HttpMessageHandler`, zero live network calls).

## Steps

- [ ] Implement `HandoffRefinerOptions` and `HttpHandoffRefiner` in `src/TokenHud.Core/Handoff/HttpHandoffRefiner.cs` (AC1, AC2)
- [ ] Add opt-in refiner properties to `src/TokenHud.Core/HudSettings.cs` and wire opt-in refinement into `MainWindow.GenerateHandoffAsync` (AC2, AC3)
- [ ] Add anonymized fake-handler unit tests in `tests/TokenHud.SelfTest/HandoffRefinerTests.cs` and register them in `tests/TokenHud.SelfTest/Program.cs` (AC1, AC2, AC4)
- [ ] Verify `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` pass (AC4)

## Risks

- Accidental network calls during passive monitoring or default settings; mitigated by defaulting `HandoffRefinerEnabled = false` and never invoking `IHandoffRefiner` outside explicit `Copy handoff` / `Save handoff…` actions.
- Model returning bloated or malformed output; mitigated by hard `MaxEstimatedTokens` truncation and empty-content fallback to the deterministic draft.

## Out of scope

- Standalone `TokenHud.Cli` binary (Loop 7 / next `v1.2.0` PR).
- Cloud provider API key management or OAuth flows.

## Notes

Aaron requested `/adw-loop Through the remaining milestones 1.2 and 1.3. codex` on 2026-12-28.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
