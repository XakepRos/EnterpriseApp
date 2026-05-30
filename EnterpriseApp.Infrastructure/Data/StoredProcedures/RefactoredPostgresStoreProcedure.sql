-- ============================================================
-- Enterprise App - PostgreSQL Functions, Triggers & Indexes
-- PostgreSQL 16+
-- Run AFTER EF Core migrations
-- ============================================================

-- ============================================================
-- 1. fn_get_low_stock_products
-- ============================================================

DROP FUNCTION IF EXISTS fn_get_low_stock_products(integer);

CREATE OR REPLACE FUNCTION fn_get_low_stock_products(
    threshold_value INTEGER DEFAULT 10
)
RETURNS TABLE
(
    id INTEGER,
    name VARCHAR(200),
    description VARCHAR(2000),
    price NUMERIC(18,2),
    stock INTEGER,
    sku VARCHAR(50),
    categoryid INTEGER,
    status INTEGER,
    imageurl VARCHAR(500),
    createdat TIMESTAMPTZ,
    updatedat TIMESTAMPTZ,
    createdby VARCHAR(256),
    updatedby VARCHAR(256),
    isdeleted BOOLEAN,
    rowversion BYTEA
)
LANGUAGE plpgsql
AS $$
BEGIN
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
END;
$$;

-- ============================================================
-- 2. fn_get_products_report
-- ============================================================

DROP FUNCTION IF EXISTS fn_get_products_report(integer, integer, text, integer);

CREATE OR REPLACE FUNCTION fn_get_products_report(
    page_number INTEGER DEFAULT 1,
    page_size INTEGER DEFAULT 10,
    search_term TEXT DEFAULT NULL,
    category_id INTEGER DEFAULT NULL
)
RETURNS TABLE
(
    id INTEGER,
    name VARCHAR(200),
    sku VARCHAR(50),
    price NUMERIC(18,2),
    stock INTEGER,
    status INTEGER,
    categoryname VARCHAR(100),
    createdat TIMESTAMPTZ
)
LANGUAGE plpgsql
AS $$
BEGIN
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
        ON p."CategoryId" = c."Id"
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
END;
$$;

-- ============================================================
-- 3. fn_soft_delete_product
-- ============================================================

DROP FUNCTION IF EXISTS fn_soft_delete_product(integer, text);

CREATE OR REPLACE FUNCTION fn_soft_delete_product(
    product_id INTEGER,
    deleted_by TEXT
)
RETURNS BOOLEAN
LANGUAGE plpgsql
AS $$
BEGIN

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
        "UpdatedAt" = NOW(),
        "UpdatedBy" = deleted_by
    WHERE "Id" = product_id;

    RETURN TRUE;

END;
$$;

-- ============================================================
-- 4. fn_cleanup_expired_refresh_tokens
-- ============================================================

DROP FUNCTION IF EXISTS fn_cleanup_expired_refresh_tokens(integer);

CREATE OR REPLACE FUNCTION fn_cleanup_expired_refresh_tokens(
    retention_days INTEGER DEFAULT 14
)
RETURNS INTEGER
LANGUAGE plpgsql
AS $$
DECLARE
    deleted_count INTEGER;
BEGIN

    DELETE FROM "RefreshTokens"
    WHERE
    (
        "ExpiresAt" < NOW()
        OR "RevokedAt" IS NOT NULL
    )
    AND
    (
        "CreatedAt" < NOW() - (retention_days || ' days')::interval
    );

    GET DIAGNOSTICS deleted_count = ROW_COUNT;

    RETURN deleted_count;

END;
$$;

-- ============================================================
-- 5. fn_get_user_audit_history
-- ============================================================

DROP FUNCTION IF EXISTS fn_get_user_audit_history(text,timestamptz,timestamptz);

CREATE OR REPLACE FUNCTION fn_get_user_audit_history(
    changed_by TEXT,
    from_date TIMESTAMPTZ DEFAULT NULL,
    to_date TIMESTAMPTZ DEFAULT NULL
)
RETURNS TABLE
(
    id INTEGER,
    tablename VARCHAR(100),
    action VARCHAR(20),
    recordid TEXT,
    oldvalues TEXT,
    newvalues TEXT,
    changedby VARCHAR(256),
    ipaddress VARCHAR(50),
    changedat TIMESTAMPTZ
)
LANGUAGE plpgsql
AS $$
BEGIN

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
    WHERE a."ChangedBy" = changed_by
      AND (
            from_date IS NULL
            OR a."ChangedAt" >= from_date
          )
      AND (
            to_date IS NULL
            OR a."ChangedAt" <= to_date
          )
    ORDER BY a."ChangedAt" DESC;

END;
$$;

-- ============================================================
-- TRIGGER 1
-- Prevent Price <= 0
-- ============================================================

CREATE OR REPLACE FUNCTION trg_prevent_zero_price()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN

    IF NEW."Price" <= 0 THEN
        RAISE EXCEPTION
        'Product price must be greater than zero.';
    END IF;

    RETURN NEW;

END;
$$;

DROP TRIGGER IF EXISTS trg_products_prevent_zero_price
ON "Products";

CREATE TRIGGER trg_products_prevent_zero_price
BEFORE INSERT OR UPDATE
ON "Products"
FOR EACH ROW
EXECUTE FUNCTION trg_prevent_zero_price();

-- ============================================================
-- TRIGGER 2
-- Auto Out Of Stock
-- ============================================================

CREATE OR REPLACE FUNCTION trg_auto_out_of_stock()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN

    IF NEW."Stock" = 0
       AND NEW."Status" = 1
    THEN
        NEW."Status" := 4;
    END IF;

    RETURN NEW;

END;
$$;

DROP TRIGGER IF EXISTS trg_products_auto_out_of_stock
ON "Products";

CREATE TRIGGER trg_products_auto_out_of_stock
BEFORE UPDATE
ON "Products"
FOR EACH ROW
EXECUTE FUNCTION trg_auto_out_of_stock();

-- ============================================================
-- INDEXES
-- ============================================================

CREATE INDEX IF NOT EXISTS idx_products_covering_list
ON "Products"
(
    "IsDeleted",
    "CategoryId",
    "Status"
);

CREATE INDEX IF NOT EXISTS idx_auditlogs_changedby_date
ON "AuditLogs"
(
    "ChangedBy",
    "ChangedAt" DESC
);

CREATE INDEX IF NOT EXISTS idx_refreshtokens_active
ON "RefreshTokens"
(
    "Token"
)
WHERE "RevokedAt" IS NULL;

-- ============================================================
-- Verification Queries
-- ============================================================

-- SELECT * FROM fn_get_low_stock_products(10);

-- SELECT * FROM fn_get_products_report(1,10,NULL,NULL);

-- SELECT fn_soft_delete_product(1,'admin');

-- SELECT fn_cleanup_expired_refresh_tokens(14);

-- SELECT * FROM fn_get_user_audit_history('admin',NULL,NULL);