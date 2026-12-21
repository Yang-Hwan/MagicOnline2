ALTER TABLE users ADD COLUMN store_reviewer boolean NOT NULL DEFAULT false;
ALTER TABLE shop_user_inventory ADD COLUMN review_only boolean NOT NULL DEFAULT false;

-- The inventory snapshot and equipment foreign keys also apply to review grants.
-- Never mark an existing entitlement as a temporary grant.
CREATE FUNCTION sync_review_cues(member_id uuid) RETURNS void LANGUAGE plpgsql AS $$
DECLARE removed bigint[];
BEGIN
    PERFORM 1 FROM wallets WHERE user_id=member_id FOR UPDATE;
    IF EXISTS(SELECT FROM users WHERE id=member_id AND store_reviewer AND deleted_at IS NULL) THEN
        INSERT INTO shop_user_inventory(user_id,product_id,review_only)
        SELECT member_id,product_id,true FROM shop_cues WHERE ability->>'Grade'='S'
        ON CONFLICT (user_id,product_id) DO NOTHING;
    END IF;

    SELECT array_agg(i.product_id) INTO removed FROM shop_user_inventory i
    WHERE i.user_id=member_id AND i.review_only AND NOT EXISTS(
        SELECT FROM users u,shop_cues c WHERE u.id=member_id AND u.store_reviewer
        AND u.deleted_at IS NULL AND c.product_id=i.product_id AND c.ability->>'Grade'='S');
    DELETE FROM shop_user_equipment WHERE user_id=member_id AND slot='Cue' AND product_id=ANY(removed);
    DELETE FROM shop_user_inventory WHERE user_id=member_id AND review_only AND product_id=ANY(removed);
END $$;

CREATE FUNCTION refresh_review_cues() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE reviewer uuid;
BEGIN
    IF TG_OP='UPDATE' AND (OLD.ability->>'Grade') IS NOT DISTINCT FROM (NEW.ability->>'Grade') THEN
        RETURN NEW;
    END IF;
    FOR reviewer IN SELECT id FROM users WHERE store_reviewer AND deleted_at IS NULL ORDER BY id LOOP
        PERFORM sync_review_cues(reviewer);
    END LOOP;
    RETURN NEW;
END $$;
CREATE TRIGGER refresh_review_cues AFTER INSERT OR UPDATE OF ability ON shop_cues
FOR EACH ROW EXECUTE FUNCTION refresh_review_cues();

-- One-time provisioning only for the verified production account. No login-name privilege rule.
DO $$
DECLARE reviewer uuid := 'af5f66ad-e467-4071-8d9a-33c30a8b7477';
BEGIN
    UPDATE users SET store_reviewer=true WHERE id=reviewer AND normalized_login='GOOGLE_REVIEW'
        AND NOT disabled AND deleted_at IS NULL;
    IF FOUND THEN
        PERFORM sync_review_cues(reviewer);
        INSERT INTO admin_audit_logs(action,target,request_id,before_value,after_value,reason)
        VALUES('StoreReviewerChanged',reviewer::text,'049_review_cues','{"enabled":false}','{"enabled":true}','Google Play review account');
    END IF;
END $$;
