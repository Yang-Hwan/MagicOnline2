CREATE TABLE christmas_settings (
    singleton boolean PRIMARY KEY DEFAULT true CHECK (singleton),
    revision integer NOT NULL DEFAULT 1,
    enabled boolean NOT NULL DEFAULT true,
    starts date NOT NULL,
    ends date NOT NULL CHECK (ends >= starts),
    lights boolean NOT NULL DEFAULT true,
    snow boolean NOT NULL DEFAULT true,
    practice boolean NOT NULL DEFAULT true,
    all_halls boolean NOT NULL DEFAULT true,
    halls integer[] NOT NULL DEFAULT '{}'
);
INSERT INTO christmas_settings(starts,ends) VALUES ('2026-12-01','2027-01-05');
