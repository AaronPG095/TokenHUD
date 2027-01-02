# TH Product & Release Roadmap

## Current Status

- **Latest shipped:** v1.4.0 (Stabilization & Hardening).
- **Active milestone:** v1.5.0 (Multi-Client Parity & Eval Harness).

## Active Milestone

### v1.5.0 — Multi-Client Parity & Eval Harness
- **Status:** In Progress
- **Goal:** *(Locked behind `v1.4.0` `GREEN` re-audit gate)* Add live Claude Code & Cursor discovery parity, golden handoff evals, and UI settings controls for opt-in `HandoffRefiner`.
- **Depends on:** v1.4.0
- **Done when:** Multi-client discovery parity and golden handoff evals pass in CI.
#### Phase 1: CI & Workflow Housekeeping (`P1`)
#### Phase 2: Multi-Client Handoff & Discovery Parity (`P2`)
- Planned: Wire `HandoffAutoDetector` and `ClaudeCodeTranscriptReader` into `MainWindow.Handoff.cs` and add metadata-only Claude Code live discovery
- Planned: Add Cursor handoff parity or document explicit ADR 0002 import-only capability boundary
#### Phase 3: Settings UI & Golden Handoff Evals (`P2`)
- Planned: Add Settings UI controls for opt-in `HandoffRefiner` (Enabled, Endpoint, Model) with http(s) validation
- Planned: Add golden cross-provider handoff eval suite and address PR #35 CLI test notes
- [x] Seed v1.5 and v2.0 Roadmap — `docs/plans/TH-Plan-Seed-v1-5-and-v2-0-Roadmap-2027-01.plan.md`
- [x] Fix ticket-done workflow pr-number type — `docs/plans/TH-Plan-Fix-ticket-done-workflow-pr-number-type-2027-01.plan.md`

## Upcoming Milestones

### v2.0.0 — Autonomous Context Lifecycle & Signed Windows Polish
- **Status:** Planned
- **Goal:** Add Windows-feasible context-lifecycle guardrails (threshold-triggered handoff action), Windows signing/release preflight polish over `Build-TokenHudPackage.ps1`, and keep the native macOS SwiftUI shell explicitly deferred until macOS/Xcode is available.
- **Depends on:** v1.5.0
- **Done when:** Windows threshold-triggered handoff action and signing/release preflight checks pass in CI; macOS SwiftUI shell tracked for a macOS host.
- [ ] Add threshold-triggered context-lifecycle handoff prompt/action in TokenHUD
- [ ] Harden Windows package signing/release preflight checks and docs
- [ ] Native macOS SwiftUI shell over `docs/provider-contracts.md` *(deferred: requires macOS/Xcode host)*

### v2.1.0 — Cross-System Radar & Cost Telemetry Dashboard App *(System Radar, `2027-01-02`)*
- **Status:** Planned
- **Goal:** Deliver a local-first, read-only cross-system radar and cost telemetry dashboard app inside `TokenHUD` uniting `TokenHUD` token accounting (`tokens/PR` 14-day pilot with `ADW`), `ADW` fleet cycle times/WIP/review `pass%`, `Local-LLM-Router-Proxy` `/metrics/summary` (eligible cache hit rate, `$ saved`, zero-cost %, `p50/p95`), `MCP-Audit` redacted scan summaries, and `Context-Gatekeeper-MCP` host-side MCP schema overhead.
- **Depends on:** v2.0.0
- **Done when:** Dashboard renders all 5 local read-only sources without storing message content (ADR 0001), `tokens/PR` attribution is populated for a 14-day `ADW` pilot, and stale/offline source states fail gracefully.
- [ ] Define read-only JSON contract adapters for `ADW`, `Local-LLM-Router-Proxy` `/metrics/summary`, `MCP-Audit`, and `Context-Gatekeeper-MCP`
- [ ] Close the `tokens/PR = 0` attribution gap via a 14-day pilot with `ADW`
- [ ] Build the cross-system radar & cost telemetry view with offline/stale source indicators and zero message-content capture

## Recently Shipped

### v1.4.0 — Stabilization & Hardening
- **Status:** Shipped
- **Goal:** Clear all `P1` and `P2` findings from the `repo-health` audit (`dd03ba6`) so existing capabilities, CI, hooks, and modularization pass a **`GREEN` re-audit gate** before any `v1.5.0+` expansion.
- **Depends on:** v1.3.0
- **Done when:** `adw route`, `ticket-done.yml`, `adw-hook.mjs`, `HttpClient` reuse, `ContextOriginEstimator`, `AntigravityCatalog`, `MainWindow.Handoff.cs` extraction, and end-to-end CLI tests all pass cleanly and a fresh `repo-health` check returns `GREEN`.
#### Phase 1: Tooling & CI Repair (`P1`)
- [x] Fix `ticket.config.json` Codex profile schema, `ticket-done.yml` reusable workflow, and `adw-hook.mjs` universal-mode `handleStop` fallback — `docs/plans/TH-Plan-Stabilize-ADW-Tooling-And-CI-2026-12.plan.md`
#### Phase 2: Core Correctness & Modularization (`P2`)
- [x] Reuse shared `HttpClient` in `MainWindow`, fix `ContextOriginEstimator` `< 8k` 45% cap, fix `AntigravityCatalog` backslash unescape & case-insensitive merge, and add timeout/invalid-JSON refiner tests — `docs/plans/TH-Plan-Core-Correctness-Hardening-2026-12.plan.md`
- [x] Extract Handoff UI handlers into `MainWindow.Handoff.cs` and add end-to-end `tokenhud-cli` subprocess tests — `docs/plans/TH-Plan-Modularize-Handoff-And-Cli-Tests-2026-12.plan.md`

### v1.3.0 — Context Origin & Signed Release
- **Status:** Shipped
- [x] Context Origin Estimator (`#31`) — `docs/plans/TH-Plan-Context-Origin-Estimator-2026-12.plan.md`
- [x] Release Audit, Optional Code-Signing Hook & Provider Contracts (`#32`) — `docs/plans/TH-Plan-Release-Audit-And-Contracts-2026-12.plan.md`

### v1.2.0 — Optional LLM Handoff Refiner & CLI
- **Status:** Shipped
- [x] Optional LLM Handoff Refiner (`#29`) — `docs/plans/TH-Plan-Optional-LLM-Handoff-Refiner-2026-12.plan.md`
- [x] Standalone `TokenHud.Cli` (`#30`) — `docs/plans/TH-Plan-Standalone-TokenHud-Cli-2026-12.plan.md`

### v1.1.0 — Actionable Context & Session Handoff
- **Status:** Shipped
- [x] Cross-client deterministic Session Handoff v0.1 (`#26`) — `docs/plans/TH-Plan-Cross-Client-Session-Handoff-v0-1-2026-12.plan.md`
- [x] Live Antigravity catalog discovery (`#27`) — `docs/plans/TH-Plan-Live-Antigravity-Discovery-2026-12.plan.md`
- [x] Claude Code session handoff reader (`#28`) — `docs/plans/TH-Plan-Claude-Code-Handoff-Reader-2026-12.plan.md`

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

_None currently assigned._

## Standing Principles

- **Local-first & metadata-only passive boundary (ADR 0001):** Passive monitoring never reads, caches, or logs message content; transcript reading is strictly explicit, on-demand, and transient.
- **Capability ladder (ADR 0002):** Every provider adapter reports its support level and fails closed on unsupported actions.
- **Native shells (ADR 0003):** WPF on Windows and SwiftUI on macOS share contracts and schemas, not forced pixel-identical UI.
