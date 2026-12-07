--liquibase formatted sql

-- A record of every dead letter discarded through Platform. Discarding deletes the row from
-- wolverine.wolverine_dead_letters, so this keeps a copy of its columns, with the envelope's message as
-- JSON, and who discarded it, when and why. owner_id is the message's ownerId, or null when it has none.

--changeset jamesmckeon:create-platform-dead-letter-discards-table
CREATE TABLE platform.dead_letter_discards (
    dead_letter_id uuid NOT NULL,
    discarded_at timestamp with time zone NOT NULL,
    discarded_by uuid NOT NULL,
    reason character varying(500) NOT NULL,
    owner_id integer,
    message_type character varying NOT NULL,
    exception_type character varying,
    exception_message character varying,
    sent_at timestamp with time zone,
    execution_time timestamp with time zone,
    received_at character varying,
    source character varying,
    message jsonb,
    CONSTRAINT pk_dead_letter_discards PRIMARY KEY (dead_letter_id)
);
