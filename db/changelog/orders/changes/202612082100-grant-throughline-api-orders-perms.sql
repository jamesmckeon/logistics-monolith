--liquibase formatted sql

--changeset jamesmckeon:grant-throughline-api-orders-perms
GRANT USAGE ON SCHEMA orders TO throughline_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA orders TO throughline_api;
REVOKE ALL ON orders.databasechangelog, orders.databasechangeloglock FROM throughline_api;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA orders TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA orders
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA orders
    GRANT USAGE, SELECT ON SEQUENCES TO throughline_api;
