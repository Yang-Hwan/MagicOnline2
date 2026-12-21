-- Both the storefront and review access use the same display window. A listed
-- item need not be purchasable (e.g. S-grade cues with a membership).
CREATE VIEW shop_displayed_products AS
    SELECT id FROM shop_products
    WHERE visible AND (sale_starts_at IS NULL OR sale_starts_at <= now())
      AND (sale_ends_at IS NULL OR sale_ends_at > now());

-- Keep snapshots and growth intact across unlisting/relisting. Ordinary
-- purchases and signup grants remain usable even when the item leaves the shop.
CREATE VIEW shop_available_inventory AS
    SELECT i.* FROM shop_user_inventory i
    WHERE NOT i.review_only OR i.product_id IN (SELECT id FROM shop_displayed_products);

CREATE VIEW shop_available_equipment AS
    SELECT e.* FROM shop_user_equipment e
    JOIN shop_available_inventory i USING (user_id, product_id);

-- Reserve scheduled listings so they become available at their start time
-- without a timer or another admin edit. No expiry based on the grant date.
CREATE FUNCTION grant_review_products(member_id uuid, target_id bigint) RETURNS void LANGUAGE sql AS $$
    INSERT INTO shop_user_inventory(user_id,product_id,review_only)
    SELECT member_id,p.id,true FROM shop_products p
    WHERE p.kind IN ('Cue','Character','MessagePack') AND p.visible
      AND (p.sale_ends_at IS NULL OR p.sale_ends_at > now())
      AND (target_id IS NULL OR p.id=target_id)
      AND EXISTS (SELECT FROM users WHERE id=member_id AND store_reviewer AND deleted_at IS NULL)
    ON CONFLICT (user_id,product_id) DO NOTHING;
$$;

CREATE OR REPLACE FUNCTION sync_review_inventory(member_id uuid) RETURNS void LANGUAGE plpgsql AS $$
BEGIN
    PERFORM 1 FROM wallets WHERE user_id=member_id FOR UPDATE;
    IF EXISTS (SELECT FROM users WHERE id=member_id AND store_reviewer AND deleted_at IS NULL) THEN
        PERFORM grant_review_products(member_id,NULL);
    ELSE
        DELETE FROM shop_user_equipment e USING shop_user_inventory i
        WHERE e.user_id=member_id AND i.user_id=e.user_id AND i.product_id=e.product_id AND i.review_only;
        DELETE FROM shop_user_selected_message_packs m USING shop_user_inventory i
        WHERE m.user_id=member_id AND i.user_id=m.user_id AND i.product_id=m.product_id AND i.review_only;
        DELETE FROM shop_user_inventory WHERE user_id=member_id AND review_only;
    END IF;
END $$;

CREATE OR REPLACE FUNCTION grant_new_review_product() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE reviewer uuid;
BEGIN
    IF TG_OP='UPDATE' AND OLD.visible AND OLD.sale_ends_at IS NOT DISTINCT FROM NEW.sale_ends_at THEN
        RETURN NEW;
    END IF;
    FOR reviewer IN SELECT id FROM users WHERE store_reviewer AND deleted_at IS NULL ORDER BY id LOOP
        PERFORM 1 FROM wallets WHERE user_id=reviewer FOR UPDATE;
        PERFORM grant_review_products(reviewer,NEW.id);
    END LOOP;
    RETURN NEW;
END $$;

-- A hidden draft can first go on display by UPDATE. Defer until ShopEdit has
-- finished writing the cue ability used for the ownership snapshot.
DROP TRIGGER grant_new_review_product ON shop_products;
CREATE CONSTRAINT TRIGGER grant_new_review_product
AFTER INSERT OR UPDATE OF visible,sale_ends_at ON shop_products
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
WHEN (NEW.visible AND NEW.kind IN ('Cue','Character','MessagePack'))
EXECUTE FUNCTION grant_new_review_product();

-- One-time rollout check for accounts provisioned by 050. No member identifiers.
DO $$
DECLARE totals record;
BEGIN
    SELECT count(DISTINCT i.user_id) AS reviewers,
           count(*) FILTER (WHERE a.product_id IS NULL) AS hidden,
           count(*) FILTER (WHERE a.product_id IS NOT NULL AND p.kind='Cue') AS cues,
           count(*) FILTER (WHERE a.product_id IS NOT NULL AND c.ability->>'Grade'='S') AS s_cues,
           count(*) FILTER (WHERE a.product_id IS NOT NULL AND p.kind='Character') AS characters,
           count(*) FILTER (WHERE a.product_id IS NOT NULL AND p.kind='MessagePack') AS packs
    INTO totals
    FROM users u JOIN shop_user_inventory i ON i.user_id=u.id
    JOIN shop_products p ON p.id=i.product_id
    LEFT JOIN shop_cues c ON c.product_id=p.id
    LEFT JOIN shop_available_inventory a ON a.user_id=i.user_id AND a.product_id=i.product_id
    WHERE u.store_reviewer AND u.deleted_at IS NULL;
    RAISE LOG 'Review inventory 052: reviewers=%, hidden=%, cues=%, S=%, characters=%, packs=%',
        totals.reviewers,totals.hidden,totals.cues,totals.s_cues,totals.characters,totals.packs;
END $$;
