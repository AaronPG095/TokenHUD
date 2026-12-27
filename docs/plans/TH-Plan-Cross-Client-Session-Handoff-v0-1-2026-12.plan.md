---
title: Plan - Feature: Cross Client Session Handoff v0.1
ticket: https://app.notion.com/p/TH-Plan-Feature-Cross-Client-Session-Handoff-v0-1-4430b9c6786f810bac69e58c4a697cd0
status: planned
priority: 
state: 
due: 
appetite: M
version: 1.1.0
impact: minor
dependsOn: 
devTicketKey: TH:TH-Plan-Cross-Client-Session-Handoff-v0-1-2026-12
agent: Codex
---
# Cross Client Session Handoff v0.1

## Summary

Port the deterministic, zero-token Session Handoff v0.1 engine (`ISessionTranscriptReader`, `CodexRolloutTranscriptReader`, `AntigravityTranscriptReader`, `TranscriptSanitizer`, `DeterministicHandoffGenerator`, and v0.2 `IHandoffRefiner` seam) onto `main`'s multi-provider architecture. Expose **Copy handoff** and **Save handoff…** above the fold in Expanded View and apply the Fluent Studio control styling fixes (`Label`, `RecognizesAccessKey`, `PrimaryButton`, `TextBox`, `ScrollBar`, `DataGrid`, `ResizeMode="CanResize"`, and empty Token Flow bar collapse).

## Context

- Verified reference implementation exists on local branch `gemini/session-handoff-fluent-styling` (`fe86ecd`).
- `main` now includes PRs `#15`–`#25` (`ContextBudgetProfiles`, `BudgetAlerts`, `MetricsHistoryStore`, `ProviderTelemetryStore`, `MainWindow.Providers.cs`, `MainWindow.History.cs`, and `docs/ROADMAP.md`).
- Passive monitoring (`CodexCatalog`, `RolloutReader`, `UsageCache`, `SnapshotBuilder`, `RollingDiagnostics`) must remain 100% metadata-only per ADR 0001.

## Open questions

None

## Acceptance criteria

- [ ] AC1: WHEN `DeterministicHandoffGenerator` processes a Codex or Antigravity log via `ISessionTranscriptReader` THE SYSTEM SHALL emit a 6-section Markdown State Packet (`Goal`, `Current State`, `Files Touched`, `Key Decisions`, `Open Blockers`, `Exact Next Step`) with ANSI/tool dumps stripped, `Before -> Handoff` comparison, and length capped within `MaxEstimatedTokens` (default `2,200`).
- [ ] AC2: WHEN passive monitoring runs or handoff executes on-demand THE SYSTEM SHALL keep passive telemetry 100% metadata-only, read transcript content only on explicit user action without persisting it, and log only numeric counters (`before_tokens`, `handoff_tokens`) to `RollingDiagnostics`.
- [ ] AC3: WHEN a user opens Expanded View THE SYSTEM SHALL show **Copy handoff** and **Save handoff…** above the fold beside **Follow latest** / **Pin chat**, elevate **Copy handoff** to `PrimaryButton` in `Critical`/`OverBudget` zones, and display inline `Before -> Handoff` status feedback.
- [ ] AC4: WHEN TokenHUD renders in Light, Dark, or High Contrast mode THE SYSTEM SHALL style `Label`, `PrimaryButton`, `QuietButton` (with `RecognizesAccessKey="True"`), rounded `TextBox`, quiet zinc `ScrollBar`, and cleaner `DataGrid` headers/rows, use `ResizeMode="CanResize"`, and hide empty Token Flow mini-bars.
- [ ] AC5: WHEN `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` run THE SYSTEM SHALL build with zero warnings (`TreatWarningsAsErrors=true`) and pass all existing and anonymized handoff fixture tests.

## Steps

- [ ] Port `src/TokenHud.Core/Handoff/` (`HandoffModels.cs`, `TranscriptSanitizer.cs`, `CodexRolloutTranscriptReader.cs`, `AntigravityTranscriptReader.cs`, `DeterministicHandoffGenerator.cs`) from `gemini/session-handoff-fluent-styling` (AC1, AC2)
- [ ] Wire **Copy handoff**, **Save handoff…**, and `HandoffStatusLabel` above the fold in `MainWindow.xaml` / `MainWindow.xaml.cs` and update `ThemeService.cs` if needed (AC2, AC3)
- [ ] Apply Fluent Studio styling fixes in `App.xaml` and `MainWindow.xaml` (`Label`, `RecognizesAccessKey`, `PrimaryButton`, `TextBox`, `ScrollBar`, `DataGrid`, `ResizeMode="CanResize"`, empty Token Flow bar collapse) (AC4)
- [ ] Add anonymized fixture tests in `tests/TokenHud.SelfTest/HandoffTests.cs` and register them in `Program.cs` (AC1, AC2, AC5)
- [ ] Run `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` (AC5)

## Risks

- `MainWindow.xaml` and `MainWindow.xaml.cs` diverged on `main` after PRs `#15`–`#20`; mitigated by applying surgical edits via Codex and verifying clean compilation + all SelfTest checks.

## Out of scope

- Live Antigravity catalog discovery & subagent tree nesting (Phase 2 of `v1.1.0`).
- Optional LLM refiner and standalone CLI (`v1.2.0`).

## Notes

Aaron requested `/adw-loop` using Codex on 2026-12-27 to advance through tooling sync, roadmap, and Phase 1.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
