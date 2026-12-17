CREATE TABLE push_devices (
    installation uuid PRIMARY KEY,
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    session_id uuid NOT NULL REFERENCES auth_sessions(id) ON DELETE CASCADE,
    binding uuid NOT NULL UNIQUE,
    token text UNIQUE NOT NULL CHECK(length(token) BETWEEN 20 AND 4096),
    consent_at timestamptz NOT NULL DEFAULT now(),
    refreshed_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX push_device_users ON push_devices(user_id);
CREATE INDEX push_device_session ON push_devices(session_id);

-- A different login or revoked consent invalidates all outstanding deliveries.
CREATE TABLE push_outbox (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    binding uuid NOT NULL REFERENCES push_devices(binding) ON DELETE CASCADE,
    message_id bigint NOT NULL REFERENCES operation_messages(id),
    due_at timestamptz NOT NULL DEFAULT now(),
    attempts integer NOT NULL DEFAULT 0,
    finished_at timestamptz,
    result text,
    UNIQUE(binding,message_id)
);
CREATE INDEX push_due ON push_outbox(due_at,id) WHERE finished_at IS NULL;

CREATE FUNCTION queue_message_push() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO push_outbox(binding,message_id)
    SELECT d.binding,NEW.message_id FROM push_devices d WHERE d.user_id=NEW.user_id
    ON CONFLICT DO NOTHING;
    RETURN NEW;
END $$;
CREATE TRIGGER push_after_delivery AFTER INSERT ON operation_message_recipients
    FOR EACH ROW EXECUTE FUNCTION queue_message_push();

CREATE FUNCTION clear_session_push() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM push_devices WHERE session_id=NEW.id;
    RETURN NEW;
END $$;
CREATE TRIGGER push_after_revoke AFTER UPDATE OF revoked ON auth_sessions
    FOR EACH ROW WHEN (NEW.revoked AND NOT OLD.revoked) EXECUTE FUNCTION clear_session_push();
