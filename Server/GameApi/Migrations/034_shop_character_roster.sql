DO $$
DECLARE
    player record;
    face record;
    folder text;
    product bigint;
    gem_price integer;
BEGIN
    SELECT COALESCE(min(price_gem),100) INTO gem_price FROM shop_products
    WHERE kind='Character' AND visible AND purchasable AND price_gem>0;

    FOR player IN SELECT * FROM (VALUES
        ('Soldier','군인','흔들림 없는 자세로 마지막 공까지 조준하는 베레모의 승부사.',29),
        ('Officer','경찰','작은 단서도 놓치지 않고 숨은 득점 길을 찾아낸다.',30),
        ('Architect','건축가','설계도를 그리듯 정교하게 쿠션의 반사각을 계산한다.',31),
        ('Writer','작가','결말을 알 수 없는 역전극을 한 샷씩 써 내려간다.',32),
        ('Trendsetter','멋쟁이','분홍 머리와 선글라스만큼 화려한 뱅크샷이 특기다.',33),
        ('Wushu','무술가','붉은 무복의 고수. 호흡을 가다듬고 단 한 번에 승부를 건다.',34),
        ('Director','영화감독','마지막 이닝에 가장 극적인 장면을 연출한다.',35),
        ('Astronaut','우주인','무중력 훈련으로 익힌 섬세한 감각으로 힘을 조절한다.',36),
        ('Alien','외계인','두 안테나로 지구의 당구대에 숨은 각을 읽어 낸다.',37),
        ('Outlaw','범죄자','검은 가면 뒤에 미소를 숨기고 상대의 승리를 훔친다.',38)
    ) AS roster(key,name,description,position)
    LOOP
        folder := 'Gameplay/ShopCharacters/' || player.key || '/';
        IF EXISTS (SELECT FROM shop_character_emotions WHERE asset_key=folder || 'Neutral') THEN
            CONTINUE;
        END IF;
        INSERT INTO shop_content_assets(asset_key,content_type,width,height)
        VALUES(folder || 'Neutral','image/png',384,416) ON CONFLICT DO NOTHING;
        INSERT INTO shop_products(kind,name,description,thumbnail,price_gem,sort_order,visible,purchasable)
        VALUES('Character',player.name,player.description,folder || 'Neutral',gem_price,player.position,true,true)
        RETURNING id INTO product;
        FOR face IN SELECT * FROM (VALUES
            ('기본','Neutral'),('감사','Thanks'),('미안','Sorry'),('미소','Smile'),('환희','Joy'),
            ('짜증','Annoyed'),('우울','Sad'),('좌절','Frustrated'),('분노','Angry')
        ) AS poses(emotion,key)
        LOOP
            INSERT INTO shop_content_assets(asset_key,content_type,width,height)
            VALUES(folder || face.key,'image/png',384,416) ON CONFLICT DO NOTHING;
            INSERT INTO shop_character_emotions(product_id,emotion,asset_key)
            VALUES(product,face.emotion,folder || face.key);
        END LOOP;
    END LOOP;
END $$;
