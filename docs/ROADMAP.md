# TH Product & Release Roadmap

## Current Status

- **Latest shipped:** v1.2.0 (Optional LLM Handoff Refiner & CLI).
- **Active milestone:** v1.3.0 (Context Origin & Signed Release).

## Active Milestone

### v1.3.0 — Context Origin & Signed Release
- **Status:** In Progress
- **Goal:** Add broad estimated Instructions vs Working Context attribution, code signing, license/asset audit, and cross-platform contract readiness.
- **Depends on:** v1.2.0
- **Done when:** Release artifacts pass signature, privacy, accessibility, and smoke checks.

- [x] Release audit, optional code-signing hook, license inventory & cross-platform provider contracts — `docs/plans/TH-Plan-Release-Audit-And-Contracts-2026-12.plan.md`
- [x] Context Origin Estimator — `docs/plans/TH-Plan-Context-Origin-Estimator-2026-12.plan.md`

## Upcoming Milestones

- None currently scheduled.

## Recently Shipped

### v1.2.0 — Optional LLM Handoff Refiner & CLI
- **Status:** Shipped
- **Goal:** Layer optional local/cheap-model summarization (`IHandoffRefiner` via `local-llm-router`) and a lightweight `TokenHud.Cli` binary over `TokenHud.Core.Handoff` without weakening the passive metadata-only boundary.
- **Depends on:** v1.1.0
- **Done when:** Users can opt in to local/LLM-refined handoffs and generate State Packets from a terminal command.
- [x] Standalone `TokenHud.Cli` headless handoff generator — `docs/plans/TH-Plan-Standalone-TokenHud-Cli-2026-12.plan.md`
- [x] Optional LLM Handoff Refiner — `docs/plans/TH-Plan-Optional-LLM-Handoff-Refiner-2026-12.plan.md`

### v1.1.0 — Actionable Context & Session Handoff
- **Status:** Shipped
- **Goal:** Extend TokenHUD from a passive multi-provider context/quota monitor into an actionable, privacy-safe context-lifecycle companion with deterministic cross-client Session Handoff and polished Fluent Studio controls.
- **Done when:** On-demand Session Handoff v0.1 ships for Codex and Antigravity behind provider-neutral interfaces (`ISessionTranscriptReader`, `IHandoffGenerator`, `IHandoffRefiner`), Expanded View styling issues are resolved, and all SelfTest checks pass with zero warnings.
- **Depends on:** v1.0.0
- **Repositories:** TokenHUD
#### Phase 1: Deterministic Session Handoff & Styling Polish
- [x] Cross-client deterministic Session Handoff v0.1 (`Codex` + `Antigravity` on-demand State Packet, Fluent Studio `PrimaryButton`/`TextBox`/`ScrollBar`/`Label` polish) — `docs/plans/TH-Plan-Cross-Client-Session-Handoff-v0-1-2026-12.plan.md`
#### Phase 2: Native Multi-Provider Discovery & Tree Parity
- [x] Live Antigravity catalog discovery (`brain/*/transcript.jsonl`, `.pbtxt` titles/archived, `.system_generated/subagents/` tree nesting, `input + cache_read + output` math) — `docs/plans/TH-Plan-Live-Antigravity-Discovery-2026-12.plan.md`
- [x] Claude Code session handoff reader (`ISessionTranscriptReader`) — `docs/plans/TH-Plan-Claude-Code-Handoff-Reader-2026-12.plan.md`

### v1.0.0 — Fluent Studio Multi-Provider HUD Foundation
- **Status:** Shipped
- [x] Reliable Token HUD readings (`#11`)
- [x] Fluent Studio Compact HUD (`#13`)
- [x] Expanded Chat Inspector (`#14`)
- [x] Context Budgets and Alerts (`#15`)
- [x] Local Metrics History (`#16`)
- [x] Windows Release Readiness (`#17`)
- [x] Provider Telemetry Foundation (`#18`)
- [x] Claude and Antigravity Status Lines (`#19`)
- [x] Cursor API and Consumer Coverage (`#20`)
- [x] Roll Out Proactive Planning Offer (`#22`)
- [x] Universal Mode V5 Migration (`#23`)
- [x] Sync Latest ADW And Tooling (`#24`)

## Backlog (Unassigned)

- [ ] Fix upstream `adw-hook.mjs` `handleStop` universal-mode fallback when `scripts/ticket.mjs` is absent
- [ ] Add `TokenHud.Cli` command for generating handoff packets headlessly
- [ ] Add native macOS SwiftUI shell once provider-neutral contracts stabilize

## Standing Principles

- **Local-first & metadata-only passive boundary (ADR 0001):** Passive monitoring never reads, caches, or logs message content; transcript reading is strictly explicit, on-demand, and transient.
- **Capability ladder (ADR 0002):** Every provider adapter reports its support level and fails closed on unsupported actions.
- **Native shells (ADR 0003):** WPF on Windows and SwiftUI on macOS share contracts and schemas, not forced pixel-identical UI.
