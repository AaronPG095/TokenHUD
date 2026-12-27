---
title: Plan - Feature: Live Antigravity Discovery
ticket: https://app.notion.com/p/TH-Plan-Feature-Live-Antigravity-Discovery-4430b9c6786f81129985c572ffdf000e
status: planned
priority: 
state: 
due: 
appetite: M
version: 1.1.0
impact: minor
dependsOn: 
devTicketKey: TH:TH-Plan-Live-Antigravity-Discovery-2026-12
agent: Codex
---
# Live Antigravity Discovery

## Summary

Add live, metadata-only Antigravity catalog discovery (`AntigravityCatalog`, `AntigravityUsageReader`) merged alongside Codex in `SnapshotBuilder` and `HudMonitor`, with accurate cached+uncached Context Load math, `.pbtxt` title/archived parsing, `.system_generated/subagents/` parent-child tree nesting, Expanded View provider filters (`All`, `Antigravity`, `Codex`), and `AntigravityTranscriptReader` dispatch for on-demand Handoff.

## Context

- Verified reference implementation exists on local branch `gemini/session-handoff-fluent-styling` (`fe86ecd`).
- `AntigravityTranscriptReader` already shipped in PR #26 under `src/TokenHud.Core/Handoff/`.
- `main` now includes `ContextBudgetProfiles`, `MetricsHistoryStore`, and `ProviderTelemetryStore`, so `SnapshotBuilder` and `MainWindow` must preserve all existing behavior while integrating Antigravity.

## Open questions

None

## Acceptance criteria

- [ ] AC1: WHEN `AntigravityCatalog.LoadAsync` scans `%USERPROFILE%\.gemini\antigravity` THE SYSTEM SHALL discover `brain/<guid>/.system_generated/logs/transcript.jsonl`, parse clean `title` and `archived:true` from single-line `annotations/<guid>.pbtxt`, and link `.system_generated/subagents/<child-guid>.json` via `ParentThreadId`/`AgentRole`.
- [ ] AC2: WHEN `AntigravityUsageReader.ReadRecentUsageAsync` reads `PLANNER_RESPONSE` entries passively THE SYSTEM SHALL ignore message content and compute `InputTokens = input_tokens + cache_read_tokens`, `CachedInputTokens = cache_read_tokens`, `NewInputTokens = input_tokens`, and `TotalTokens = input_tokens + cache_read_tokens + output_tokens`.
- [ ] AC3: WHEN `UsageCache`, `SnapshotBuilder`, and `HudMonitor` run THE SYSTEM SHALL merge Codex and Antigravity chats by recency, watch Antigravity brain/annotations live, and preserve all existing `ContextBudgetProfiles` / `MetricsHistory` / `ProviderTelemetry` behavior.
- [ ] AC4: WHEN a user uses Expanded View THE SYSTEM SHALL dispatch `AntigravityTranscriptReader` for Antigravity handoffs, label provider provenance (`Antigravity` / `Codex`), and filter chats via `All`, `Antigravity`, and `Codex` buttons.
- [ ] AC5: WHEN `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` run THE SYSTEM SHALL build with zero warnings (`TreatWarningsAsErrors=true`) and pass all existing and anonymized `AntigravityTests.cs` checks.

## Steps

- [ ] Port `AntigravityCatalog.cs`, `AntigravityUsageReader.cs`, and `AntigravityTests.cs` from `gemini/session-handoff-fluent-styling` (AC1, AC2, AC5)
- [ ] Extend `ThreadRecord`, `UsageCache`, `SnapshotBuilder`, and `HudMonitor` for multi-provider discovery and live watching (AC3)
- [ ] Wire `AntigravityCatalog`, `AntigravityTranscriptReader`, provider labels, and `All`/`Antigravity`/`Codex` filter buttons in `MainWindow.xaml` and `MainWindow.xaml.cs` (AC4)
- [ ] Register `AntigravityTests` in `tests/TokenHud.SelfTest/Program.cs` and verify `dotnet build` + `TokenHud.SelfTest` pass (AC5)

## Risks

- `SnapshotBuilder.cs` and `MainWindow.xaml.cs` on `main` contain `ContextBudgetProfiles` and `MetricsHistory` logic not present on the older branch; mitigated by inspecting `main` first and making surgical edits.

## Out of scope

- Claude Code session handoff reader (Loop 5 / next Phase 2 PR).
- Optional LLM refiner and CLI (`v1.2.0`).

## Notes

Aaron requested `/adw-loop` through all remaining work in `docs/ROADMAP.md` using Codex on 2026-12-27.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
