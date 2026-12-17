-- Approval always references an immutable audience and message. A scheduled job may
-- only move from Pending to Approved, then to Sent or Blocked.
CREATE TABLE message_batches (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    request_key uuid UNIQUE NOT NULL,
    fingerprint text NOT NULL,
    author uuid NOT NULL REFERENCES admin_users(id),
    approved_by uuid REFERENCES admin_users(id),
    audience text NOT NULL CHECK(audience IN ('Members','Guild','All')),
    guild_id uuid REFERENCES guilds(id),
    subject text NOT NULL CHECK(length(subject) BETWEEN 1 AND 100),
    body text NOT NULL CHECK(length(body) BETWEEN 1 AND 4000),
    important boolean NOT NULL,
    reason text NOT NULL CHECK(length(reason) BETWEEN 1 AND 300),
    currency text NOT NULL CHECK(currency IN ('','Coin','Jem')),
    amount integer NOT NULL CHECK(amount>=0 AND ((amount=0)=(currency=''))),
    recipient_count integer NOT NULL CHECK(recipient_count>0),
    created_at timestamptz NOT NULL DEFAULT now(),
    send_at timestamptz NOT NULL,
    expires_at timestamptz NOT NULL CHECK(expires_at>send_at),
    approved_at timestamptz,
    state text NOT NULL DEFAULT 'Pending' CHECK(state IN ('Pending','Approved','Sent','Cancelled','Blocked')),
    message_id bigint UNIQUE REFERENCES operation_messages(id),
    failure text,
    CHECK ((state='Sent')=(message_id IS NOT NULL)),
    CHECK ((audience='Guild')=(guild_id IS NOT NULL))
);
CREATE TABLE message_batch_users (
    batch_id bigint NOT NULL REFERENCES message_batches(id),
    user_id uuid NOT NULL REFERENCES users(id),
    PRIMARY KEY(batch_id,user_id)
);
CREATE INDEX message_batch_due ON message_batches(send_at,id) WHERE state='Approved';
ALTER TABLE operation_message_recipients ADD COLUMN reward_post_id bigint UNIQUE REFERENCES user_post_reward(post_id);
