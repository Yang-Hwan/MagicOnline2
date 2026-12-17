-- Only the two original local test fixtures. Keep row order and any explicit admin choice.
UPDATE charts AS c
SET rows = (
    SELECT jsonb_agg(CASE
        WHEN NOT (hall ? 'IsVisible') AND (hall->>'HallIdx', hall->>'HallName') IN
            (('9003', '로컬 통합 검증 3구'), ('9004', '로컬 통합 검증 4구'))
        THEN hall || '{"IsVisible":"N"}'::jsonb
        ELSE hall END ORDER BY position)
    FROM jsonb_array_elements(c.rows) WITH ORDINALITY AS items(hall,position)
)
WHERE c.name='SkillMatch' AND jsonb_array_length(c.rows)>0;
