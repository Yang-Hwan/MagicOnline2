-- Only raise these codes after the build is available to the intended Play users.
CREATE TABLE android_play_update (
    singleton boolean PRIMARY KEY DEFAULT true CHECK (singleton),
    revision integer NOT NULL DEFAULT 1,
    latest_code integer NOT NULL CHECK (latest_code BETWEEN 1 AND 2100000000),
    minimum_code integer NOT NULL CHECK (minimum_code BETWEEN 1 AND latest_code),
    message text NOT NULL DEFAULT '' CHECK (length(message) <= 160)
);

INSERT INTO android_play_update (latest_code, minimum_code) VALUES (3, 1);
