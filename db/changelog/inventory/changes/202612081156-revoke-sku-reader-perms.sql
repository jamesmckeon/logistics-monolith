--liquibase formatted sql

--changeset jamesmckeon:revoke-sku-reader-perms
REVOKE SELECT ON inventory.skus FROM sku_reader;
REVOKE USAGE ON SCHEMA inventory FROM sku_reader;