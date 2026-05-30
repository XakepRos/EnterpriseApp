-- ============================================================
-- EnterpriseAppDb - PostgreSQL Functions, Triggers & Indexes
-- PostgreSQL 16+ / pgAdmin
-- Run AFTER EF Core migrations
-- ============================================================

-- ============================================================
-- 1. Get Low Stock Products
-- ============================================================

CREATE OR REPLACE FUNCTION usp_get_low_stock_products(
threshold_value INTEGER DEFAULT 10
)
RETURNS TABLE
(
id INTEGER,
name VARCHAR,
description VARCHAR,
price NUMERIC(18,2),
stock INTEGER,
sku VARCHAR,
categoryid INTEGER,
status INTEGER,
imageurl VARCHAR,
createdat TIMESTAMPTZ,
updatedat TIMESTAMPTZ,
createdby VARCHAR,
updatedby VARCHAR,
isdeleted BOOLEAN,
rowversion BYTEA
)
LANGUAGE plpgsql
AS $$
BEGIN

```
RETURN QUERY
SELECT
    p."Id",
    p."Name",
    p."Description",
    p."Price",
    p."Stock",
    p."SKU",
    p."CategoryId",
    p."Status",
    p."ImageUrl",
    p."CreatedAt",
    p."UpdatedAt",
    p."CreatedBy",
    p."UpdatedBy",
    p."IsDeleted",
    p."RowVersion"
FROM "Products" p
WHERE p."Stock" <= threshold_value
  AND p."IsDeleted" = FALSE
  AND p."Status" = 1
ORDER BY p."Stock", p."Name";
```

END;
$$;

-- ============================================================
-- 2. Product Report
-- ============================================================

CREATE OR REPLACE FUNCTION usp_get_products_report(
page_number INTEGER DEFAULT 1,
page_size INTEGER DEFAULT 10,
search_term TEXT DEFAULT NULL,
category_id INTEGER DEFAULT NULL
)
RETURNS TABLE
(
id INTEGER,
name VARCHAR,
sku VARCHAR,
price NUMERIC(18,2),
stock INTEGER,
status INTEGER,
categoryname VARCHAR,
createdat TIMESTAMPTZ
)
LANGUAGE plpgsql
AS $$
BEGIN

```
RETURN QUERY
SELECT
    p."Id",
    p."Name",
    p."SKU",
    p."Price",
    p."Stock",
    p."Status",
    c."Name",
    p."CreatedAt"
FROM "Products" p
INNER JOIN "Categories" c
    ON c."Id" = p."CategoryId"
WHERE p."IsDeleted" = FALSE
  AND c."IsDeleted" = FALSE
  AND (
        category_id IS NULL
        OR p."CategoryId" = category_id
      )
  AND (
        search_term IS NULL
        OR p."Name" ILIKE '%' || search_term || '%'
        OR p."SKU" ILIKE '%' || search_term || '%'
        OR p."Description" ILIKE '%' || search_term || '%'
      )
ORDER BY p."Name"
OFFSET (page_number - 1) * page_size
LIMIT page_size;
```

END;
$$;

-- ============================================================
-- 3. Product Report Total Count
-- ============================================================

CREATE OR REPLACE FUNCTION usp_get_products_report_count(
search_term TEXT DEFAULT NULL,
category_id INTEGER DEFAULT NULL
)
RETURNS INTEGER
LANGUAGE plpgsql
AS $$
DECLARE
total_count INTEGER;
BEGIN

```
SELECT COUNT(*)
INTO total_count
FROM "Products" p
WHERE p."IsDeleted" = FALSE
  AND (
        category_id IS NULL
        OR p."CategoryId" = category_id
      )
  AND (
        search_term IS NULL
        OR p."Name" ILIKE '%' || search_term || '%'
        OR p."SKU" ILIKE '%' || search_term || '%'
        OR p."Description" ILIKE '%' || search_term || '%'
      );

RETURN total_count;
```

END;
$$;

-- ============================================================
-- 4. Soft Delete Product
-- ============================================================

CREATE OR REPLACE FUNCTION usp_soft_delete_product(
product_id INTEGER,
deleted_by VARCHAR(256)
)
RETURNS BOOLEAN
LANGUAGE plpgsql
AS $$
BEGIN

```
IF NOT EXISTS
(
    SELECT 1
    FROM "Products"
    WHERE "Id" = product_id
      AND "IsDeleted" = FALSE
)
THEN
    RAISE EXCEPTION
    'Product not found or already deleted.';
END IF;

UPDATE "Products"
SET
    "IsDeleted" = TRUE,
    "UpdatedAt" = CURRENT_TIMESTAMP,
    "UpdatedBy" = deleted_by
WHERE "Id" = product_id;

RETURN TRUE;
```

END;
$$;

-- ============================================================
-- 5. Cleanup Expired Refresh Tokens
-- ============================================================

CREATE OR REPLACE FUNCTION usp_cleanup_expired_refresh_tokens(
retention_days INTEGER DEFAULT 14
)
RETURNS INTEGER
LANGUAGE plpgsql
AS $$
DECLARE
deleted_count INTEGER;
BEGIN

```
DELETE FROM "RefreshTokens"
WHERE
(
    "ExpiresAt" < CURRENT_TIMESTAMP
    OR "RevokedAt" IS NOT NULL
)
AND
(
    "CreatedAt" <
    CURRENT_TIMESTAMP -
    (retention_days || ' days')::INTERVAL
);

GET DIAGNOSTICS deleted_count = ROW_COUNT;

RETURN deleted_count;
```

END;
$$;

-- ============================================================
-- 6. User Audit History
-- ============================================================

CREATE OR REPLACE FUNCTION usp_get_user_audit_history(
changed_by_value VARCHAR(256),
from_date TIMESTAMPTZ DEFAULT NULL,
to_date TIMESTAMPTZ DEFAULT NULL
)
RETURNS TABLE
(
id INTEGER,
tablename VARCHAR,
action VARCHAR,
recordid TEXT,
oldvalues TEXT,
newvalues TEXT,
changedby VARCHAR,
ipaddress VARCHAR,
changedat TIMESTAMPTZ
)
LANGUAGE plpgsql
AS $$
BEGIN

```
RETURN QUERY
SELECT
    a."Id",
    a."TableName",
    a."Action",
    a."RecordId",
    a."OldValues",
    a."NewValues",
    a."ChangedBy",
    a."IpAddress",
    a."ChangedAt"
FROM "AuditLogs" a
WHERE a."ChangedBy" = changed_by_value
  AND (
        from_date IS NULL
        OR a."ChangedAt" >= from_date
      )
  AND (
        to_date IS NULL
        OR a."ChangedAt" <= to_date
      )
ORDER BY a."ChangedAt" DESC;
```

END;
$$;

-- ============================================================
-- TRIGGER FUNCTION
-- Prevent Product Price <= 0
-- ============================================================

CREATE OR REPLACE FUNCTION trg_products_prevent_zero_price()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN

```
IF NEW."Price" <= 0 THEN
    RAISE EXCEPTION
    'Product price must be greater than zero.';
END IF;

RETURN NEW;
```

END;
$$;

DROP TRIGGER IF EXISTS trg_products_prevent_zero_price
ON "Products";

CREATE TRIGGER trg_products_prevent_zero_price
BEFORE INSERT OR UPDATE
ON "Products"
FOR EACH ROW
EXECUTE FUNCTION trg_products_prevent_zero_price();

-- ============================================================
-- TRIGGER FUNCTION
-- Auto Set Status = OutOfStock
-- ============================================================

CREATE OR REPLACE FUNCTION trg_products_auto_out_of_stock()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN

```
IF NEW."Stock" = 0
   AND OLD."Stock" <> 0
   AND NEW."Status" = 1
THEN
    NEW."Status" := 4;
END IF;

RETURN NEW;
```

END;
$$;

DROP TRIGGER IF EXISTS trg_products_auto_out_of_stock
ON "Products";

CREATE TRIGGER trg_products_auto_out_of_stock
BEFORE UPDATE
ON "Products"
FOR EACH ROW
EXECUTE FUNCTION trg_products_auto_out_of_stock();

-- ============================================================
-- PERFORMANCE INDEXES
-- ============================================================

CREATE INDEX IF NOT EXISTS ix_products_covering_list
ON "Products"
(
"IsDeleted",
"CategoryId",
"Status"
);

CREATE INDEX IF NOT EXISTS ix_auditlogs_changedby_date
ON "AuditLogs"
(
"ChangedBy",
"ChangedAt" DESC
);

CREATE INDEX IF NOT EXISTS ix_refreshtokens_active
ON "RefreshTokens"
(
"Token"
)
WHERE "RevokedAt" IS NULL;

-- ============================================================
-- VERIFY OBJECTS
-- ============================================================

-- SELECT routine_name
-- FROM information_schema.routines
-- WHERE routine_schema = 'public';

-- SELECT trigger_name
-- FROM information_schema.triggers;

-- ============================================================
-- End of EnterpriseAppDb PostgreSQL Script
-- ============================================================
