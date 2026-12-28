---
title: Plan - Refactor: Modularize Handoff And Cli Tests
ticket: https://app.notion.com/p/TH-Plan-Refactor-Modularize-Handoff-And-Cli-Tests-4440b9c6786f81f49974c46396b7cefd
status: planned
priority: 
state: 
due: 
appetite: S
version: 1.4.0
impact: patch
dependsOn: 
devTicketKey: TH:TH-Plan-Modularize-Handoff-And-Cli-Tests-2026-12
agent: Codex
---
# Modularize Handoff And Cli Tests

## Summary

Extract Session Handoff UI handlers and fields from `src/TokenHud.App/MainWindow.xaml.cs` into `src/TokenHud.App/MainWindow.Handoff.cs` (matching `MainWindow.History.cs` and `MainWindow.Providers.cs`), and add end-to-end `tokenhud-cli` subprocess tests in `tests/TokenHud.SelfTest/CliHandoffTests.cs`.

## Context

- `MainWindow.xaml.cs` is `1,812L` (`churn:high`) and already splits History and Providers into partial classes (`MainWindow.History.cs`, `MainWindow.Providers.cs`).
- `CliHandoffTests.cs` currently tests `HandoffAutoDetector` only; adding an end-to-end subprocess check exercises argument parsing, `--out`, Markdown output, and non-zero error exit.

## Open questions

None

## Acceptance criteria

- [ ] AC1: WHEN Handoff UI handlers are moved THE SYSTEM SHALL host them in `src/TokenHud.App/MainWindow.Handoff.cs` (`partial class MainWindow`), reducing `MainWindow.xaml.cs` by ~190 lines with zero behavioral change.
- [ ] AC2: WHEN `CliHandoffTests.RunsTokenHudCliEndToEndAsync` executes `tokenhud-cli` on an anonymized Codex rollout with `--out` and on a missing path THE SYSTEM SHALL produce a valid 6-section Markdown file (`exit 0`) and exit non-zero cleanly on the missing path.
- [ ] AC3: WHEN `TokenHud.Core`, `TokenHud.Cli`, `TokenHud.SelfTest`, and `TokenHud.App` (to temp `OutDir`) build and `TokenHud.SelfTest` runs THE SYSTEM SHALL exit 0 with zero warnings and all checks passing.

## Steps

- [ ] Extract Handoff fields and methods from `MainWindow.xaml.cs` into `src/TokenHud.App/MainWindow.Handoff.cs` (AC1)
- [ ] Add `RunsTokenHudCliEndToEndAsync` to `tests/TokenHud.SelfTest/CliHandoffTests.cs` and register it in `Program.cs` (AC2)
- [ ] Verify builds (including `TokenHud.App` to temp `OutDir`) and run `TokenHud.SelfTest` (AC3)

## Risks

- Missing imports or partial-class visibility during extraction; mitigated by compiling `TokenHud.App` with `TreatWarningsAsErrors=true`.

## Out of scope

- `v1.5.0` multi-client discovery parity & golden handoff evals (next milestone after `GREEN` re-audit gate).

## Notes

Aaron approved Option A: "Seed ROADMAP.md and then ADW loop through all suggested improvements using codex." on 2026-12-28.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
