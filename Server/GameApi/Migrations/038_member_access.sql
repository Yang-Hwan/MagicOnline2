CREATE TABLE member_access (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    session_id uuid NOT NULL,
    method text NOT NULL CHECK (method IN ('password','guest','google','naver','apple','unknown')),
    automatic boolean NOT NULL,
    started_at timestamptz NOT NULL DEFAULT now(),
    last_seen timestamptz NOT NULL DEFAULT now(),
    device_key text,
    device jsonb
);
CREATE INDEX member_access_recent ON member_access(user_id,id DESC);
CREATE INDEX member_access_session ON member_access(session_id,id DESC);
CREATE INDEX member_access_device ON member_access(user_id,device_key,last_seen DESC);
