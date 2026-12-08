--liquibase formatted sql

--changeset jamesmckeon:grant-throughline-api-platform-perms
GRANT USAGE ON SCHEMA platform TO throughline_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform TO throughline_api;
REVOKE ALL ON platform.databasechangelog, platform.databasechangeloglock FROM throughline_api;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA platform TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA platform
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA platform
    GRANT USAGE, SELECT ON SEQUENCES TO throughline_api;
