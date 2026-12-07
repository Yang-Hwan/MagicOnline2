-- Keep existing four-stat inventory/match snapshots unchanged; their guide remains 100%.
CREATE OR REPLACE FUNCTION valid_cue_ability(a jsonb) RETURNS boolean LANGUAGE sql IMMUTABLE AS $$
 SELECT COALESCE(a->>'Grade' IN ('S','A','B','C') AND (a->>'Reach')::int BETWEEN 1 AND 1000000
 AND jsonb_array_length(a->'Initial') IN (4,5)
 AND jsonb_array_length(a->'Maximum')=jsonb_array_length(a->'Initial')
 AND NOT EXISTS(SELECT FROM generate_series(0,jsonb_array_length(a->'Initial')-1) i
 WHERE (a->'Initial'->>i) IS NULL OR (a->'Maximum'->>i) IS NULL
 OR (a->'Initial'->>i)::int<0 OR (a->'Initial'->>i)::int>(a->'Maximum'->>i)::int
 OR (a->'Maximum'->>i)::int>100),false)
$$;

-- Catalog tiers; no price, inventory ownership or payment data changes.
WITH grades(name,grade) AS (VALUES
('월넛 헤리티지','C'),
('에보니 실버','C'),
('로즈우드 로열','C'),
('메이플 빈티지','C'),
('아이보리 클래식','C'),
('헌츠맨','C'),
('세라핌','C'),
('앰버 느와르','B'),
('미드나잇 라피스','B'),
('트로피컬 제이드','B'),
('펄 던','B'),
('치어 퍼플','B'),
('치어 그린','B'),
('치어 옐로','B'),
('치어 엘로','B'),
('치어 블루','B'),
('치어 레드','B'),
('시그니처 만년필','B'),
('기프트 퍼레이드','B'),
('레인보우 오로라','B'),
('블라썸 가든','B'),
('로열 마상창','B'),
('어비스 소울','S'),
('올림피안 썬더','S'),
('오션 소버린','S'),
('인페르노 데몬','S'),
('다크 나이트','S'),
('실버 사이보그','S'),
('홍염','S'),
('성운','S'),
('뇌신','S'),
('펄서','S'),
('꽃덩굴','A'),
('꽃덩쿨','A'),
('에메랄드 웜','A'),
('스칼렛 하트','A'),
('바이올렛 스톰','A'),
('프로스트 블룸','A'),
('킹 코브라','A'),
('포톤 광선검','A'),
('스팀 레전드','A'),
('하이퍼 익스프레스','A'),
('사파이어 프리즘','A'),
('이온 스트라이커','A'),
('아우룸 골드','A'),
('불사조 리버스','A'),
('루나 미스틱','A'),
('코스믹 소버린','A'),
('비너스 블룸','A'),
('비너스 브룸','A'),
('황금 호랑이','A'),
('청룡','A'),
('셀레스티얼 여신','A'))
UPDATE shop_cues c SET ability=jsonb_set(c.ability,'{Grade}',to_jsonb(g.grade))
FROM shop_products p,grades g WHERE p.id=c.product_id AND btrim(regexp_replace(rtrim(p.name),'큐$',''))=g.name;
-- Four visible stats use absolute values, with no additional grade multiplier.
-- Keep five stored slots for backward-compatible match snapshots; follow uses power.
UPDATE shop_cues SET ability=jsonb_set(jsonb_set(ability,'{Initial}',
    to_jsonb(array_fill(CASE ability->>'Grade' WHEN 'C' THEN 65 WHEN 'B' THEN 75 WHEN 'S' THEN 95 ELSE 85 END,ARRAY[jsonb_array_length(ability->'Initial')]))),
    '{Maximum}',to_jsonb(array_fill(CASE ability->>'Grade' WHEN 'C' THEN 80 WHEN 'B' THEN 90 ELSE 100 END,ARRAY[jsonb_array_length(ability->'Maximum')])));
UPDATE shop_user_inventory i SET cue_ability=jsonb_set(jsonb_set(jsonb_set(i.cue_ability,'{Grade}',c.ability->'Grade'),'{Initial}',c.ability->'Initial'),'{Maximum}',c.ability->'Maximum')
FROM shop_cues c WHERE c.product_id=i.product_id AND i.cue_ability IS NOT NULL;
UPDATE shop_products p SET revision=revision+1,updated_at=now() WHERE EXISTS(SELECT FROM shop_cues c WHERE c.product_id=p.id);

ALTER TABLE shop_cues ALTER COLUMN ability SET DEFAULT '{"Grade":"A","Initial":[85,85,85,85,85],"Maximum":[100,100,100,100,100],"Reach":100,"BowlMaximum":[20,10,30,20,40],"BowlAuto":false}';
