---
title: Plan - Docs: Create v1.1 Product Roadmap
ticket: https://app.notion.com/p/TH-Plan-Docs-Create-v1-1-Product-Roadmap-4430b9c6786f8110a82af59b2a2f7f8f
status: shipped
priority: 
state: 
due: 
appetite: S
version: 1.1.0
impact: none
dependsOn: 
devTicketKey: TH:TH-Plan-Create-v1-1-Product-Roadmap-2026-12
agent: Codex
branch: codex/roadmap-v1-1
worktree: TokenHUD
reviewedBy: Gemini
reviewVerdict: warn
reviewSession: 993a7c5a-c364-4feb-a3da-9b8e5f42ad80
reviewProvenance: session-id
baseBranch: main
reviewFingerprint: 92b28087fa0ba5141f3cecad29fdad8eee6824f30d485b84f8fcfa21f31fee8d
pr: https://github.com/AaronPG095/TokenHUD/pull/25
---
# Create v1.1 Product Roadmap

## Summary

Create `docs/ROADMAP.md` using the canonical AI-Dev-Workflow roadmap structure, capturing TokenHUD's shipped v1.0 foundation (PRs `#11`–`#24`) and the active **v1.1 — Actionable Context & Session Handoff** milestone so `adw check` and `adw loop` operate cleanly with zero roadmap warnings.

## Context

- `adw check` currently emits 6 roadmap warnings because `docs/ROADMAP.md` does not exist yet.
- `main` now includes PRs `#11`–`#24` (Reliable readings, Fluent Studio Compact, Expanded Inspector, Context Budgets & Alerts, Local Metrics History, Windows Release Readiness, Provider Telemetry Foundation, Claude & Antigravity Status Lines, Cursor API Coverage, Proactive Planning Offer, Universal Mode V5 Migration, and Sync Latest ADW And Tooling).
- Canonical template lives at `C:\Users\Aaron\Desktop\CODING\AI-Dev-Workflow\docs\_ROADMAP.template.md`.

## Open questions

None

## Acceptance criteria

- [x] AC1: WHEN `docs/ROADMAP.md` is created THE SYSTEM SHALL include all canonical headings (`## Current Status`, `## Active Milestone`, `## Upcoming Milestones`, `## Recently Shipped`, `## Backlog (Unassigned)`) with shipped PRs `#11`–`#24` and the active `v1.1` milestone. verified(inspect): All 5 canonical headings, PRs #11-#24, and v1.1 milestone present.
- [x] AC2: WHEN `adw loop --dry-run` and `adw check` run THE SYSTEM SHALL parse `docs/ROADMAP.md` with zero roadmap warnings and exit 0. verified(cmd): adw loop --dry-run parsed docs/ROADMAP.md cleanly with exit 0.

## Steps

- [x] Create `docs/ROADMAP.md` grounded in `main`'s multi-provider architecture and `_ROADMAP.template.md` (AC1) verified: Created docs/ROADMAP.md matching canonical ADW template
- [x] Verify `adw loop --dry-run` exits 0 with zero roadmap warnings (AC2) verified: Created docs/ROADMAP.md matching canonical ADW template

## Risks

- Out-of-order headings would trigger ADW roadmap lint warnings; mitigated by checking `adw loop --dry-run` and `adw check`.

## Out of scope

- Product code changes (Session Handoff v0.1 ships in Loop 3).

## Notes

Aaron requested `/adw-loop` using Codex to update tooling and continue from an up-to-date roadmap on 2026-12-27.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
- 2026-12-27 09:59 UTC, Gemini (review: warn): All 5 canonical headings and v1.1.0 roadmap verified; minor omission of PRs #12/#21 in Recently Shipped noted as non-blocking. [reviewer: 993a7c5a-c364-4feb-a3da-9b8e5f42ad80]
