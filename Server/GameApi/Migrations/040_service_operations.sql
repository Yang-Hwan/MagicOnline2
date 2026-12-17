CREATE TABLE announcements (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    title text NOT NULL CHECK(length(title) BETWEEN 1 AND 100),
    body text NOT NULL CHECK(length(body) BETWEEN 1 AND 4000),
    priority smallint NOT NULL CHECK(priority BETWEEN 0 AND 2),
    pinned boolean NOT NULL,
    login_popup boolean NOT NULL,
    starts_at timestamptz NOT NULL,
    ends_at timestamptz NOT NULL CHECK(ends_at > starts_at),
    status text NOT NULL CHECK(status IN ('Draft','Published','Ended')),
    display_version integer NOT NULL DEFAULT 1,
    revision integer NOT NULL DEFAULT 1,
    author_id uuid REFERENCES admin_users(id),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX announcements_public ON announcements(ends_at,starts_at) WHERE status='Published';

CREATE TABLE announcement_reads (
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    announcement_id bigint NOT NULL REFERENCES announcements(id),
    display_version integer NOT NULL,
    read_at timestamptz NOT NULL DEFAULT now(),
    popup_at timestamptz,
    PRIMARY KEY (user_id,announcement_id,display_version)
);

CREATE TABLE maintenance_windows (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    scope text NOT NULL CHECK(scope IN ('All','NewMatch','Shop')),
    emergency boolean NOT NULL DEFAULT false,
    message text NOT NULL CHECK(length(message) BETWEEN 1 AND 300),
    reason text NOT NULL CHECK(length(reason) BETWEEN 1 AND 300),
    notify_at timestamptz NOT NULL,
    stop_matches_at timestamptz NOT NULL,
    starts_at timestamptz NOT NULL,
    ends_at timestamptz NOT NULL,
    stopped_at timestamptz,
    revision integer NOT NULL DEFAULT 1,
    author_id uuid REFERENCES admin_users(id),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CHECK(notify_at <= stop_matches_at AND stop_matches_at <= starts_at AND starts_at < ends_at)
);
CREATE INDEX maintenance_active ON maintenance_windows(ends_at) WHERE stopped_at IS NULL;

-- A single half-open interval policy shared by public status and admission checks.
CREATE FUNCTION operation_blocked(feature text, at_time timestamptz) RETURNS boolean
LANGUAGE sql STABLE AS $$
    SELECT EXISTS (SELECT 1 FROM maintenance_windows
       WHERE stopped_at IS NULL AND scope IN ('All',feature)
       AND at_time >= CASE WHEN feature='NewMatch' THEN stop_matches_at ELSE starts_at END
       AND at_time < ends_at)
$$;
