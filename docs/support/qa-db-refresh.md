# Refreshing the QA baseline db

**Reset QA data** (`reset-qa.yaml`) replaces QA's `throughline` database with a copy of
`throughline_baseline`. A refresh makes the baseline a copy of `throughline` as it is now, so later
resets return QA to that state.

## When to refresh

- when a new baseline that includes the current qa db data is desired
- after a schema change merged to main has been deployed to QA

**Note:** Everything in `throughline` goes into the baseline, including anything left over from testing a
branch. Don't take a baseline while QA has schema changes from a branch that
isn't merged, or contains data that shouldn't impact future testing efforts.

## Steps

1. Ensure that all pipelines that modify the QA db server are not running

2. Start the QA database server if it's stopped (a Logic App stops it every night).

3. **Stop the QA app:** either in the azure portal or via cli

4. **Connect in DataGrip** to `psql-throughline-perf.postgres.database.azure.com`, database
   **`postgres`** (not `throughline`), as `throughlinetestadmin`. Turn on auto-commit:
   `CREATE DATABASE` and `DROP DATABASE` can't run inside a transaction.

5. **Run each statement on its own:**

   ```sql
   -- Must return no rows. Close any session it lists, such as Bruno or another DataGrip tab.
   SELECT pid, usename, application_name FROM pg_stat_activity WHERE datname = 'throughline';
   
   -- Copies under a new name first, so the old baseline stays until the copy has worked.
   CREATE DATABASE throughline_baseline_new TEMPLATE throughline;
   
   DROP DATABASE throughline_baseline;
   
   ALTER DATABASE throughline_baseline_new RENAME TO throughline_baseline;
   
   -- Nothing can connect to the baseline, so it can't change and is always free to copy.
   ALTER DATABASE throughline_baseline ALLOW_CONNECTIONS false;
   ```

   If `DROP DATABASE` fails with "cannot drop a template database", run
   `ALTER DATABASE throughline_baseline IS_TEMPLATE false;` and then the `DROP` again.

6. **Start the QA app:** either via the portal or cli, and wait until its `/health` answers 200.

If a step fails, start the QA app again before you leave it. If the copy failed, the old baseline
is still there, and **Reset QA data** still works.
