---
name: todo-migrate
description: Use when a file-backed TODO.md backlog must be migrated into GitHub Issues, resumed after an interrupted import, verified, or retired safely.
---

# Todo Migrate

Move legacy backlog history to GitHub Issues without losing state or provenance.

## Priority Labels

- `P0`: Production is broken. Reserved for immediate incident-level work.
- `P1`: Production is materially affected. Major impact requiring prompt attention.
- `P2`: Normal work ready to be prioritized and executed.
- `P3`: Planned work accepted for future execution but not currently prioritized.
- `P4`: Backlog work with no current commitment or schedule.

Old priorities are not authoritative. Infer completed priorities from content; confirm active priorities with the user.

## Preflight And Labels

1. Run `gh auth status`.
2. Run `gh repo view --json nameWithOwner,url`.
3. Read `TODO.md`; confirm 12 active and 39 completed entries.
4. Run `gh label list --limit 100`. Create only missing labels with `gh label create <name> --color <color> --description "<description>"`:

| Name | Color | Description |
|---|---|---|
| `todo` | `0E8A16` | Tracked backlog work |
| `P0` | `B60205` | Production is broken; immediate incident work |
| `P1` | `D93F0B` | Production is materially affected |
| `P2` | `FBCA04` | Normal work |
| `P3` | `0E8A16` | Planned future work |
| `P4` | `C5DEF5` | Backlog with no current commitment |

Stop on authentication, repository, parsing, or label failures. Do not modify `TODO.md`.

## Provenance And Idempotency

Every migrated issue body ends with a deterministic marker:

```html
<!-- housing-game-todo-legacy:T### -->
```

Fetch bodies with `gh issue list --state all --label todo --limit 200 --json number,body,state,labels,url`. Reuse one exact marker match; stop on multiple matches; create only when none exists.

## Active Item Workflow

For each active item, in source order:

1. Summarize the apparent objective and affected area.
2. Ask one focused question at a time only until the objective is clear.
3. Confirm one canonical priority.
4. Draft a title and body with `Objective`, `Context`, unchecked `Acceptance Criteria`, `Legacy ID`, `Created`, and the marker.
5. Show the full draft and labels; require explicit approval.
6. Create the issue with `todo` and the priority, then report its number and URL. If refinement proves the item obsolete, require approval before closing it as `not planned`.

Do not invoke a full feature-design workflow.

## Completed Item Workflow

For each completed item, in source order:

1. Infer priority from impact and history; default to `P2` when no other level is evidenced.
2. Preserve the outcome as `Objective`.
3. Record `Legacy ID`, `Created`, `Completed`, the inferred-priority note, a checked acceptance criterion, and the marker.
4. Create with `todo` and one priority, then run `gh issue close <number> --reason completed`.

Completed history does not require individual user questions or draft approval.

## Verification And Source Removal

Before deleting `TODO.md`, query all migrated issues and verify:

- There are 51 unique legacy markers.
- All 12 source-active markers have their individually approved final state.
- All 39 source-completed markers identify issues closed as `completed`.
- Every migrated issue has `todo` and exactly one `P0` through `P4` label; other repository labels are allowed.
- Every migrated issue contains the required provenance dates.
- No legacy ID maps to multiple issues.

On any failure, report the mismatch and keep `TODO.md`. On success, show the results and require approval before deletion.

After deletion, run `git diff --check` and `git status --short`. Never commit unless the user explicitly requests it.
