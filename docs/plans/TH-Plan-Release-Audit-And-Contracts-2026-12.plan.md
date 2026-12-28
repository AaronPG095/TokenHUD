---
title: Plan - Feature: Release Audit And Contracts
ticket: https://app.notion.com/p/TH-Plan-Feature-Release-Audit-And-Contracts-4440b9c6786f81f3bfd4d26389e6bb4d
status: shipped
priority: 
state: 
due: 
appetite: S
version: 1.3.0
impact: patch
dependsOn: 
devTicketKey: TH:TH-Plan-Release-Audit-And-Contracts-2026-12
agent: Codex
branch: codex/release-audit-contracts
worktree: TokenHUD
reviewedBy: Gemini
reviewVerdict: pass
reviewSession: 9ba666aa-d6d8-44d5-a587-9a82dc67c276
reviewProvenance: session-id
baseBranch: main
reviewFingerprint: 3325382422443bfc37c68c0168e161455c4407237fe0ca9e7da55c4a7f96c6c8
pr: https://github.com/AaronPG095/TokenHUD/pull/32
---
# Release Audit And Contracts

## Summary

Complete the remaining `v1.3.0` release-readiness deliverables: add an optional `signtool` code-signing hook in `scripts/Build-TokenHudPackage.ps1`, document the third-party NuGet license & asset audit in `docs/THIRD-PARTY-LICENSES.md`, and publish the cross-platform provider contract schema in `docs/provider-contracts.md` for future native macOS/SwiftUI parity.

## Context

- `scripts/Build-TokenHudPackage.ps1` builds a self-contained unsigned `TokenHUD-win-x64.zip` package with SHA-256 checksum.
- `PRODUCT.md` requires a third-party dependency & asset-license audit before external release, and `docs/adr/0003-native-platform-shells.md` defines shared provider contracts across native shells.
- This is the final deliverable in `v1.3.0` of `docs/ROADMAP.md`.

## Open questions

None

## Acceptance criteria

- [x] AC1: WHEN `scripts/Build-TokenHudPackage.ps1` runs without signing configuration THE SYSTEM SHALL continue building the unsigned package cleanly; WHEN `-CertThumbprint` (or `TOKENHUD_SIGN_CERT`) is supplied THE SYSTEM SHALL invoke `signtool.exe` on `TokenHUD.exe` before zipping and fail loudly if signing fails or `signtool.exe` is missing. verified(inspect): Build-TokenHudPackage.ps1 signs only when -CertThumbprint or TOKENHUD_SIGN_CERT is supplied and fails loudly if signtool is missing or fails.
- [x] AC2: WHEN `docs/THIRD-PARTY-LICENSES.md` is inspected THE SYSTEM SHALL list every direct NuGet package across `src/` (`Microsoft.Data.Sqlite.Core`, `SQLitePCLRaw.provider.winsqlite3`, `CommunityToolkit.WinUI.Notifications`) and repository assets (`Assets/TokenHUD.ico`) with exact versions and licenses. verified(inspect): docs/THIRD-PARTY-LICENSES.md lists all 3 direct NuGet packages with exact csproj versions and licenses plus repo assets.
- [x] AC3: WHEN `docs/provider-contracts.md` is inspected THE SYSTEM SHALL document the provider-neutral `ThreadRecord`, `UsageSnapshot`, `ISessionTranscriptReader`, `IHandoffGenerator`, `IHandoffRefiner`, and `ContextOriginEstimate` contracts plus ADR 0001/0002 boundaries. verified(inspect): docs/provider-contracts.md documents telemetry/handoff contracts, ADR 0001/0002 boundaries, and provider matrix.
- [x] AC4: WHEN PowerShell syntax check runs on `scripts/Build-TokenHudPackage.ps1` and `dotnet run --project tests/TokenHud.SelfTest` runs THE SYSTEM SHALL both exit 0 cleanly. verified(cmd): PowerShell Parser reported PS_SYNTAX_OK; SelfTest passed 36/36 checks.

## Steps

- [x] Add optional `-CertThumbprint` / `TOKENHUD_SIGN_CERT` and `-TimestampUrl` signing hook to `scripts/Build-TokenHudPackage.ps1` (AC1) verified: Added opt-in signtool hook, THIRD-PARTY-LICENSES.md, and provider-contracts.md; PS_SYNTAX_OK and 36/36 passed.
- [x] Author `docs/THIRD-PARTY-LICENSES.md` covering all direct NuGet packages and assets (AC2) verified: Added opt-in signtool hook, THIRD-PARTY-LICENSES.md, and provider-contracts.md; PS_SYNTAX_OK and 36/36 passed.
- [x] Author `docs/provider-contracts.md` documenting provider-neutral contracts and privacy/capability boundaries (AC3) verified: Added opt-in signtool hook, THIRD-PARTY-LICENSES.md, and provider-contracts.md; PS_SYNTAX_OK and 36/36 passed.
- [x] Verify PowerShell syntax parse of `scripts/Build-TokenHudPackage.ps1` and run `dotnet run --project tests/TokenHud.SelfTest` (AC4) verified: Added opt-in signtool hook, THIRD-PARTY-LICENSES.md, and provider-contracts.md; PS_SYNTAX_OK and 36/36 passed.

## Risks

- Requiring a certificate during local builds would break dev packaging; mitigated by making signing strictly opt-in via `-CertThumbprint` or `TOKENHUD_SIGN_CERT`.

## Out of scope

- Purchasing or committing a code-signing certificate.
- Implementing the native macOS SwiftUI shell (Backlog).

## Notes

Aaron requested `/adw-loop Through the remaining milestones 1.2 and 1.3. codex` on 2026-12-28.

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
- 2026-12-28 12:14 UTC, Gemini (review: pass): All 4 ACs match diff and ground truth: opt-in signtool hook, THIRD-PARTY-LICENSES.md, provider-contracts.md, PS_SYNTAX_OK, and 36/36 SelfTest checks. [reviewer: 9ba666aa-d6d8-44d5-a587-9a82dc67c276]
