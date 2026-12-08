-- Add five free C-grade classic cues without modifying existing products or inventory.
DO $$
DECLARE cue record; resource text; product bigint;
BEGIN
 FOR cue IN SELECT * FROM (VALUES
 ('WalnutHeritage','월넛 헤리티지 큐','월넛 목재와 갈색 가죽의 클래식 큐',139),
 ('EbonySilver','에보니 실버 큐','흑단과 은색 장식의 클래식 큐',140),
 ('RosewoodRoyal','로즈우드 로열 큐','로즈우드와 버건디 가죽의 클래식 큐',141),
 ('MapleVintage','메이플 빈티지 큐','밝은 메이플과 캐러멜 가죽의 클래식 큐',142),
 ('IvoryClassic','아이보리 클래식 큐','크림색 바디와 짙은 녹색 가죽의 클래식 큐',143)
 ) AS designs(key,name,description,position)
 LOOP
  resource := 'Gameplay/ClassicCues20261206/' || cue.key;
  INSERT INTO shop_content_assets(asset_key,content_type,width,height)
  VALUES(resource,'image/png',2172,724) ON CONFLICT DO NOTHING;
  IF NOT EXISTS(SELECT FROM shop_cues WHERE visual=resource) THEN
   INSERT INTO shop_products(kind,name,description,thumbnail,price_gem,sort_order,visible,purchasable)
   VALUES('Cue',cue.name,cue.description,resource,0,cue.position,true,true) RETURNING id INTO product;
   INSERT INTO shop_cues(product_id,visual,power_pct,follow_pct,tip_pct,shot_seconds,ability)
   VALUES(product,resource,0,0,0,0,'{"Grade":"C","Initial":[50,50,50,50,50],"Maximum":[100,100,100,100,100],"Reach":100,"BowlMaximum":[20,10,30,20,40],"BowlAuto":false}'::jsonb);
  END IF;
 END LOOP;
END $$;
