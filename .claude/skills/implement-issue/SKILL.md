---
name: implement-issue
description: Implement a GitHub issue in reviewed batches. Asks questions until the work is clear, writes an outline of the batches for approval, then for each batch writes a plan listing its types by namespace, waits for approval, and builds only that batch. No code is written before its batch is approved.
argument-hint: "[issue-number]"
arguments: [issue]
disable-model-invocation: true
---

# implement-issue

Implement GitHub issue **#$issue** so that the person running this skill reviews every piece
of the work before it's built: first the outline of the whole issue, then each batch's plan,
then each batch's code. Small plans reviewed early are cheaper to review and catch mistakes
before they're in code.

If the issue number above is missing or isn't a number, ask for it and stop.

## Hard boundaries

These hold for the whole time this skill runs, whatever is asked mid-way:

- **No code before approval.** Until a batch's plan is approved, the only files written are
  this skill's plan files (see "Plan files"). No source, test, changeset, project or config
  file is created or changed, and nothing is built from the plan.
- **Build only the approved batch.** Code the batch plan doesn't list isn't written. If the
  batch turns out to need a type, a change or a file the plan doesn't list, stop, add it to
  the batch plan, and ask for approval of that change before writing it.
- **Approval is explicit.** "Approved", "go ahead" or the like for the plan shown. A reply
  with edits, notes or questions is not approval: revise and ask again.
- **The issue is the agreed scope.** Anything beyond its acceptance criteria is a proposed
  scope change, shown in the outline, never built silently.
- **No commits, pushes or GitHub changes** unless the user asks for that one action. Issues
  the work needs, such as contraction issues, are proposed in the outline and created only
  on approval.

## Plan files

Plan files live in `.claude/plans/$issue/`, which git ignores: they're working documents for
review, not a record. The code and the issue are the record.

- `outline.md`: the whole issue, in batches (step 2).
- `batch-<n>.md`: one batch's plan (step 3).

The user reviews a plan file by editing it or by writing notes in it, on lines starting
`> note:`. On each review, read the file again, act on every edit and note, remove the notes
you've dealt with, and re-show only what changed. Never implement as part of a review round.

When a later plan and an earlier one disagree, the later one wins. When a plan and the code
disagree about how things work today, the code wins: fix the plan.

## 0. Gather

Read, don't ask:

- The issue, its comments, labels, state and parent: `gh issue view $issue --comments` and
  `gh issue view $issue --json body,labels,state,parent,subIssues`. If it's closed, say so and
  ask whether to continue.
- Its `## Contract` and `## Design` sections, and those of its parent and siblings, especially
  any sibling that sends or handles the same integration events.
- The project rules: `.claude/CLAUDE.md`, `docs/conventions.md`, `docs/testing.md`, the ADRs in
  `docs/decisions/`, and the modernization register at `.claude/decisions/MODERNIZATION-REGISTER.md`.
- The code the issue touches, and the closest existing example of each kind of thing it
  needs (a module, an endpoint, a handler, a changeset). Follow those examples.
- Before calling anything missing, check its history (`git log -S`): it may have been removed.

Anything concluded from what you read is an assumption until the user confirms it. Cite its
source (`file:line`, the issue, a doc) where it has one. Never justify a choice with a
scenario the issue, the code or a source doesn't describe.

## 1. Ask

Send one message of questions, then iterate:

```
## #<n> <title>: questions, round 1

Q1 <question> Suggested: <answer>, because <one line, with its source>
```

- Ask only what the issue, the code, the docs and the conventions don't answer. Anything you
  can decide by following them, decide.
- At most 5 questions a round, numbered across rounds, each with a suggested answer, so
  "accept the suggestions" or "Q3: no" is a complete reply.
- Fold each reply in and ask only about what's still open.

Stop asking when what's still unknown wouldn't change any batch. No open question may remain
in an approved outline: research it or ask it.

## 2. Outline

Write `outline.md`, at most about a page:

```
# #<n> <title>: outline

## Batches
1. <what the batch delivers, as something that runs> — checked by <how>
2. …

## Decisions that cross batches
- Outside the issue's own code: <each shared or other-module change, and why it's needed>
- Schema: <each changeset>; contraction issue: <title, or "none" with why>
- Integration events: <sent or handled, and the module on the other side>
- GitHub changes: <issues to create or edit>
- Assumptions: <each, with its source>

## Not doing
- <what's left out that a reader might expect, and why>

## Proposed scope changes   (only if any)
```

- **Each batch is a vertical slice**: it ends with something that runs and can be checked,
  such as one endpoint end to end with its tests. Don't split by layer (all the domain, then
  all the persistence, then all the endpoints): a layer can't be checked until the last batch.
- **Order batches** so each builds on approved, working code.
- **Code outside the issue's own module or project needs a reason** the issue or a rule
  supplies. Prefer a way that uses what exists; say what you considered.
- **A schema expand change names its contraction.** A column made nullable only because
  existing rows lack a value, or a new structure replacing an old one, is an expand step: its
  contraction issue is in the outline, per `docs/conventions.md`.
- **The batches together deliver a working feature** that can be merged. If they can't, such
  as when a sibling issue handles this issue's events, say which issues must merge together.

Ask for approval of the outline. Iterate per "Plan files" until it's approved.

## 3. Batch plan

Before each batch, write `batch-<n>.md`:

```
# #<n> batch <n>: <what it delivers>

## Outline changes
<what changed in the outline since it was last approved, and why; or "None">

## Types
### <Namespace>
- `<TypeName>` (new | changed): <what it does, under 15 words>
- `<TypeName>` (changed, outside the issue's code): <what changes, under 15 words>

## Other changes
- <changesets, project and solution files, host wiring, config, Bruno requests>

## Checked by
- Automated: <test classes, and what the integration tests prove>
- Manual: <requests to send or screens to try, if any>
```

- **Every type the batch creates or changes is listed under its namespace**, test classes
  included. A changed type says what changes.
- **Mark every type outside the issue's own module or project** as outside the issue's code,
  so it stands out.
- **Descriptions stay under 15 words.** Signatures, fields and code don't belong here; the
  conventions settle most of them, and the code review covers the rest.
- Anything that changes the outline, such as a new batch or a dropped decision, goes under
  "Outline changes" and is applied to `outline.md` too.

Ask for approval of the batch plan. Iterate per "Plan files" until it's approved.

## 4. Build the batch

Build exactly what the approved batch plan lists:

1. Write the code and its tests, following `docs/conventions.md` and `docs/testing.md`.
2. Build, and run the unit tests and any integration tests the batch touches. Fix failures.
3. Check the batch against the quick checklists in `docs/conventions.md` and
   `docs/testing.md`. Fix what you can; report what's left.
4. Check for code nothing uses: every member, parameter and contract property has a reader.

Then report, and wait for the user's code review:

- Each place the code differs from the plan, and why. There should be none that weren't
  approved under "Hard boundaries".
- The test results, with counts.
- The files changed, as links.
- Anything not done or not verified.

Act on review comments. When the user is satisfied with the batch, tick it in `outline.md`
and go to step 3 for the next batch.

## 5. Finish

After the last batch:

- Map each acceptance criterion to the batch and the test that cover it. Report any gap.
- List what's left for the user: contraction issues to create, changesets to apply locally
  (`db/update-local.sh`), anything to deploy to QA, and which issues must merge together.
- Update the modernization register if a decision in it was made or changed.
- Nothing is committed or pushed unless the user asked.

## Small issues

When the whole issue fits in one batch, write `outline.md` with one batch and its "Types",
"Other changes" and "Checked by" sections included, and approve them together. Don't make a
small change carry the full process.
