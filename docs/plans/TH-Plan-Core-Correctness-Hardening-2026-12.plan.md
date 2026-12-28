---
title: Plan - Bug: Core Correctness Hardening
ticket: https://app.notion.com/p/TH-Plan-Bug-Core-Correctness-Hardening-4440b9c6786f81e1b215d21b1bb5b520
status: shipped
priority: 
state: 
due: 
appetite: S
version: 1.4.0
impact: patch
dependsOn: 
devTicketKey: TH:TH-Plan-Core-Correctness-Hardening-2026-12
agent: Codex
branch: codex/v1-4-core-hardening
worktree: TokenHUD
reviewedBy: Gemini
reviewVerdict: pass
reviewSession: 56df318a-5726-47d4-bb5e-77f6c9f43efb
reviewProvenance: session-id
baseBranch: main
reviewFingerprint: 21ae8111794aa0e5eef8335c9fe58b15300c818b826bda85f8f94d51060c87b7
pr: https://github.com/AaronPG095/TokenHUD/pull/34
---
# Core Correctness Hardening

## Summary

Resolve all `P2` correctness, resource-lifecycle, and refiner test-coverage findings from the `repo-health` audit (`dd03ba6`): reuse a shared `HttpClient` in `MainWindow` for opt-in `HttpHandoffRefiner`, enforce the 45% cap consistently on `ContextOriginEstimator` for loads below `8,000`, fix `AntigravityCatalog.UnescapePbtxtString` escape ordering and case-insensitive ID deduplication in `SnapshotBuilder`, and add timeout/invalid-JSON refiner tests.

## Context

- `MainWindow.GenerateHandoffAsync` currently creates a new undisposed `HttpClient` per click when `HandoffRefinerEnabled` is `true`.
- `ContextOriginEstimator.Estimate` floors `instructions` at `min(8_000, contextLoad)` even when `contextLoad < 8_000`, exceeding the documented 45% cap.
- `AntigravityCatalog.UnescapePbtxtString` unescapes `\"` before `\\`, corrupting `\\"` sequences, and `SnapshotBuilder` deduplicates merged Codex/Antigravity IDs with `StringComparer.Ordinal`.
- `HandoffRefinerTests` did not yet directly exercise the timeout and invalid-JSON fallback branches.

## Open questions

None

## Acceptance criteria

- [x] AC1: WHEN `MainWindow.GenerateHandoffAsync` invokes `HttpHandoffRefiner` THE SYSTEM SHALL reuse a single shared `static readonly HttpClient` instance instead of allocating an undisposed `HttpClient` per click. verified(inspect): MainWindow.xaml.cs reuses SharedRefinerHttpClient and compiles cleanly to temp OutDir (0 warnings).
- [x] AC2: WHEN `ContextOriginEstimator.Estimate` runs on a `contextLoad < 8_000` with cached-prefix basis THE SYSTEM SHALL cap `InstructionsTokens` at `45%` of `contextLoad` while maintaining `InstructionsTokens + WorkingContextTokens == contextLoad`. verified(test): ContextOriginTests passed including small-load 45% cap assertion.
- [x] AC3: WHEN `AntigravityCatalog.UnescapePbtxtString` parses escaped backslashes and quotes (e.g., `\\"`) and `SnapshotBuilder` merges mixed-case IDs THE SYSTEM SHALL unescape in a single pass without double-unescaping and deduplicate IDs case-insensitively. verified(test): AntigravityTests verified backslash+quote single-pass unescape; SnapshotBuilder uses OrdinalIgnoreCase.
- [x] AC4: WHEN `HandoffRefinerTests` runs THE SYSTEM SHALL directly exercise both timeout and invalid-JSON fallback branches and `dotnet run --project tests/TokenHud.SelfTest` SHALL pass all checks with zero warnings. verified(test): HandoffRefinerTests covers timeout and invalid-JSON fallback; SelfTest passed 36/36 checks.

## Steps

- [x] Reuse shared `static readonly HttpClient` in `MainWindow.xaml.cs` (AC1) verified: Fixed HttpClient reuse, ContextOriginEstimator 45% cap, AntigravityCatalog unescape, SnapshotBuilder merge, and refiner tests.
- [x] Fix `ContextOriginEstimator` `< 8k` 45% cap and add test in `ContextOriginTests.cs` (AC2) verified: Fixed HttpClient reuse, ContextOriginEstimator 45% cap, AntigravityCatalog unescape, SnapshotBuilder merge, and refiner tests.
- [x] Fix `AntigravityCatalog.UnescapePbtxtString` with single-pass regex and `SnapshotBuilder` case-insensitive merge, plus test in `AntigravityTests.cs` (AC3) verified: Fixed HttpClient reuse, ContextOriginEstimator 45% cap, AntigravityCatalog unescape, SnapshotBuilder merge, and refiner tests.
- [x] Add timeout and invalid-JSON fallback assertions to `HandoffRefinerTests.cs` (AC4) verified: Fixed HttpClient reuse, ContextOriginEstimator 45% cap, AntigravityCatalog unescape, SnapshotBuilder merge, and refiner tests.
- [x] Verify `TokenHud.Core`, `TokenHud.Cli`, `TokenHud.SelfTest` build cleanly and all SelfTest checks pass (AC4) verified: Fixed HttpClient reuse, ContextOriginEstimator 45% cap, AntigravityCatalog unescape, SnapshotBuilder merge, and refiner tests.

## Risks

- Shared `HttpClient` with DNS caching; acceptable for localhost/opt-in manual handoff clicks with per-request `CancellationTokenSource` timeout.

## Out of scope

- Extracting `MainWindow.Handoff.cs` and adding end-to-end `tokenhud-cli` subprocess tests (Loop 12).

## Notes

Aaron approved Option A: "Seed ROADMAP.md and then ADW loop through all suggested improvements using codex." on 2026-12-28.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
- 2026-12-28 17:11 UTC, Gemini (review: pass): All 4 ACs satisfied: shared HttpClient, 45% ContextOrigin cap, single-pass pbtxt unescape, OrdinalIgnoreCase merge, and timeout/invalid-JSON refiner tests. [reviewer: 56df318a-5726-47d4-bb5e-77f6c9f43efb]
