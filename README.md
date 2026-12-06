# logistics-monolith

[![Validate Merge](https://github.com/jamesmckeon/logistics-monolith/actions/workflows/build-and-test.yaml/badge.svg?branch=main)](https://github.com/jamesmckeon/logistics-monolith/actions/workflows/build-and-test.yaml)

> **🚧 Work in progress.** Throughline is under active development and is built one story
> at a time. Some modules work end to end; others are planned scope only. See
> [Status](#status) for what exists today.

**Throughline** — a .NET 10 modular monolith that models a
high-volume 3PL fulfillment & shipping platform (Ordering, Inventory, Fulfillment,
Shipping, Tracking, Billing).

## Why this exists

A **.NET 10 take on** [kgrzybek/modular-monolith-with-ddd](https://github.com/kgrzybek/modular-monolith-with-ddd),
differing deliberately on three axes:

- **My modeling & coding practices**, not a generic sample.
- **Logistics** — a rich domain that's underrepresented online.
- The **spec → test → code** workflow I drive with Claude, on display.

It also re-answers a stack question the original couldn't: much of the ecosystem it leaned
on has **gone commercial** — MediatR & AutoMapper (Lucky Penny, 2025) and MassTransit (v9,
2026). This repo stays **license-clean** and current on the modern .NET platform instead.

Architecture and tooling decisions are tracked in
[docs/decisions/](docs/decisions/) (product & engineering ADRs).

## Status

Work is driven by [GitHub issues](https://github.com/jamesmckeon/logistics-monolith/issues).
Each issue is a business-level story, built spec → tests → code, and merged by PR once CI
is green.

| Module | State | What exists |
|---|---|---|
| Ordering | ✅ On `main` | Order intake with validation and acknowledgement; safe handling of 940 retransmissions (equivalent resends acknowledged, changed duplicates rejected); owner-scoped OpenTelemetry tracing on the intake path; `OrderConfirmed` published through a transactional outbox (Wolverine) |
| Inventory | ✅ On `main` | FIFO allocation of confirmed orders that honors each client-owner's allocation policy |
| Receiving | 🟡 In progress | Receiving unplanned (no-ASN) deliveries, with inventory and exception outcomes |
| Fulfillment, Shipping, Tracking, Billing | ⬜ Planned | Not started |

**Next up:** receiving exceptions, holds and returns; inbound stock-transfer advice (EDI
943); and quote validity windows.

## Running locally

Needs the .NET 10 SDK and Docker.

**1. Start Postgres and Service Bus**

```bash
docker compose up -d
```

This also starts the Aspire dashboard at <http://localhost:18888>, where the API's traces and
logs show up.

It also starts the Azure Service Bus emulator, with the SQL Server it stores messages in, for the
integration events that go through Service Bus. Its topics and subscriptions are declared in
[service-bus/config.json](service-bus/config.json), because the API never creates them. After
changing that file, restart the emulator:

```bash
docker compose restart servicebus-emulator
```

The emulator keeps no messages across a restart. SQL Server's image is for `amd64` only, so on an
Apple silicon Mac Docker runs it under emulation. The API connects with the emulator's connection
string in `appsettings.Development.json`.

**2. Create the schemas.** Liquibase builds each module's tables, and Wolverine's, from its
changelog in `db/changelog`, using the Liquibase image defined in `db/Dockerfile`. This script
builds the image, creates the empty schemas, then applies each module's changelog:

```bash
db/update-local.sh
```

Run it again after writing or pulling new changesets; it applies only the changesets the database
is missing. `db/update-local.sh update-sql` previews them instead.

**3. Run the API**

```bash
dotnet run --project src/api/Throughline.Api --launch-profile http
```

It listens on <http://localhost:5026>. `/health`, `/alive` and `/openapi/v1.json` answer
without a token.

**4. Get access.** Every other endpoint needs an Entra ID access token and an `owner_id`
header, locally and in Azure alike. The token must hold the role for the endpoint
(`OrderIntakeIntegrator`, `Inventory` or `Receiving`) and `Owner.{id}` for the owner named in
the header. Tokens come from the `throughline-api` app registration's app roles, as described in
[ADR-0003](docs/decisions/ADR-0003-authorization-functional-and-owner-roles.md). Callers are app
registrations (for example `oms-harrow-finch`, which holds `OrderIntakeIntegrator` and `Owner.1`)
and sign in with the client credentials flow. You need a client secret for one of them.

**5. Send requests.** [testing/bruno](testing/bruno) is a [Bruno](https://www.usebruno.com)
collection with a request for every endpoint. Open that folder as a collection, select the
`Local` environment, and set its `serviceAccountClientSecret` secret. Bruno fetches a token from Entra as
that client and sends it, with the `owner_id` header, on every request. Requests that need a role
the client doesn't hold, such as the Inventory and Receiving ones for an OMS client, return 403.

**6. Run the web app.** Needs Node 24. From `src/web`:

```bash
npm install
```

```bash
npm run dev
```

It listens on <http://localhost:5173>. Sign in with an account in the Entra tenant; sign-in goes
through the `throughline-qa-user` app registration, which lists the local address as a redirect URI.
The local API accepts the web app's calls from that address.

### Tests

```bash
dotnet test
```

The integration tests start their own Postgres through Testcontainers, so Docker has to be
running. The integration event tests also start their own Service Bus emulator, with the same
`service-bus/config.json`. `dotnet test --filter "Category=Unit"` runs the unit tests alone.

The web app's tests run from `src/web` with `npm test`.
