--liquibase formatted sql

--changeset jamesmckeon:grant-throughline-api-inventory-perms
GRANT USAGE ON SCHEMA inventory TO throughline_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA inventory TO throughline_api;
REVOKE ALL ON inventory.databasechangelog, inventory.databasechangeloglock FROM throughline_api;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA inventory TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA inventory
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA inventory
    GRANT USAGE, SELECT ON SEQUENCES TO throughline_api;
