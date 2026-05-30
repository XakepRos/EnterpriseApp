-- ============================================================
-- Enterprise App - SQL Server Stored Procedures & Triggers
-- Run this script against your EnterpriseAppDb database
-- AFTER running EF Core migrations
-- ============================================================

USE EnterpriseAppDb;
GO

-- ============================================================
-- 1. usp_GetLowStockProducts
--    Called from ProductRepository via FromSqlRaw
-- ============================================================
IF OBJECT_ID('dbo.usp_GetLowStockProducts', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_GetLowStockProducts;
GO

CREATE PROCEDURE dbo.usp_GetLowStockProducts
    @Threshold INT = 10
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

    SELECT
        p.Id,
        p.Name,
        p.Description,
        p.Price,
        p.Stock,
        p.SKU,
        p.CategoryId,
        p.Status,
        p.ImageUrl,
        p.CreatedAt,
        p.UpdatedAt,
        p.CreatedBy,
        p.UpdatedBy,
        p.IsDeleted,
        p.RowVersion
    FROM dbo.Products p
    WHERE p.Stock <= @Threshold
      AND p.IsDeleted = 0
      AND p.Status = 1   -- Active only
    ORDER BY p.Stock ASC, p.Name ASC;
END;
GO

-- ============================================================
-- 2. usp_GetProductsReport
--    Paginated products with category join (used for reports)
-- ============================================================
IF OBJECT_ID('dbo.usp_GetProductsReport', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_GetProductsReport;
GO

CREATE PROCEDURE dbo.usp_GetProductsReport
    @PageNumber     INT             = 1,
    @PageSize       INT             = 10,
    @SearchTerm     NVARCHAR(200)   = NULL,
    @CategoryId     INT             = NULL,
    @TotalCount     INT             OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    -- Total count for pagination metadata
    SELECT @TotalCount = COUNT(*)
    FROM dbo.Products p
    WHERE p.IsDeleted = 0
      AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
      AND (@SearchTerm IS NULL OR (
            p.Name LIKE '%' + @SearchTerm + '%'
            OR p.SKU LIKE '%' + @SearchTerm + '%'
            OR p.Description LIKE '%' + @SearchTerm + '%'));

    -- Paged result set
    SELECT
        p.Id,
        p.Name,
        p.SKU,
        p.Price,
        p.Stock,
        p.Status,
        c.Name AS CategoryName,
        p.CreatedAt
    FROM dbo.Products p
    INNER JOIN dbo.Categories c ON p.CategoryId = c.Id
    WHERE p.IsDeleted = 0
      AND c.IsDeleted = 0
      AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
      AND (@SearchTerm IS NULL OR (
            p.Name LIKE '%' + @SearchTerm + '%'
            OR p.SKU LIKE '%' + @SearchTerm + '%'))
    ORDER BY p.Name ASC
    OFFSET (@PageNumber - 1) * @PageSize ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END;
GO

-- ============================================================
-- 3. usp_SoftDeleteProduct (transactional soft-delete)
-- ============================================================
IF OBJECT_ID('dbo.usp_SoftDeleteProduct', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_SoftDeleteProduct;
GO

CREATE PROCEDURE dbo.usp_SoftDeleteProduct
    @ProductId  INT,
    @DeletedBy  NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE Id = @ProductId AND IsDeleted = 0)
        BEGIN
            RAISERROR('Product not found or already deleted.', 16, 1);
            RETURN;
        END;

        UPDATE dbo.Products
        SET IsDeleted   = 1,
            UpdatedAt   = GETUTCDATE(),
            UpdatedBy   = @DeletedBy
        WHERE Id = @ProductId;

        COMMIT TRANSACTION;
        SELECT 1 AS Success;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

-- ============================================================
-- 4. usp_CleanupExpiredRefreshTokens
--    Schedule via SQL Agent job — keeps RefreshTokens table lean
-- ============================================================
IF OBJECT_ID('dbo.usp_CleanupExpiredRefreshTokens', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_CleanupExpiredRefreshTokens;
GO

CREATE PROCEDURE dbo.usp_CleanupExpiredRefreshTokens
    @RetentionDays INT = 14
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @CutoffDate DATETIME2 = DATEADD(DAY, -@RetentionDays, GETUTCDATE());

    DELETE FROM dbo.RefreshTokens
    WHERE (ExpiresAt < GETUTCDATE() OR RevokedAt IS NOT NULL)
      AND CreatedAt < @CutoffDate;

    SELECT @@ROWCOUNT AS DeletedCount;
END;
GO

-- ============================================================
-- 5. usp_GetUserAuditHistory
-- ============================================================
IF OBJECT_ID('dbo.usp_GetUserAuditHistory', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_GetUserAuditHistory;
GO

CREATE PROCEDURE dbo.usp_GetUserAuditHistory
    @ChangedBy  NVARCHAR(256),
    @FromDate   DATETIME2   = NULL,
    @ToDate     DATETIME2   = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        a.Id,
        a.TableName,
        a.Action,
        a.RecordId,
        a.OldValues,
        a.NewValues,
        a.ChangedBy,
        a.IpAddress,
        a.ChangedAt
    FROM dbo.AuditLogs a
    WHERE a.ChangedBy = @ChangedBy
      AND (@FromDate IS NULL OR a.ChangedAt >= @FromDate)
      AND (@ToDate   IS NULL OR a.ChangedAt <= @ToDate)
    ORDER BY a.ChangedAt DESC;
END;
GO

-- ============================================================
-- TRIGGERS
-- ============================================================

-- Trigger: Prevent price from being set to zero or negative
IF OBJECT_ID('dbo.trg_Products_PreventZeroPrice', 'TR') IS NOT NULL
    DROP TRIGGER dbo.trg_Products_PreventZeroPrice;
GO

CREATE TRIGGER dbo.trg_Products_PreventZeroPrice
ON dbo.Products
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM inserted WHERE Price <= 0)
    BEGIN
        RAISERROR('Product price must be greater than zero.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;
GO

-- Trigger: Auto-set Status to OutOfStock when Stock hits 0
IF OBJECT_ID('dbo.trg_Products_AutoOutOfStock', 'TR') IS NOT NULL
    DROP TRIGGER dbo.trg_Products_AutoOutOfStock;
GO

CREATE TRIGGER dbo.trg_Products_AutoOutOfStock
ON dbo.Products
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    -- Only fire when Stock column was actually changed
    IF NOT UPDATE(Stock) RETURN;

    UPDATE p
    SET p.Status = 4  -- OutOfStock enum value
    FROM dbo.Products p
    INNER JOIN inserted i ON p.Id = i.Id
    INNER JOIN deleted  d ON p.Id = d.Id
    WHERE i.Stock = 0 AND i.Status = 1;  -- Was Active, now stock = 0
END;
GO

-- ============================================================
-- INDEXES (supplemental — beyond what EF migrations create)
-- ============================================================

-- Covering index for product list query
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_Covering_List')
BEGIN
    CREATE NONCLUSTERED INDEX IX_Products_Covering_List
    ON dbo.Products (IsDeleted, CategoryId, Status)
    INCLUDE (Name, SKU, Price, Stock, CreatedAt);
END;
GO

-- Index for audit log time-range queries
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AuditLogs_ChangedBy_Date')
BEGIN
    CREATE NONCLUSTERED INDEX IX_AuditLogs_ChangedBy_Date
    ON dbo.AuditLogs (ChangedBy, ChangedAt DESC)
    INCLUDE (TableName, Action, RecordId);
END;
GO

-- Filtered index: only active refresh tokens
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_RefreshTokens_Active')
BEGIN
    CREATE NONCLUSTERED INDEX IX_RefreshTokens_Active
    ON dbo.RefreshTokens (Token)
    INCLUDE (ApplicationUserId, ExpiresAt)
    WHERE RevokedAt IS NULL;
END;
GO

PRINT 'All stored procedures, triggers, and indexes created successfully.';
GO
