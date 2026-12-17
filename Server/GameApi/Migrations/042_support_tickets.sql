CREATE TABLE support_tickets (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    user_id uuid NOT NULL REFERENCES users(id),
    category text NOT NULL,
    subject text NOT NULL CHECK(length(subject) BETWEEN 1 AND 100),
    state text NOT NULL DEFAULT 'Open' CHECK(state IN ('Open','Working','Answered','Closed')),
    assigned_to uuid REFERENCES admin_users(id),
    match_id text REFERENCES matches(id),
    message_id bigint REFERENCES operation_messages(id),
    previous_id bigint REFERENCES support_tickets(id),
    device text NOT NULL,
    revision integer NOT NULL DEFAULT 1,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    request_key uuid NOT NULL,
    UNIQUE(user_id,request_key)
);
CREATE INDEX support_list ON support_tickets(user_id,updated_at DESC);
CREATE INDEX support_queue ON support_tickets(state,updated_at DESC);

CREATE TABLE support_replies (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ticket_id bigint NOT NULL REFERENCES support_tickets(id),
    admin_id uuid REFERENCES admin_users(id),
    body text NOT NULL CHECK(length(body) BETWEEN 1 AND 2000),
    created_at timestamptz NOT NULL DEFAULT now(),
    read_at timestamptz,
    request_key uuid NOT NULL,
    UNIQUE(ticket_id,request_key)
);
CREATE INDEX ticket_thread ON support_replies(ticket_id,id);
CREATE TABLE support_notes (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ticket_id bigint NOT NULL REFERENCES support_tickets(id),
    admin_id uuid NOT NULL REFERENCES admin_users(id),
    body text NOT NULL CHECK(length(body) BETWEEN 1 AND 2000),
    created_at timestamptz NOT NULL DEFAULT now()
);
ALTER TABLE operation_messages ADD COLUMN ticket_id bigint REFERENCES support_tickets(id);
ALTER TABLE operation_messages ADD COLUMN reply_id bigint UNIQUE REFERENCES support_replies(id);
