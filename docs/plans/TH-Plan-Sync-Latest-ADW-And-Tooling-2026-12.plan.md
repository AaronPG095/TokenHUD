---
title: Plan - Chore: Sync Latest ADW And Tooling
ticket: https://app.notion.com/p/TH-Plan-Chore-Sync-Latest-ADW-And-Tooling-4430b9c6786f81b38a2efb5d4c0c4323
status: shipped
priority: 
state: 
due: 
appetite: S
version: 
impact: patch
dependsOn: 
devTicketKey: TH:TH-Plan-Sync-Latest-ADW-And-Tooling-2026-12
agent: Codex
branch: codex/sync-latest-adw-tooling
worktree: TokenHUD
reviewedBy: Gemini
reviewVerdict: warn
reviewSession: 659b0504-9558-4ad3-8359-967cf39ed9b1
reviewProvenance: session-id
baseBranch: main
reviewFingerprint: 87ce6fe787b8e8a30bd98cadf61a14f59922854d1818ab0b7e063e8301fe652c
pr: https://github.com/AaronPG095/TokenHUD/pull/24
---
# Sync Latest ADW And Tooling

## Summary

Synchronize TokenHUD's managed AI-Dev-Workflow files, GitHub reusable workflows, agent hooks, and `scripts/ticket.config.json` with the latest canonical ADW/tooling setup, removing the committed merge-conflict marker in `AGENTS.md` on `origin/main` and configuring `verify.fast` and `agentic.modelProfiles`.

## Context

- `origin/main:AGENTS.md` contains a committed merge-conflict marker (`>>>>>>> origin/main`).
- `node C:\Users\Aaron\Desktop\CODING\AI-Dev-Workflow\scripts\sync.mjs C:\Users\Aaron\Desktop\CODING\TokenHUD --check` reports drift across `AGENTS.md`, `.github/workflows/plan-check.yml`, `.github/workflows/ticket-done.yml`, and universal-mode managed files.
- `scripts/ticket.config.json` is missing `verify.fast` and `agentic.modelProfiles`.
- `adw refresh` reports `local-llm-router` (`main @ a7d4f4a`) and `context-plane` (`main @ 81597be`) are both available.

## Open questions

None

## Acceptance criteria

- [x] AC1: WHEN canonical universal ADW sync runs THE SYSTEM SHALL update `AGENTS.md`, `CLAUDE.md`, and `.github/workflows/*` with zero merge-conflict markers (`>>>>>>>`) and zero unmanaged drift. verified(inspect): Universal ADW sync ran cleanly, hooks installed, and conflict marker removed from AGENTS.md.
- [x] AC2: WHEN `scripts/ticket.config.json` is inspected THE SYSTEM SHALL include `verify.fast` and `agentic.modelProfiles` matching current Codex profiles while preserving TokenHUD's `TH` prefix and Notion settings. verified(inspect): ticket.config.json includes verify.fast and agentic.modelProfiles.codex while preserving TH/Notion config.
- [x] AC3: WHEN `adw doctor`, `dotnet build TokenHud.slnx`, and `dotnet run --project tests/TokenHud.SelfTest` run THE SYSTEM SHALL all exit 0 with passing invariants and tests. verified(cmd): adw doctor exited 0 with passing invariants; dotnet build and SelfTest passed 19/19 checks.

## Steps

- [x] Run canonical ADW universal sync and `adw hook install --agent-hooks` (AC1) verified: Synced universal ADW bundle, hooks, AGENTS.md, and ticket.config.json
- [x] Use Codex (`gpt-6-luna`) to verify/clean `AGENTS.md`, `CLAUDE.md`, and update `scripts/ticket.config.json` with `verify.fast` and `agentic.modelProfiles` (AC1, AC2) verified: Synced universal ADW bundle, hooks, AGENTS.md, and ticket.config.json
- [x] Run `adw doctor`, `dotnet build TokenHud.slnx`, and `dotnet run --project tests/TokenHud.SelfTest` (AC3) verified: Synced universal ADW bundle, hooks, AGENTS.md, and ticket.config.json

## Risks

- Universal sync could overwrite TokenHUD-specific `scripts/ticket.config.json` values; mitigated by inspecting `git diff scripts/ticket.config.json` before committing.

## Out of scope

- Roadmap authoring (Loop 2) and Session Handoff v0.1 port (Loop 3).

## Notes

Aaron requested tooling sync and `/adw-loop` using Codex on 2026-12-27.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
- 2026-12-27 09:56 UTC, Gemini (review: warn): AGENTS.md conflict marker removed, ticket.config.json updated cleanly, adw-hook.mjs supports session-start and prompt-guard; upstream handleStop fallback for universal mode noted as non-blocking follow-up. [reviewer: 659b0504-9558-4ad3-8359-967cf39ed9b1]
