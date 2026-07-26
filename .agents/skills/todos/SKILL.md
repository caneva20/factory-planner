---
name: todos
description: Use when the user asks what todos exist, wants a backlog issue summarized or reviewed, or asks to complete tracked work in GitHub Issues.
---

# Todos

GitHub Issues labeled `todo` are the only backlog source.

## Priority Labels

- `P0`: Production is broken. Reserved for immediate incident-level work.
- `P1`: Production is materially affected. Major impact requiring prompt attention.
- `P2`: Normal work ready to be prioritized and executed.
- `P3`: Planned work accepted for future execution but not currently prioritized.
- `P4`: Backlog work with no current commitment or schedule.

Every todo must have `todo` and exactly one priority label. Other repository labels are allowed.

## Preflight

1. Run `gh auth status`.
2. Run `gh repo view --json nameWithOwner,url`.
3. Stop with an actionable message if either command fails; never fall back to a local file.

## List Todos

1. Query open items with `gh issue list --state open --label todo --limit 100 --json number,title,labels,url,updatedAt`.
2. Sort by canonical priority (`P0` first through `P4` last), then issue number.
3. Present a numbered list containing issue number, priority, title, and URL.
4. Call out any issue with no priority or multiple priority labels as invalid backlog data.

Include closed issues only when the user asks for history or completed work.

## Review A Todo

1. Prefer an issue number or URL.
2. For a text description, search with `gh issue list --state all --label todo --search "<terms> in:title,body" --limit 100`.
3. If more than one plausible issue matches, show them and ask the user to choose.
4. Read the selected issue with `gh issue view <number> --json number,title,body,state,labels,comments,url`.
5. Summarize its objective, priority, state, acceptance criteria, and relevant discussion without inventing progress.

## Complete A Todo

1. Identify one open todo issue confidently.
2. Confirm implementation evidence from the current work or ask the user for it. Intent alone is not evidence.
3. Post a concise evidence comment with `gh issue comment <number> --body "<completion evidence>"`.
4. Close it with `gh issue close <number> --reason completed`.
5. Re-read the issue and report its number, title, closed state, and URL.

Do not remove labels on closure; they preserve backlog history.

## Safety

- Never close an ambiguous issue.
- Never claim completion without evidence and a successful close command.
- Never close an issue as `not planned` when the work was completed.
- Never edit a local todo file or create a Git commit for an issue operation.

## Response Pattern

1. Show the relevant listing or selected issue first.
2. Ask for selection only when matching is ambiguous.
3. For completion, state the evidence that will be posted.
4. After completion, report the evidence comment and confirmed closed issue URL.
