# Handling dead letters

These endpoints require the **ApplicationSupport** role. Anyone without it gets a `403`.

Set the API's address and your access token first:

```bash
# Prod
API=https://ca-throughline-api.salmonground-a74ac866.centralus.azurecontainerapps.io
# QA
API=https://ca-throughline-api-qa.politeglacier-01198e70.centralus.azurecontainerapps.io

TOKEN=<your access token>
```

## When the alert fires

1. List the dead letters. The alert doesn't say whether it was QA or prod, so check both.

   ```bash
   curl -s "$API/platform/dead-letters" -H "Authorization: Bearer $TOKEN"
   ```

   Add `?ownerId=2` for one owner's, or `?exceptionMessage=HFO-UNKNOWN-17` to search the exception
   message.

2. Resolve the cause of as many as you can, using each one's `exceptionMessage`. For example, a
   missing SKU is added to master data.

3. Replay the ones you resolved in one batch (up to 100 IDs):

   ```bash
   curl -s -X POST "$API/platform/dead-letters/replays" \
     -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
     -d '{ "deadLetterIds": ["0193a7c2-…", "0193a7c3-…"] }'
   ```

   A replay that fails again comes back as a dead letter.

## If it can't be resolved

Discard it, with a reason that explains to the customer why the dead letter was removed:

```bash
curl -s -X POST "$API/platform/dead-letters/discards" \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{
    "deadLetterIds": ["0193a7c2-…"],
    "reason": "SKU HFO-UNKNOWN-17 doesn'\''t exist for your account. Resend the order with a valid SKU."
  }'
```

To look up past discards and their reasons:

```bash
curl -s "$API/platform/dead-letters/discards" -H "Authorization: Bearer $TOKEN"
curl -s "$API/platform/dead-letters/discards/0193a7c2-…" -H "Authorization: Bearer $TOKEN"
```
