CREATE TABLE operation_messages (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    kind text NOT NULL CHECK(kind IN ('General','Important','Reply')),
    subject text NOT NULL CHECK(length(subject) BETWEEN 1 AND 100),
    body text NOT NULL CHECK(length(body) <= 4000),
    popup boolean NOT NULL,
    sender uuid NOT NULL REFERENCES admin_users(id),
    reason text NOT NULL,
    sent_at timestamptz NOT NULL DEFAULT now(),
    expires_at timestamptz NOT NULL,
    withdrawn_at timestamptz,
    request_key uuid UNIQUE NOT NULL
);
CREATE TABLE operation_message_recipients (
    message_id bigint NOT NULL REFERENCES operation_messages(id),
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    read_at timestamptz,
    popup_at timestamptz,
    PRIMARY KEY(user_id,message_id)
);
CREATE INDEX operation_unread ON operation_message_recipients(user_id,message_id DESC) WHERE read_at IS NULL;
