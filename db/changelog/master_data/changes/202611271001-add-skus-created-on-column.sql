--liquibase formatted sql

--changeset jamesmckeon:add-master-data-skus-created-on-column
ALTER TABLE master_data.skus ADD COLUMN created_on timestamp with time zone;
