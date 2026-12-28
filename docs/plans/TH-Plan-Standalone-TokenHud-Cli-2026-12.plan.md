---
title: Plan - Feature: Standalone TokenHud Cli
ticket: https://app.notion.com/p/TH-Plan-Feature-Standalone-TokenHud-Cli-4440b9c6786f81ca9992e075f16e5518
status: planned
priority: 
state: 
due: 
appetite: M
version: 1.2.0
impact: minor
dependsOn: 
devTicketKey: TH:TH-Plan-Standalone-TokenHud-Cli-2026-12
agent: Codex
---
# Standalone TokenHud Cli

## Summary

Add a lightweight, cross-platform `net10.0` console project (`src/TokenHud.Cli/`) registered in `TokenHud.slnx` that wraps `TokenHud.Core.Handoff` so users can generate lean Markdown State Packets from any Codex, Antigravity, or Claude Code JSONL transcript directly from the terminal (with optional `--refine` via `HttpHandoffRefiner`).

## Context

- `TokenHud.Core.Handoff` already provides `CodexRolloutTranscriptReader`, `AntigravityTranscriptReader`, `ClaudeCodeTranscriptReader`, `DeterministicHandoffGenerator`, and `HttpHandoffRefiner` with zero WPF dependencies.
- `TokenHud.slnx` currently includes `TokenHud.App`, `TokenHud.Core`, and `TokenHud.SelfTest`.
- Adding `TokenHud.Cli` completes the `v1.2.0` milestone in `docs/ROADMAP.md`.

## Open questions

None

## Acceptance criteria

- [ ] AC1: WHEN `dotnet run --project src/TokenHud.Cli -- handoff <path>` runs THE SYSTEM SHALL auto-detect Codex, Antigravity, or Claude Code JSONL logs (or honor `--provider codex|antigravity|claude`), emit the 6-section Markdown State Packet to stdout or `--out <file>`, and honor `--max-tokens <N>`.
- [ ] AC2: WHEN `--refine --endpoint <url> --model <name>` is passed THE SYSTEM SHALL invoke `HttpHandoffRefiner` with fail-closed fallback to the deterministic draft; without `--refine`, zero network calls occur.
- [ ] AC3: WHEN invalid arguments or a missing input file are passed THE SYSTEM SHALL print concise usage/error output to stderr and exit non-zero cleanly without throwing unhandled exceptions.
- [ ] AC4: WHEN `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` run THE SYSTEM SHALL build with zero warnings (`TreatWarningsAsErrors=true`) and pass all existing and CLI auto-detection/integration tests.

## Steps

- [ ] Add `src/TokenHud.Cli/TokenHud.Cli.csproj`, `src/TokenHud.Cli/Program.cs`, and register the project in `TokenHud.slnx` (AC1, AC2, AC3)
- [ ] Add `HandoffAutoDetector` in `src/TokenHud.Core/Handoff/HandoffAutoDetector.cs` (reusable by CLI & future apps) (AC1)
- [ ] Add anonymized tests in `tests/TokenHud.SelfTest/CliHandoffTests.cs` and register them in `Program.cs` (AC1, AC3, AC4)
- [ ] Verify `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` pass (AC4)

## Risks

- Auto-detection misclassifying a log format; mitigated by checking explicit provider markers (`PLANNER_RESPONSE`/`USER_INPUT` for Antigravity, `event_msg`/`response_item`/`session_meta` for Codex, `"type":"user"|"assistant"` with `"message"` for Claude Code) and exposing `--provider` override.

## Out of scope

- Context Origin estimation and code signing (`v1.3.0`).
- Clipboard integration inside the headless CLI (stdout / `--out` only so it stays cross-platform).

## Notes

Aaron requested `/adw-loop Through the remaining milestones 1.2 and 1.3. codex` on 2026-12-28.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
