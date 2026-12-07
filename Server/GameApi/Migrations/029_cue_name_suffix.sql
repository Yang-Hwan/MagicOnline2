-- Remove only the final Korean cue suffix from existing cue product names.
-- Keep product IDs, inventory, prices and all other product data unchanged.
WITH renamed AS (
    SELECT id, btrim(regexp_replace(rtrim(name), '큐$', '')) AS name
    FROM shop_products
    WHERE kind = 'Cue' AND rtrim(name) LIKE '%큐'
)
UPDATE shop_products AS product
SET name = renamed.name,
    revision = product.revision + 1,
    updated_at = now()
FROM renamed
WHERE product.id = renamed.id
  AND renamed.name <> ''
  AND product.name <> renamed.name;
