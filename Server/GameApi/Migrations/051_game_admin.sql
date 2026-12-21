-- Game access only. This is independent of admin_users, roles and cookies.
ALTER TABLE users ADD COLUMN game_admin boolean NOT NULL DEFAULT false;

-- Reviewers inherit the same arena exception while their review grant is active.
-- Only bootstrap the separately verified game account; names can be reused.
WITH granted AS (
    UPDATE users SET game_admin=true
    WHERE id='c3d14a94-60c4-4862-b520-9f0931af6a1f' AND normalized_login='GAME_ADMIN'
      AND NOT disabled AND deleted_at IS NULL
    RETURNING id
)
INSERT INTO admin_audit_logs(action,target,request_id,before_value,after_value,reason)
SELECT 'GameAdminChanged',id::text,'051_game_admin','{"enabled":false}','{"enabled":true}','Initial game admin'
FROM granted;
