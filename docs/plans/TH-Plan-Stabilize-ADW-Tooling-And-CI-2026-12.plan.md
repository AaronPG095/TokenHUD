---
title: Plan - Chore: Stabilize ADW Tooling And CI
ticket: https://app.notion.com/p/TH-Plan-Chore-Stabilize-ADW-Tooling-And-CI-4440b9c6786f8131abdbcba7e040be07
status: shipped
priority: 
state: 
due: 
appetite: S
version: 1.4.0
impact: patch
dependsOn: 
devTicketKey: TH:TH-Plan-Stabilize-ADW-Tooling-And-CI-2026-12
agent: Codex
branch: codex/v1-4-stabilize-tooling-ci
worktree: TokenHUD
reviewedBy: Gemini
reviewVerdict: pass
reviewSession: 00ca17db-cba4-45b7-8511-00a79d71df48
reviewProvenance: session-id
baseBranch: main
reviewFingerprint: 3459c15b7add565de1edf18b9bbe4aae49d9ac851943caecda988806d5a7009a
pr: https://github.com/AaronPG095/TokenHUD/pull/33
---
# Stabilize ADW Tooling And CI

## Summary

Seed the health-gated **`v1.4.0` — Stabilization & Hardening** era in `docs/ROADMAP.md` and resolve all three `P1` tooling/CI findings from the `repo-health` audit: align `scripts/ticket.config.json` `agentic.modelProfiles.codex` with the canonical schema, update `.github/workflows/ticket-done.yml` to call `reusable-ticket-done.yml@main`, and fix `scripts/hooks/adw-hook.mjs` `handleStop` universal-mode fallback.

## Context

- `adw route --client codex --role reviewer` fails because `agentic.modelProfiles.codex.models.planner` is `<missing>` in `scripts/ticket.config.json`.
- `.github/workflows/ticket-done.yml` calls `node scripts/ticket.mjs ci-done` (absent in universal mode), causing `startup_failure` on PRs `#31` & `#32`.
- `scripts/hooks/adw-hook.mjs` `handleStop` falls back to nonexistent `<root>/scripts/ticket.mjs` when running in universal mode.

## Open questions

None

## Acceptance criteria

- [x] AC1: WHEN `adw route --client codex --role reviewer` runs THE SYSTEM SHALL exit 0 resolving `gpt-6.3-astra` with zero profile conflict errors. verified(cmd): adw route --client codex --role reviewer exited 0 resolving gpt-6.3-astra.
- [x] AC2: WHEN `.github/workflows/ticket-done.yml` is inspected THE SYSTEM SHALL call `AaronPG095/AI-Dev-Workflow/.github/workflows/reusable-ticket-done.yml@main` passing `pr-number` and `NOTION_TOKEN` secret. verified(inspect): ticket-done.yml calls AaronPG095/AI-Dev-Workflow/.github/workflows/reusable-ticket-done.yml@main.
- [x] AC3: WHEN `node --check scripts/hooks/adw-hook.mjs` runs THE SYSTEM SHALL pass cleanly, and `handleStop` SHALL invoke global `adw check` when neither local nor sibling `ticket.mjs` exists. verified(cmd): node --check passed; handleStop falls back to global adw check in universal mode.
- [x] AC4: WHEN `adw roadmap lint --strict` and `adw doctor` run THE SYSTEM SHALL both exit 0 with `v1.4.0` seeded as the active stabilization era and `v1.5.0+` gated behind a `GREEN` re-audit. verified(cmd): adw roadmap lint --strict passed (0 warnings) and adw doctor exited 0.

## Steps

- [x] Seed `docs/ROADMAP.md` with `v1.4.0` Stabilization & Hardening (active) and `v1.5.0` / `v2.0.0` (gated) (AC4) verified: Seeded v1.4.0 roadmap and fixed ticket.config.json, ticket-done.yml, and adw-hook.mjs.
- [x] Align `agentic.modelProfiles.codex` in `scripts/ticket.config.json` with canonical ADW schema (AC1) verified: Seeded v1.4.0 roadmap and fixed ticket.config.json, ticket-done.yml, and adw-hook.mjs.
- [x] Update `.github/workflows/ticket-done.yml` to call `reusable-ticket-done.yml@main` (AC2) verified: Seeded v1.4.0 roadmap and fixed ticket.config.json, ticket-done.yml, and adw-hook.mjs.
- [x] Fix universal-mode `handleStop` fallback in `scripts/hooks/adw-hook.mjs` (AC3) verified: Seeded v1.4.0 roadmap and fixed ticket.config.json, ticket-done.yml, and adw-hook.mjs.
- [x] Verify `adw route`, `adw doctor`, `adw roadmap lint --strict`, and `node --check scripts/hooks/adw-hook.mjs` (AC1, AC3, AC4) verified: Seeded v1.4.0 roadmap and fixed ticket.config.json, ticket-done.yml, and adw-hook.mjs.

## Risks

- Changing `ticket-done.yml` uses `pull_request_target`; mitigated by matching `reusable-ticket-done.yml@main` inputs/secrets cleanly without adding shell interpolation.

## Out of scope

- Core C# hardening (Loop 11) and `MainWindow.Handoff.cs` modularization / CLI e2e tests (Loop 12).

## Notes

Aaron approved Option A: "Seed ROADMAP.md and then ADW loop through all suggested improvements using codex." on 2026-12-28.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
- 2026-12-28 17:09 UTC, Gemini (review: pass): All 4 ACs satisfied: canonical Codex modelProfiles, reusable ticket-done.yml, adw-hook.mjs handleStop fallback, and v1.4.0 roadmap lint pass. [reviewer: 00ca17db-cba4-45b7-8511-00a79d71df48]
