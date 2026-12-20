CREATE TABLE user_series (
    id uuid PRIMARY KEY,
    owner_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    title text NOT NULL,
    published boolean NOT NULL,
    sort_order integer NOT NULL,
    revision integer NOT NULL DEFAULT 1,
    mission_count integer NOT NULL,
    missions jsonb NOT NULL
);
CREATE INDEX user_series_owner_order ON user_series(owner_id,sort_order);
