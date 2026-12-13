-- Existing login IDs, password hashes, user IDs and ownership all stay in place.
ALTER TABLE users ADD COLUMN signup_method text NOT NULL DEFAULT 'password'
    CHECK (signup_method IN ('password','guest','google','naver','apple'));

-- One player may link multiple providers. Guest subjects are SHA-256 digests only.
CREATE TABLE account_identities (
    provider text NOT NULL CHECK (provider IN ('guest','google','naver','apple')),
    subject text NOT NULL CHECK (length(subject) BETWEEN 1 AND 512),
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    linked_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY(provider,subject),
    UNIQUE(user_id,provider)
);
