# Refreshing the QA baseline db

`throughline_baseline` is a copy of QA's `throughline` database that QA can be restored from. A
refresh makes the baseline a copy of `throughline` as it is now, so later restores return QA to that
state. Both are done by hand, in DataGrip.

## When to refresh

- when a new baseline that includes the current qa db data is desired
- after a schema change has been merged to main

**Note:** Everything in `throughline` goes into the baseline, including anything left over from testing a
branch. Don't take a baseline while QA has schema changes from a branch that
isn't merged, or contains data that shouldn't impact future testing efforts.

## Steps

1. Ensure that all pipelines that modify the QA db server are not running

2. Start the QA database server if it's stopped (a Logic App stops it every night).

3. **Stop the QA app:** either in the azure portal or via cli

4. **Connect in DataGrip** to `psql-throughline-perf.postgres.database.azure.com`, database
   **`postgres`** (not `throughline`), as `throughline-qa-admins`, with a token as the password:

   ```bash
   az account get-access-token --resource-type oss-rdbms --query accessToken -o tsv
   ```

   The token expires after about an hour; get a new one if DataGrip's sign-in fails. Turn on
   auto-commit: `CREATE DATABASE` and `DROP DATABASE` can't run inside a transaction.

5. **Run each statement on its own:**

   ```sql
   -- Must return no rows. Close any session it lists, such as Bruno or another DataGrip tab.
   SELECT pid, usename, application_name FROM pg_stat_activity WHERE datname = 'throughline';
   
   -- Copies under a new name first, so the old baseline stays until the copy has worked.
   CREATE DATABASE throughline_baseline_new TEMPLATE throughline;
   
   DROP DATABASE throughline_baseline;
   
   ALTER DATABASE throughline_baseline_new RENAME TO throughline_baseline;
   
   -- A new database belongs to whoever created it; keep both owned by throughline_owner.
   ALTER DATABASE throughline_baseline OWNER TO throughline_owner;
   
   -- Nothing can connect to the baseline, so it can't change and is always free to copy.
   ALTER DATABASE throughline_baseline ALLOW_CONNECTIONS false;
   ```

   If `DROP DATABASE` fails with "cannot drop a template database", run
   `ALTER DATABASE throughline_baseline IS_TEMPLATE false;` and then the `DROP` again.

6. **Start the QA app:** either via the portal or cli, and wait until its `/health` answers 200.

If a step fails, start the QA app again before you leave it. If the copy failed, the old baseline
is still there, and QA can still be restored from it.

## Restoring QA from the baseline

Replaces `throughline` with a copy of `throughline_baseline`, such as to undo a branch's schema
changes on QA. Everything in `throughline` since the baseline was taken is lost.

1. Follow steps 1–4 above: no pipelines running, the database server started, the QA app stopped,
   DataGrip connected to **`postgres`** as `throughline-qa-admins` with auto-commit on.

2. **Run each statement on its own:**

   ```sql
   -- Must return no rows. Close any session it lists, such as Bruno or another DataGrip tab.
   SELECT pid, usename, application_name FROM pg_stat_activity WHERE datname = 'throughline';

   DROP DATABASE throughline;

   CREATE DATABASE throughline TEMPLATE throughline_baseline;

   -- A new database belongs to whoever created it. The migrations sign in as throughline_owner,
   -- which needs to own the database to create schemas in it.
   ALTER DATABASE throughline OWNER TO throughline_owner;
   ```

3. **Start the QA app** and wait until its `/health` answers 200.

If `CREATE DATABASE` fails, `throughline` is gone: run it again once the cause is fixed, before
starting the app.
