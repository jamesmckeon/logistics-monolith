--liquibase formatted sql

--changeset jamesmckeon:grant-throughline-api-receiving-perms
GRANT USAGE ON SCHEMA receiving TO throughline_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA receiving TO throughline_api;
REVOKE ALL ON receiving.databasechangelog, receiving.databasechangeloglock FROM throughline_api;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA receiving TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA receiving
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA receiving
    GRANT USAGE, SELECT ON SEQUENCES TO throughline_api;
