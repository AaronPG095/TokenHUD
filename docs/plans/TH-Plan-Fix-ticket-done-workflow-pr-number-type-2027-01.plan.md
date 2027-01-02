---
title: Plan - Bug: Fix ticket-done workflow pr-number type
ticket: https://app.notion.com/p/TH-Plan-Bug-Fix-ticket-done-workflow-pr-number-type-4490b9c6786f81ed92cbf945b718c508
status: planned
priority: high
state: 
due: 
appetite: S
version: v1.5.0
impact: patch
dependsOn: 
devTicketKey: TH:TH-Plan-Fix-ticket-done-workflow-pr-number-type-2027-01
agent: Codex
---
# Fix ticket-done workflow pr-number type

## Summary

Cast `pr-number` to a string via `format('{0}', ...)` in `.github/workflows/ticket-done.yml` so GitHub Actions does not reject `pull_request_target` runs with `startup_failure` when calling `reusable-ticket-done.yml`.

## Context

- `.github/workflows/ticket-done.yml:25` passes `pr-number: ${{ inputs.pr || github.event.pull_request.number }}`.
- `AaronPG095/AI-Dev-Workflow/.github/workflows/reusable-ticket-done.yml` declares `inputs.pr-number` as `type: string`.
- Runs `52344903453` (PR #34), `52345569768` (PR #35), and `53298598132` (PR #36) all completed with `startup_failure` on `pull_request_target`.

## Open questions

None

## Acceptance criteria

- [ ] AC1: `.github/workflows/ticket-done.yml` passes `pr-number` as a string using `format('{0}', inputs.pr || github.event.pull_request.number)`.
- [ ] AC2: Workflow YAML syntax is valid and `plan-check` passes on the PR.

## Steps

- [ ] Update `pr-number` expression in `.github/workflows/ticket-done.yml` (AC1)
- [ ] Validate YAML syntax cleanly (AC2)

## Risks

- If `startup_failure` has a second cause (e.g., repository secrets or permissions), it will show up on the merge run of this PR and can be reported accurately rather than assumed fixed.

## Out of scope

- Changes to `AaronPG095/AI-Dev-Workflow` or other workflow files.

## Notes

- Part of `v1.5.0` Phase 1 (CI & Workflow Housekeeping).

## Progress log

<!-- One line per session/review, added with `ticket.mjs log` or `ticket.mjs review` -->
