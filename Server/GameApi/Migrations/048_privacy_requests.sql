CREATE TABLE privacy_requests (
    id uuid PRIMARY KEY,
    created_at timestamptz NOT NULL DEFAULT now(),
    kind text NOT NULL,
    nickname text NOT NULL,
    email text NOT NULL,
    method text NOT NULL,
    working boolean NOT NULL DEFAULT false
);
CREATE INDEX privacy_requests_created ON privacy_requests(created_at);
