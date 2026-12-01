## What and why
<!-- What changes and why. -->
Closes #

## Workflows to run
<!-- Tick each one this PR needs. Run them in this order: the (QA) versions on this branch before merge, the (prod) versions after. -->
- [ ] Deploy DB
- [ ] Deploy API
- [ ] Deploy Web

The simulator deploys automatically on merge to main when its code changes.

### If DB
Follows [docs/conventions.md](https://github.com/jamesmckeon/logistics-monolith/blob/main/docs/conventions.md#schema-changes).
- [ ] Expand-only: the code on prod now keeps working on the new schema
- [ ] Contraction issue, if any: #
- [ ] Risky change: the reversal changeset is written and tested on QA (ADR-0004)

## QA
- [ ] Deployed to QA
- New manual test cases:
- Existing manual test cases to run:
