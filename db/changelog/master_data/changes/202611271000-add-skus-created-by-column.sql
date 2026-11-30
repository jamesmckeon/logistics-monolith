--liquibase formatted sql

-- Who added each SKU and when. SKUs added by hand before Throughline added them have neither, so both columns allow
-- null.

--changeset jamesmckeon:add-master-data-skus-created-by-column
ALTER TABLE master_data.skus ADD COLUMN created_by uuid;
