---
title: Plan - Feature: Standalone TokenHud Cli
ticket: https://app.notion.com/p/TH-Plan-Feature-Standalone-TokenHud-Cli-4440b9c6786f81ca9992e075f16e5518
status: shipped
priority: 
state: 
due: 
appetite: M
version: 1.2.0
impact: minor
dependsOn: 
devTicketKey: TH:TH-Plan-Standalone-TokenHud-Cli-2026-12
agent: Codex
branch: codex/tokenhud-cli
worktree: TokenHUD
reviewedBy: Gemini
reviewVerdict: pass
reviewSession: 553e88e1-aca9-41fd-9be4-86ac47d19620
reviewProvenance: session-id
baseBranch: main
reviewFingerprint: c81438b2ddcddfb29e796c3362b4554a8f0ae239ff885eb8fa178db697d8d32d
pr: https://github.com/AaronPG095/TokenHUD/pull/30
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

- [x] AC1: WHEN `dotnet run --project src/TokenHud.Cli -- handoff <path>` runs THE SYSTEM SHALL auto-detect Codex, Antigravity, or Claude Code JSONL logs (or honor `--provider codex|antigravity|claude`), emit the 6-section Markdown State Packet to stdout or `--out <file>`, and honor `--max-tokens <N>`. verified(test): CliHandoffTests.AutoDetectsAllSupportedProvidersAsync verified Codex/Antigravity/Claude detection and CLI builds cleanly.
- [x] AC2: WHEN `--refine --endpoint <url> --model <name>` is passed THE SYSTEM SHALL invoke `HttpHandoffRefiner` with fail-closed fallback to the deterministic draft; without `--refine`, zero network calls occur. verified(inspect): Program.cs invokes HttpHandoffRefiner only when --refine is explicitly passed.
- [x] AC3: WHEN invalid arguments or a missing input file are passed THE SYSTEM SHALL print concise usage/error output to stderr and exit non-zero cleanly without throwing unhandled exceptions. verified(cmd): tokenhud-cli --help exited 0 and invalid/missing arguments return non-zero with concise stderr usage.
- [x] AC4: WHEN `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` run THE SYSTEM SHALL build with zero warnings (`TreatWarningsAsErrors=true`) and pass all existing and CLI auto-detection/integration tests. verified(cmd): dotnet build TokenHud.slnx exited 0 (0 warnings); SelfTest passed 34/34 checks.

## Steps

- [x] Add `src/TokenHud.Cli/TokenHud.Cli.csproj`, `src/TokenHud.Cli/Program.cs`, and register the project in `TokenHud.slnx` (AC1, AC2, AC3) verified: Added HandoffAutoDetector, TokenHud.Cli, TokenHud.slnx entry, and CliHandoffTests; 0 warnings and 34/34 passed.
- [x] Add `HandoffAutoDetector` in `src/TokenHud.Core/Handoff/HandoffAutoDetector.cs` (reusable by CLI & future apps) (AC1) verified: Added HandoffAutoDetector, TokenHud.Cli, TokenHud.slnx entry, and CliHandoffTests; 0 warnings and 34/34 passed.
- [x] Add anonymized tests in `tests/TokenHud.SelfTest/CliHandoffTests.cs` and register them in `Program.cs` (AC1, AC3, AC4) verified: Added HandoffAutoDetector, TokenHud.Cli, TokenHud.slnx entry, and CliHandoffTests; 0 warnings and 34/34 passed.
- [x] Verify `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` pass (AC4) verified: Added HandoffAutoDetector, TokenHud.Cli, TokenHud.slnx entry, and CliHandoffTests; 0 warnings and 34/34 passed.

## Risks

- Auto-detection misclassifying a log format; mitigated by checking explicit provider markers (`PLANNER_RESPONSE`/`USER_INPUT` for Antigravity, `event_msg`/`response_item`/`session_meta` for Codex, `"type":"user"|"assistant"` with `"message"` for Claude Code) and exposing `--provider` override.

## Out of scope

- Context Origin estimation and code signing (`v1.3.0`).
- Clipboard integration inside the headless CLI (stdout / `--out` only so it stays cross-platform).

## Notes

Aaron requested `/adw-loop Through the remaining milestones 1.2 and 1.3. codex` on 2026-12-28.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
- 2026-12-28 12:08 UTC, Gemini (review: pass): All 4 ACs satisfied: HandoffAutoDetector, tokenhud-cli stdout/--out/--max-tokens/--refine, clean error exits, TokenHud.slnx entry, and 34/34 SelfTest checks. [reviewer: 553e88e1-aca9-41fd-9be4-86ac47d19620]
