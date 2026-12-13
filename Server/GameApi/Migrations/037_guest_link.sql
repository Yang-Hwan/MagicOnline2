ALTER TABLE users ADD COLUMN password_linked_at timestamptz;
CREATE TABLE stage_progress (
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    mission varchar(112) NOT NULL,
    best smallint NOT NULL CHECK (best BETWEEN 0 AND 6),
    spent smallint NOT NULL CHECK (spent BETWEEN 0 AND 6),
    revision integer NOT NULL DEFAULT 1,
    PRIMARY KEY (user_id, mission)
);

