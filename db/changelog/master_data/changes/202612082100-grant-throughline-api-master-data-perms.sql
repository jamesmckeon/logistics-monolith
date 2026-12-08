--liquibase formatted sql

--changeset jamesmckeon:grant-throughline-api-master-data-perms
GRANT USAGE ON SCHEMA master_data TO throughline_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA master_data TO throughline_api;
REVOKE ALL ON master_data.databasechangelog, master_data.databasechangeloglock FROM throughline_api;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA master_data TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA master_data
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO throughline_api;
ALTER DEFAULT PRIVILEGES FOR ROLE throughline_owner IN SCHEMA master_data
    GRANT USAGE, SELECT ON SEQUENCES TO throughline_api;
