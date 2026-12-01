---
title: Plan - Feature: Roll Out Proactive Planning Offer
ticket: https://app.notion.com/p/TH-Plan-Feature-Roll-Out-Proactive-Planning-Offer-4290b9c6786f81539367f0816a7f7ed5
status: shipped
priority: 
state: 
due: 
appetite: L
version: 
impact: none
dependsOn: 
devTicketKey: TH:TH-Plan-Roll-Out-Proactive-Planning-Offer-2026-12
agent: Codex
branch: codex/grill-offer-workflow-rollout
worktree: TokenHUD
reviewedBy: Codex
reviewVerdict: pass
reviewSession: 01a23178-0c2e-7131-bfb8-33c3fc72d1d9
baseBranch: main
reviewFingerprint: f286ae6864579de576ca95fd430d04a225502d336a9c4ad42d69364f2dde4820
pr: https://github.com/AaronPG095/TokenHUD/pull/22
---

# Roll Out Proactive Planning Offer

## Summary

Roll out the proactive choice between one-at-a-time grilling, batch questions, or continuing. Retain the repository's existing vendored installation.

## Context

The approved fleet pin is 80854c2b4701c9045ac3fa6bc68194bd927e2597. FluentOverlay PR #54 validated the rollout and merged. The TokenHUD default branch still lacks the offer.

## Open questions

None.

## Acceptance criteria

- [x] AC1: The planning instructions offer the three choices before new-project approval and again for a consequential decision. Both vendored skills and the launcher match the pinned bundle. verified(cmd): Pinned remote sync --check reported no drift, including the launcher, mirrored workflow skills, and new planning instruction.
- [x] AC2: The tracker and repository behavior remain intact. The vendored workflow suite and TokenHUD self-test pass. verified(test): All 105 vendored workflow tests and 19 self-tests passed. Tracker config blob matches main.

## Steps

- [x] Apply the pinned vendored bundle and compare the resulting diff and settings (AC1, AC2).
- [x] Run the configured tests and record verification (AC2).

## Risks

Review the workflow diff against the protected-baseline configuration and keep this rollout separate from product work.

## Out of scope

Product changes, tracker or install-mode changes, and unrelated workflow PRs.

## Notes

Aaron approved the fleet rollout on 2026-11-29 and asked us to continue this wave on 2026-12-01.

> Start with TokenHUD and FluentTimer. TokenHUD has no open workflow PR. FluentTimer already uses Universal mode, so it only needs the planning instructions refreshed and the shared skill verified.

## Progress log
- 2026-12-01 17:01 UTC, Codex (review: pass): Independent review confirmed the pinned bundle, config preservation and test integrity. Full suites passed. Bundle exceeds advisory line budget. [reviewer: 01a23178-0c2e-7131-bfb8-33c3fc72d1d9]
- 2026-12-01 17:01 UTC, Codex (handoff): Done: Pinned sync, workflow and self-tests, and independent review passed.; Next: Publish, validate against the default branch and merge.; Open: none; Tree: 19 dirty file(s)
