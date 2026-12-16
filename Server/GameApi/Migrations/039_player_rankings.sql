-- Policies are append-only. The first version applies only to new registrations.
CREATE TABLE ranking_policies (
    version integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    starts_at timestamptz NOT NULL,
    rules jsonb NOT NULL,
    changed_by uuid REFERENCES admin_users(id),
    changed_at timestamptz NOT NULL DEFAULT clock_timestamp()
);
INSERT INTO ranking_policies(starts_at,rules) VALUES(date_trunc('milliseconds',clock_timestamp()), '{
    "Tiers":[{"Win":10,"Draw":2,"Lose":-3},{"Win":15,"Draw":3,"Lose":-5},
             {"Win":20,"Draw":4,"Lose":-8},{"Win":30,"Draw":5,"Lose":-12},{"Win":50,"Draw":8,"Lose":-20}],
    "Bonuses":[{"Wins":2,"Points":2},{"Wins":3,"Points":5},{"Wins":5,"Points":10},{"Wins":10,"Points":20}],
    "DailyLimit":3,"ExcludedUsers":[]
}');
ALTER TABLE matches ADD COLUMN ranking_version integer REFERENCES ranking_policies(version),
    ADD COLUMN ranking_tier integer CHECK (ranking_tier BETWEEN 0 AND 4),
    ADD COLUMN ranking_note text;

CREATE TABLE ranking_match_events (
    match_id text PRIMARY KEY REFERENCES matches(id),
    user_a uuid NOT NULL REFERENCES users(id), user_b uuid NOT NULL REFERENCES users(id),
    ball integer NOT NULL CHECK (ball IN (3,4)),
    tier integer CHECK(tier BETWEEN 0 AND 4),
    version integer REFERENCES ranking_policies(version),
    settled_at timestamptz NOT NULL,
    result_a text NOT NULL, result_b text NOT NULL, reason text NOT NULL,
    exclusion text, note text,
    CHECK (user_a <> user_b),
    CHECK (exclusion IS NOT NULL OR (version IS NOT NULL AND tier IS NOT NULL))
);
CREATE INDEX ranking_pair_day ON ranking_match_events
    (least(user_a,user_b),greatest(user_a,user_b),settled_at) WHERE exclusion IS NULL;
CREATE INDEX ranking_audit_time ON ranking_match_events(settled_at DESC,match_id);
CREATE INDEX ranking_audit_a ON ranking_match_events(user_a,settled_at DESC);
CREATE INDEX ranking_audit_b ON ranking_match_events(user_b,settled_at DESC);

CREATE TABLE ranking_totals (
    period text NOT NULL CHECK(period IN ('weekly','monthly','alltime')),
    starts_at timestamptz NOT NULL,
    ball integer NOT NULL CHECK(ball IN (0,3,4)),
    user_id uuid NOT NULL REFERENCES users(id),
    rp bigint NOT NULL CHECK(rp >= 0),
    wins integer NOT NULL, draws integer NOT NULL, losses integer NOT NULL,
    streak integer NOT NULL, best_streak integer NOT NULL,
    reached_at timestamptz NOT NULL,
    PRIMARY KEY(period,starts_at,ball,user_id),
    CHECK (wins>=0 AND draws>=0 AND losses>=0 AND wins+draws+losses>0 AND best_streak>=streak AND streak>=0)
);
CREATE INDEX ranking_board ON ranking_totals
    (period,starts_at,ball,rp DESC,wins DESC,(wins::numeric/(wins+draws+losses)) DESC,reached_at,user_id);

CREATE TABLE ranking_changes (
    match_id text NOT NULL REFERENCES ranking_match_events(match_id),
    user_id uuid NOT NULL, period text NOT NULL, starts_at timestamptz NOT NULL, ball integer NOT NULL,
    before_rp bigint NOT NULL, base_points integer NOT NULL, bonus integer NOT NULL,
    delta bigint NOT NULL, after_rp bigint NOT NULL, streak integer NOT NULL,
    PRIMARY KEY(match_id,user_id,period,starts_at,ball),
    FOREIGN KEY(period,starts_at,ball,user_id) REFERENCES ranking_totals(period,starts_at,ball,user_id),
    CHECK(after_rp=before_rp+delta AND after_rp>=0)
);
