---
title: Plan - Feature: Seed v1.5 and v2.0 Roadmap
ticket: https://app.notion.com/p/TH-Plan-Feature-Seed-v1-5-and-v2-0-Roadmap-4490b9c6786f81e8bc6fc5e97a55e1c0
status: shipped
priority: high
state: 
due: 
appetite: S
version: v1.5.0
impact: minor
dependsOn: 
devTicketKey: TH:TH-Plan-Seed-v1-5-and-v2-0-Roadmap-2027-01
agent: Codex
branch: codex/v1-5-seed-roadmap
worktree: TokenHUD
reviewedBy: Codex
reviewVerdict: pass
reviewSession: codex-astra-seed-roadmap-r2
reviewProvenance: session-id
baseBranch: main
reviewFingerprint: 351a1b062047c3184b135d0bb2085e8e8b85c8754b7be7735f1e7ec4b23e473e
pr: https://github.com/AaronPG095/TokenHUD/pull/36
---
# Seed v1.5 and v2.0 Roadmap

## Summary

Commit the `v1.4.0` auto-promotion in `docs/ROADMAP.md`, seed structured phase checkboxes for `v1.5.0` (Multi-Client Parity & Eval Harness) and Windows-feasible `v2.0.0` (Autonomous Context Lifecycle & Signed Windows Polish), and remove the duplicate macOS SwiftUI backlog line.

## Context

- `docs/ROADMAP.md` currently has uncommitted `adw merge` promotion changes moving `v1.4.0` to Recently Shipped and `v1.5.0` to Active Milestone, with zero phase checkboxes or linked plans.
- `docs/provider-contracts.md` shows Claude Code passive monitoring is status-line only (`VendorStatusLine`) while `MainWindow.Handoff.cs` only dispatches `AntigravityTranscriptReader` and `CodexRolloutTranscriptReader`.
- `HudSettings.cs` persists `HandoffRefinerEnabled`, `HandoffRefinerEndpoint`, and `HandoffRefinerModel`, but there are no UI controls in Settings yet.
- `.github/workflows/ticket-done.yml` still reports `startup_failure` on `pull_request_target` on GitHub Actions.

## Open questions

None

## Acceptance criteria

- [x] AC1: `docs/ROADMAP.md` records `v1.4.0` under Recently Shipped and defines concrete phase checkboxes for `v1.5.0` and `v2.0.0` (with no duplicate macOS SwiftUI backlog bullet). verified: Inspected git diff docs/ROADMAP.md: v1.4.0 under Recently Shipped, v1.5.0 Phases 1-3 and v2.0.0 items added, duplicate macOS backlog line replaced with None currently assigned.
- [x] AC2: `adw roadmap lint --strict` exits 0 with 0 warnings. verified: adw roadmap lint --strict exited 0 (89 lines, 0 warning(s)).

## Steps

- [x] Update `docs/ROADMAP.md` with structured `v1.5.0` and `v2.0.0` phases and remove the duplicate macOS backlog bullet (AC1)
- [x] Verify `adw roadmap lint --strict` passes with 0 warnings (AC2)

## Risks

- Leaving stale or invalid milestone headers breaks `adw roadmap lint --strict` or `adw loop`; mitigated by running `adw roadmap lint --strict` before review.

## Out of scope

- Code changes to `src/`, `tests/`, or `.github/workflows/`.
- macOS SwiftUI implementation (requires macOS/Xcode; explicitly marked deferred in `v2.0.0`).

## Notes

- Aaron approved: "1. then 2. for 1.5 and 2.0. then /adw-era all codex".

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
- 2027-01-02 12:38 UTC, Codex (review: pass): Commit 0375c13 resolves duplicate Seed entry. Planned bullets satisfy active milestone rules, v2.1.0 complies with ADRs 0001-0003, and strict lint passes (98 lines, 0 warnings). [reviewer: codex-astra-seed-roadmap-r2]
