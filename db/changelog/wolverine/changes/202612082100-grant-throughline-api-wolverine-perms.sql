--liquibase formatted sql

--changeset jamesmckeon:grant-throughline-api-wolverine-perms
GRANT USAGE ON SCHEMA wolverine TO throughline_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA wolverine TO throughline_api;
REVOKE ALL ON wolverine.databasechangelog, wolverine.databasechangeloglock FROM throughline_api;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA wolverine TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA wolverine
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA wolverine
    GRANT USAGE, SELECT ON SEQUENCES TO throughline_api;
