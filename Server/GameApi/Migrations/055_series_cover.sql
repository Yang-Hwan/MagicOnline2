-- Keep the catalog independent of large replay payloads. Existing covers are filled on first read.
ALTER TABLE user_series ADD COLUMN IF NOT EXISTS cover jsonb;
