DROP TRIGGER refresh_review_cues ON shop_cues;
DROP FUNCTION refresh_review_cues();
DROP FUNCTION sync_review_cues(uuid);

-- Only durable equipment. Currency packs must never be credited by a review grant.
CREATE FUNCTION sync_review_inventory(member_id uuid) RETURNS void LANGUAGE plpgsql AS $$
BEGIN
    PERFORM 1 FROM wallets WHERE user_id=member_id FOR UPDATE;
    IF EXISTS (SELECT FROM users WHERE id=member_id AND store_reviewer AND deleted_at IS NULL) THEN
        INSERT INTO shop_user_inventory(user_id,product_id,review_only)
        SELECT member_id,id,true FROM shop_products
        WHERE kind IN ('Cue','Character','MessagePack')
        ON CONFLICT (user_id,product_id) DO NOTHING;
    ELSE
        DELETE FROM shop_user_equipment e USING shop_user_inventory i
        WHERE e.user_id=member_id AND i.user_id=e.user_id AND i.product_id=e.product_id AND i.review_only;
        DELETE FROM shop_user_selected_message_packs m USING shop_user_inventory i
        WHERE m.user_id=member_id AND i.user_id=m.user_id AND i.product_id=m.product_id AND i.review_only;
        DELETE FROM shop_user_inventory WHERE user_id=member_id AND review_only;
    END IF;
END $$;

-- ShopEdit saves the product first. Wait for its cue ability snapshot and other
-- details to be complete before adding it to any inventory.
CREATE FUNCTION grant_new_review_product() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE reviewer uuid;
BEGIN
    FOR reviewer IN SELECT id FROM users WHERE store_reviewer AND deleted_at IS NULL ORDER BY id LOOP
        PERFORM 1 FROM wallets WHERE user_id=reviewer FOR UPDATE;
        INSERT INTO shop_user_inventory(user_id,product_id,review_only)
        SELECT reviewer,NEW.id,true FROM users
        WHERE id=reviewer AND store_reviewer AND deleted_at IS NULL
          AND EXISTS(SELECT FROM shop_products WHERE id=NEW.id)
        ON CONFLICT (user_id,product_id) DO NOTHING;
    END LOOP;
    RETURN NEW;
END $$;
CREATE CONSTRAINT TRIGGER grant_new_review_product AFTER INSERT ON shop_products
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
WHEN (NEW.kind IN ('Cue','Character','MessagePack'))
EXECUTE FUNCTION grant_new_review_product();

SELECT sync_review_inventory(id) FROM users WHERE store_reviewer AND deleted_at IS NULL ORDER BY id;
