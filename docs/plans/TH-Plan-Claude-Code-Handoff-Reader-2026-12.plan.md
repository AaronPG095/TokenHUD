---
title: Plan - Feature: Claude Code Handoff Reader
ticket: https://app.notion.com/p/TH-Plan-Feature-Claude-Code-Handoff-Reader-4430b9c6786f81ad8d37f1a36e3db25f
status: planned
priority: 
state: 
due: 
appetite: S
version: 1.1.0
impact: minor
dependsOn: 
devTicketKey: TH:TH-Plan-Claude-Code-Handoff-Reader-2026-12
agent: Codex
---
# Claude Code Handoff Reader

## Summary

Add `ClaudeCodeTranscriptReader` implementing `ISessionTranscriptReader` (`ProviderName => "Claude Code"`) so TokenHUD can generate deterministic, zero-token Markdown State Packets from local Claude Code JSONL transcripts on demand while keeping passive telemetry 100% metadata-only.

## Context

- `src/TokenHud.Core/Handoff/` already provides `ISessionTranscriptReader`, `TranscriptSanitizer`, `CodexRolloutTranscriptReader`, `AntigravityTranscriptReader`, and `DeterministicHandoffGenerator`.
- Claude Code stores session transcripts as JSONL with entries containing `type` (`"user"`, `"assistant"`), `cwd`, `gitBranch`, `timestamp`, and `message` (`role`, `model`, `content` blocks including `text`, `thinking`, `tool_use`, and `tool_result`, plus `usage` with `input_tokens`, `cache_read_input_tokens`, `cache_creation_input_tokens`, and `output_tokens`).
- This is the final item in `v1.1.0` Phase 2 of `docs/ROADMAP.md`.

## Open questions

None

## Acceptance criteria

- [ ] AC1: WHEN `ClaudeCodeTranscriptReader.ReadAsync` streams a Claude Code JSONL transcript THE SYSTEM SHALL extract `user`/`assistant` turns (skipping `thinking` blocks and `system`/`summary` entries), `tool_use`/`tool_result` paths and error tails via `TranscriptSanitizer`, `cwd`, `gitBranch`, `model`, and measured token usage (`input_tokens + cache_read_input_tokens + cache_creation_input_tokens + output_tokens`).
- [ ] AC2: WHEN a Claude Code transcript is missing, empty, or contains malformed JSONL lines THE SYSTEM SHALL return warnings without throwing, and passive monitoring files SHALL remain untouched and 100% metadata-only.
- [ ] AC3: WHEN `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` run THE SYSTEM SHALL build with zero warnings (`TreatWarningsAsErrors=true`) and pass all existing and anonymized `ClaudeHandoffTests.cs` checks.

## Steps

- [ ] Implement `src/TokenHud.Core/Handoff/ClaudeCodeTranscriptReader.cs` (AC1, AC2)
- [ ] Add anonymized fixture tests in `tests/TokenHud.SelfTest/ClaudeHandoffTests.cs` and register them in `tests/TokenHud.SelfTest/Program.cs` (AC1, AC2, AC3)
- [ ] Verify `dotnet build TokenHud.slnx` and `dotnet run --project tests/TokenHud.SelfTest` pass (AC3)

## Risks

- Claude Code `content` may be a string or an array of typed blocks, and `tool_result.content` may itself be a string or array; mitigated by supporting both shapes defensively and testing with anonymized fixtures.

## Out of scope

- Live passive Claude Code session discovery catalog (tracked separately outside `v1.1.0`).
- Optional LLM refiner and CLI (`v1.2.0`).

## Notes

Aaron requested `/adw-loop` through all remaining work in `docs/ROADMAP.md` using Codex on 2026-12-27.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
