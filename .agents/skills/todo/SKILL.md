---
name: todo
description: Use when the user asks to add a todo, capture follow-up work, note an idea for later, or turn feedback into a GitHub backlog issue.
---

# Todo

Treat every requested todo as a draft. GitHub Issues are the only backlog source; never write to a local todo file.

## Labels

Every todo has the `todo` label. Add contextual labels when applicable:

- `engine`: The work relates to the shared game engine.
- `game:<game-id>`: The work relates to a specific game, for example `game:classic`.

Contextual labels are independent. An engine-related todo for a specific game has both labels.

## Workflow

1. Run `gh auth status` and stop with the reported remediation if authentication fails.
2. Run `gh repo view --json nameWithOwner,url` to confirm the target repository.
3. Review the request and search open and closed todo issues for likely duplicates with `gh issue list --state all --label todo --search "<key terms> in:title,body" --limit 100`.
4. State the apparent objective, affected area, and applicable contextual labels.
5. Ask one short question at a time only if a material ambiguity would make the objective or applicable labels unclear. Do not run a full feature-design workflow.
6. Draft one issue using the required format below.
7. Show the complete title, body, and labels. Require explicit user approval before creation.
8. Create it with `gh issue create --title "<title>" --body "<body>" --label todo`, adding `--label engine` and/or `--label "game:<game-id>"` when applicable.
9. Report the issue number and URL returned by `gh`.

## Required Issue Format

```markdown
## Objective

<One concise outcome statement.>

## Context

<Only the context and affected area needed to understand the work.>

## Acceptance Criteria

- [ ] <A short, observable completion condition.>
```

Use a concise outcome-oriented title. Keep the body specific enough for a later implementation pass, but do not prematurely design the solution.

## Duplicate Handling

- Show plausible duplicates before drafting a new issue.
- Ask whether to update or use the existing issue when similarity is meaningful.
- Never create a duplicate automatically.

## Safety

- Never fall back to a local todo file or another local backlog.
- If `todo` or an applicable contextual label is missing, report the configuration error and stop. Label creation belongs to migration or setup.
- Never create an issue before draft approval.
- Never create a Git commit for an issue operation.

## Response Pattern

1. Give the short objective review and ask only necessary clarification questions.
2. Show any duplicate candidate.
3. Show the complete issue draft and ask for approval.
4. After creation, report the issue number, title, labels, and URL.
