-- Only the first publication sets discovery order and charges a fee.
ALTER TABLE user_series ADD COLUMN first_public_at timestamptz,
    ADD COLUMN hidden boolean NOT NULL DEFAULT false,
    ADD COLUMN shot_hashes text[] NOT NULL DEFAULT '{}';
-- The original rows have no creation date. Keep legacy publications below new submissions.
UPDATE user_series SET first_public_at='2000-01-01 00:00:00+00' WHERE published;
CREATE INDEX user_series_first_public ON user_series(owner_id,first_public_at);
CREATE TABLE series_accounts (
    user_id uuid PRIMARY KEY REFERENCES users ON DELETE CASCADE,
    restricted boolean NOT NULL DEFAULT false,
    excluded boolean NOT NULL DEFAULT false
);
CREATE TABLE series_blocks (
    user_id uuid REFERENCES users ON DELETE CASCADE,
    author uuid REFERENCES users ON DELETE CASCADE,
    PRIMARY KEY(user_id,author), CHECK(user_id<>author)
);
CREATE TABLE series_reports (
    series_id uuid REFERENCES user_series ON DELETE CASCADE,
    reporter uuid REFERENCES users ON DELETE CASCADE,
    revision integer NOT NULL, reason text NOT NULL, title text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(), reviewed_at timestamptz,
    PRIMARY KEY(series_id,reporter,revision)
);
CREATE TABLE series_tickets (
    user_id uuid PRIMARY KEY REFERENCES users ON DELETE CASCADE,
    series_id uuid NOT NULL REFERENCES user_series ON DELETE CASCADE,
    revision integer NOT NULL, entry_id text NOT NULL, token uuid NOT NULL,
    started_at timestamptz NOT NULL DEFAULT clock_timestamp()
);
CREATE TABLE series_activity (
    series_id uuid REFERENCES user_series ON DELETE CASCADE,
    player uuid REFERENCES users ON DELETE CASCADE,
    played text[] NOT NULL, cleared text[] NOT NULL,
    first_play timestamptz NOT NULL DEFAULT now(), recommended boolean NOT NULL DEFAULT false,
    PRIMARY KEY(series_id,player)
);
CREATE INDEX series_activity_player ON series_activity(player);
CREATE TABLE series_awards (
    series_id uuid REFERENCES user_series ON DELETE CASCADE,
    grade smallint CHECK(grade BETWEEN 1 AND 5),
    granted_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY(series_id,grade)
);
CREATE VIEW series_creators AS
    SELECT owner_id,CASE WHEN count(*) FILTER(WHERE grade>=4)>=3 THEN 4
                         WHEN count(*) FILTER(WHERE grade>=3)>=3 THEN 3
                         WHEN count(*) FILTER(WHERE grade>=2)>=3 THEN 2
                         WHEN count(*)>=2 THEN 1 ELSE 0 END AS rank
    FROM (SELECT s.id,s.owner_id,max(a.grade) grade FROM user_series s
          JOIN series_awards a ON a.series_id=s.id WHERE NOT s.hidden GROUP BY s.id) earned
    GROUP BY owner_id;
CREATE VIEW series_totals AS
    SELECT a.series_id, count(*)::int players, count(*) FILTER(WHERE a.recommended)::int votes,
           count(*) FILTER(WHERE cardinality(a.cleared)=s.mission_count)::int completes,
           count(*) FILTER(WHERE a.first_play>=now()-interval '7 days')::int weekly
    FROM series_activity a JOIN user_series s ON s.id=a.series_id JOIN users u ON u.id=a.player
    LEFT JOIN series_accounts x ON x.user_id=a.player
    WHERE NOT u.disabled AND u.deleted_at IS NULL AND NOT coalesce(x.excluded,false) AND a.player<>s.owner_id
    GROUP BY a.series_id;

-- A permanent, non-store item with a built-in visual. No client image download required.
CREATE TABLE series_prize (singleton boolean PRIMARY KEY CHECK(singleton),product_id bigint NOT NULL REFERENCES shop_products);
DO $$
DECLARE prize bigint;
BEGIN
    INSERT INTO shop_products(kind,name,description,thumbnail,price_gem,visible,purchasable)
    VALUES('Cue','명예의 전당 큐','명예의 전당 시리즈를 만든 제작자에게 수여하는 영구 한정 큐입니다.',
        'Gameplay/PremiumCues/ThunderGod',0,false,false) RETURNING id INTO prize;
    INSERT INTO shop_cues(product_id,visual,power_pct,follow_pct,tip_pct,shot_seconds)
    VALUES(prize,'Gameplay/PremiumCues/ThunderGod',0,0,0,0);
    INSERT INTO series_prize VALUES(true,prize);
END $$;
