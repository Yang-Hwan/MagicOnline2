-- Resolve per-database product IDs once. Renaming a product must not change the starter kit.
CREATE TABLE shop_signup_equipment (
    slot text PRIMARY KEY CHECK (slot IN ('Character','MessagePack','Cue')),
    product_id bigint NOT NULL UNIQUE REFERENCES shop_products(id)
);

DO $$
DECLARE
    basic bigint;
BEGIN
    SELECT p.id INTO basic FROM shop_products p
    JOIN shop_message_packs m ON m.product_id=p.id
    WHERE p.kind='MessagePack' AND (p.name='기본형' OR m.personality='기본형')
    ORDER BY (p.name='기본형') DESC, p.id LIMIT 1;

    -- Message packs were originally entered by hand and are absent on a clean install.
    IF basic IS NULL THEN
        INSERT INTO shop_products(kind,name,price_gem,visible,purchasable)
        VALUES('MessagePack','기본형',0,true,false) RETURNING id INTO basic;
        INSERT INTO shop_message_packs(product_id,personality) VALUES(basic,'기본형');
        INSERT INTO shop_messages(product_id,position,message) VALUES
            (basic,1,'잘 부탁드립니다'),(basic,2,'조마조마하네요'),
            (basic,3,'한 수 가르쳐 주십시오'),(basic,4,'길 제대로 보셨네요'),
            (basic,5,'진짜 잘 쳤는데 안 맞았네요'),(basic,6,'재경기 하시죠');
    END IF;

    INSERT INTO shop_signup_equipment(slot,product_id) VALUES
        ('MessagePack',basic),
        ('Character',(SELECT product_id FROM shop_character_emotions
            WHERE emotion='기본' AND asset_key='Gameplay/ShopCharacters/Student/Neutral'
            ORDER BY product_id LIMIT 1)),
        ('Cue',(SELECT product_id FROM shop_cues
            WHERE visual='Gameplay/ClassicCues20261206/WalnutHeritage'
            ORDER BY product_id LIMIT 1));
END $$;
