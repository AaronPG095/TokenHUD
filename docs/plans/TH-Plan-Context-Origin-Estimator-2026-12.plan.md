---
title: Plan - Feature: Context Origin Estimator
ticket: https://app.notion.com/p/TH-Plan-Feature-Context-Origin-Estimator-4440b9c6786f81dda5dfd84cb80a0335
status: shipped
priority: 
state: 
due: 
appetite: S
version: 1.3.0
impact: minor
dependsOn: 
devTicketKey: TH:TH-Plan-Context-Origin-Estimator-2026-12
agent: Codex
branch: codex/context-origin-estimate
worktree: TokenHUD
reviewedBy: Gemini
reviewVerdict: pass
reviewSession: 126bd42f-5eaa-48fe-adb0-0b2989c6b3a7
reviewProvenance: session-id
baseBranch: main
reviewFingerprint: e336adb88c5944fc6c5e396783a81d057a28981e9b4f0018d08389d69e4a0774
pr: https://github.com/AaronPG095/TokenHUD/pull/31
---
# Context Origin Estimator

## Summary

Add a broad, clearly labelled `Instructions` vs `Working Context` estimator (`ContextOriginEstimator` in `src/TokenHud.Core/`) that uses only numeric token history and optional workspace instruction metadata (never displaying prompt text or rule names), and surface the estimate cleanly in Expanded View's `OriginStatusLabel` with anonymized unit tests.

## Context

- `DESIGN.md` and `PRODUCT.md` call for a broad, clearly labelled estimated split between instruction-like input (rules/system instructions) and working context without exposing individual rule names or message content.
- `MainWindow.xaml.cs` currently sets `OriginStatusLabel.Text` to `"Experimental <Provider> adapter · Context origin unavailable"`.
- `v1.3.0` is now the active milestone in `docs/ROADMAP.md`.

## Open questions

None

## Acceptance criteria

- [x] AC1: WHEN `ContextOriginEstimator.Estimate` is called with a `ChatUsage` or `IReadOnlyList<UsageSnapshot>` and optional `cachedInstructionBaselineTokens` THE SYSTEM SHALL return a clearly labelled estimated `ContextOriginEstimate` (`InstructionsTokens`, `WorkingContextTokens`, `InstructionsPercent`, `WorkingPercent`, `Basis`, `IsEstimated: true`) whose components sum exactly to `ContextLoad`. verified(test): ContextOriginTests.EstimatesInstructionsAndWorkingContextAsync verified IsEstimated, sum invariant, baseline, and clamping.
- [x] AC2: WHEN `ContextLoad` is unavailable or `<= 0` THE SYSTEM SHALL return `null` (never fabricate percentages or display misleading numbers). verified(test): ContextOriginTests.ReturnsNullWhenContextUnavailableOrZeroAsync passed.
- [x] AC3: WHEN `MainWindow` renders Expanded View for a tracked chat with measured context THE SYSTEM SHALL display the broad estimated split in `OriginStatusLabel` (clearly prefixed `Est.`) with zero prompt or rule names exposed. verified(inspect): MainWindow.xaml.cs displays Est. instructions/working split in OriginStatusLabel with no prompt or rule names.
- [x] AC4: WHEN `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` run THE SYSTEM SHALL build with zero warnings (`TreatWarningsAsErrors=true`) and pass all existing and anonymized `ContextOriginTests.cs` checks. verified(cmd): dotnet build TokenHud.slnx exited 0 (0 warnings); SelfTest passed 36/36 checks.

## Steps

- [x] Implement `ContextOriginEstimate` and `ContextOriginEstimator` in `src/TokenHud.Core/ContextOriginEstimator.cs` (AC1, AC2) verified: Implemented ContextOriginEstimator, OriginStatusLabel display, and ContextOriginTests; 0 warnings and 36/36 passed.
- [x] Surface the broad estimated split in `MainWindow.xaml.cs` `OriginStatusLabel` (AC3) verified: Implemented ContextOriginEstimator, OriginStatusLabel display, and ContextOriginTests; 0 warnings and 36/36 passed.
- [x] Add anonymized tests in `tests/TokenHud.SelfTest/ContextOriginTests.cs` and register them in `Program.cs` (AC1, AC2, AC4) verified: Implemented ContextOriginEstimator, OriginStatusLabel display, and ContextOriginTests; 0 warnings and 36/36 passed.
- [x] Verify `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` pass (AC4) verified: Implemented ContextOriginEstimator, OriginStatusLabel display, and ContextOriginTests; 0 warnings and 36/36 passed.

## Risks

- Presenting an estimate as exact fact; mitigated by always returning `IsEstimated = true` and prefixing UI labels with `"Est."`.

## Out of scope

- Code signing hook, third-party license audit, and cross-platform provider contract docs (Loop 9 / final `v1.3.0` PR).

## Notes

Aaron requested `/adw-loop Through the remaining milestones 1.2 and 1.3. codex` on 2026-12-28.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
- 2026-12-28 12:11 UTC, Gemini (review: pass): All 4 checks pass: ContextOriginEstimator IsEstimated/sum invariant, null guard on <=0, Est. label in OriginStatusLabel, and 36/36 SelfTest checks. [reviewer: 126bd42f-5eaa-48fe-adb0-0b2989c6b3a7]
