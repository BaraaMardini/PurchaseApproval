/* =====================================================================
   01_Schema.sql  -  PurchaseApprovalDb (SQL Server 2016+ , compat level >= 130)
   Tables mirror the Odoo purchase-approval feature:
     res_company.po_double_validation*  -> CompanySettings
     purchase_order.state               -> PurchaseOrders.StatusID + PurchaseOrderStatuses
     purchase_order.date_approve        -> PurchaseOrders.ApprovedAt
     res.groups (group_purchase_manager)-> Roles / Users.RoleID
     mail.tracking (Chatter)            -> PurchaseOrderLog
   ===================================================================== */
IF DB_ID(N'PurchaseApprovalDb') IS NULL
    CREATE DATABASE PurchaseApprovalDb;
GO
USE PurchaseApprovalDb;
GO

-- Re-runnable: drop in reverse dependency order
DROP VIEW  IF EXISTS dbo.vw_PurchaseOrders;
DROP TABLE IF EXISTS dbo.PurchaseOrderLog;
DROP TABLE IF EXISTS dbo.PurchaseOrderLines;
DROP TABLE IF EXISTS dbo.PurchaseOrders;
DROP TABLE IF EXISTS dbo.CompanySettings;
DROP TABLE IF EXISTS dbo.PurchaseOrderStatuses;
DROP TABLE IF EXISTS dbo.Products;
DROP TABLE IF EXISTS dbo.Vendors;
DROP TABLE IF EXISTS dbo.Users;
DROP TABLE IF EXISTS dbo.Roles;
DROP SEQUENCE IF EXISTS dbo.PurchaseOrderNumberSeq;
GO

-- ---------- Identity dependency (owned outside the module in a real system) ----------
CREATE TABLE dbo.Roles (
    ID   int          NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    Name nvarchar(50) NOT NULL CONSTRAINT UQ_Roles_Name UNIQUE      -- 1 Buyer, 2 Manager
);

CREATE TABLE dbo.Users (
    ID       int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    UserName nvarchar(50)  NOT NULL CONSTRAINT UQ_Users_UserName UNIQUE,
    FullName nvarchar(100) NOT NULL,
    RoleID   int           NOT NULL CONSTRAINT FK_Users_Roles REFERENCES dbo.Roles(ID),
    IsActive bit           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1
);

-- ---------- Catalog dependencies (vendor + item catalog) ----------
CREATE TABLE dbo.Vendors (
    ID    int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Vendors PRIMARY KEY,
    Name  nvarchar(100) NOT NULL,
    Email nvarchar(100) NULL
);

CREATE TABLE dbo.Products (
    ID        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
    Code      nvarchar(30)   NOT NULL CONSTRAINT UQ_Products_Code UNIQUE,
    Name      nvarchar(100)  NOT NULL,
    UnitPrice decimal(18,2)  NOT NULL CONSTRAINT CK_Products_UnitPrice CHECK (UnitPrice >= 0)
);

-- ---------- Feature-owned tables ----------
CREATE TABLE dbo.PurchaseOrderStatuses (
    ID   int         NOT NULL CONSTRAINT PK_PurchaseOrderStatuses PRIMARY KEY,
    Code varchar(20) NOT NULL CONSTRAINT UQ_PurchaseOrderStatuses_Code UNIQUE,   -- same codes as Odoo
    Name nvarchar(50) NOT NULL
);

-- One row only (ID = 1) = Odoo res_company approval fields
CREATE TABLE dbo.CompanySettings (
    ID                  int          NOT NULL CONSTRAINT PK_CompanySettings PRIMARY KEY
                                     CONSTRAINT CK_CompanySettings_SingleRow CHECK (ID = 1),
    CurrencyCode        char(3)      NOT NULL CONSTRAINT DF_CompanySettings_Currency DEFAULT 'USD',
    ApprovalMode        varchar(10)  NOT NULL CONSTRAINT DF_CompanySettings_Mode DEFAULT 'one_step'
                                     CONSTRAINT CK_CompanySettings_Mode CHECK (ApprovalMode IN ('one_step','two_step')),
    ApprovalThreshold   decimal(18,2) NOT NULL CONSTRAINT DF_CompanySettings_Threshold DEFAULT 5000
                                     CONSTRAINT CK_CompanySettings_Threshold CHECK (ApprovalThreshold >= 0),
    PreventSelfApproval bit          NOT NULL CONSTRAINT DF_CompanySettings_NewRule DEFAULT 0,   -- NEW business rule switch
    UpdatedAt           datetime2    NOT NULL CONSTRAINT DF_CompanySettings_UpdatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedByUserID     int          NULL CONSTRAINT FK_CompanySettings_Users REFERENCES dbo.Users(ID)
);

CREATE SEQUENCE dbo.PurchaseOrderNumberSeq AS int START WITH 1 INCREMENT BY 1;   -- P00001, P00002 ...

CREATE TABLE dbo.PurchaseOrders (
    ID               int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PurchaseOrders PRIMARY KEY,
    Name             varchar(20)   NOT NULL CONSTRAINT UQ_PurchaseOrders_Name UNIQUE,
    VendorID         int           NOT NULL CONSTRAINT FK_PurchaseOrders_Vendors REFERENCES dbo.Vendors(ID),
    CreatedByUserID  int           NOT NULL CONSTRAINT FK_PurchaseOrders_CreatedBy REFERENCES dbo.Users(ID),
    StatusID         int           NOT NULL CONSTRAINT DF_PurchaseOrders_Status DEFAULT 1
                                   CONSTRAINT FK_PurchaseOrders_Status REFERENCES dbo.PurchaseOrderStatuses(ID),
    AmountUntaxed    decimal(18,2) NOT NULL CONSTRAINT DF_PurchaseOrders_Untaxed DEFAULT 0,
    AmountTax        decimal(18,2) NOT NULL CONSTRAINT DF_PurchaseOrders_Tax DEFAULT 0,
    AmountTotal      decimal(18,2) NOT NULL CONSTRAINT DF_PurchaseOrders_Total DEFAULT 0,
    CurrencyCode     char(3)       NOT NULL,
    CreatedAt        datetime2     NOT NULL CONSTRAINT DF_PurchaseOrders_CreatedAt DEFAULT SYSUTCDATETIME(),
    ApprovedAt       datetime2     NULL,        -- Odoo: date_approve
    ApprovedByUserID int           NULL CONSTRAINT FK_PurchaseOrders_ApprovedBy REFERENCES dbo.Users(ID), -- NULL = automatic approval
    CONSTRAINT CK_PurchaseOrders_Total   CHECK (AmountTotal = AmountUntaxed + AmountTax),
    -- approval data exists if and only if status = purchase (4)
    CONSTRAINT CK_PurchaseOrders_Approved CHECK (
        (StatusID = 4 AND ApprovedAt IS NOT NULL)
        OR (StatusID <> 4 AND ApprovedAt IS NULL AND ApprovedByUserID IS NULL))
);
CREATE INDEX IX_PurchaseOrders_StatusID        ON dbo.PurchaseOrders(StatusID);
CREATE INDEX IX_PurchaseOrders_CreatedByUserID ON dbo.PurchaseOrders(CreatedByUserID);

CREATE TABLE dbo.PurchaseOrderLines (
    ID              int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PurchaseOrderLines PRIMARY KEY,
    PurchaseOrderID int           NOT NULL CONSTRAINT FK_PurchaseOrderLines_Orders REFERENCES dbo.PurchaseOrders(ID) ON DELETE CASCADE,
    ProductID       int           NOT NULL CONSTRAINT FK_PurchaseOrderLines_Products REFERENCES dbo.Products(ID),
    Quantity        decimal(18,2) NOT NULL CONSTRAINT CK_PurchaseOrderLines_Qty   CHECK (Quantity > 0),
    UnitPrice       decimal(18,2) NOT NULL CONSTRAINT CK_PurchaseOrderLines_Price CHECK (UnitPrice >= 0),
    TaxRate         decimal(5,2)  NOT NULL CONSTRAINT DF_PurchaseOrderLines_Tax DEFAULT 0
                                  CONSTRAINT CK_PurchaseOrderLines_Tax CHECK (TaxRate BETWEEN 0 AND 100),
    LineUntaxed AS CAST(ROUND(Quantity * UnitPrice, 2) AS decimal(18,2)) PERSISTED,
    LineTax     AS CAST(ROUND(ROUND(Quantity * UnitPrice, 2) * TaxRate / 100.0, 2) AS decimal(18,2)) PERSISTED
);
CREATE INDEX IX_PurchaseOrderLines_Order ON dbo.PurchaseOrderLines(PurchaseOrderID);

-- Audit trail = Odoo Chatter "status changed" messages
CREATE TABLE dbo.PurchaseOrderLog (
    ID              bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_PurchaseOrderLog PRIMARY KEY,
    PurchaseOrderID int         NOT NULL CONSTRAINT FK_PurchaseOrderLog_Orders REFERENCES dbo.PurchaseOrders(ID) ON DELETE CASCADE,
    Action          varchar(20) NOT NULL,     -- create | send | confirm | approve | cancel
    FromStatusID    int         NULL CONSTRAINT FK_PurchaseOrderLog_From REFERENCES dbo.PurchaseOrderStatuses(ID),
    ToStatusID      int         NOT NULL CONSTRAINT FK_PurchaseOrderLog_To REFERENCES dbo.PurchaseOrderStatuses(ID),
    ActorUserID     int         NOT NULL CONSTRAINT FK_PurchaseOrderLog_Actor REFERENCES dbo.Users(ID),
    CreatedAt       datetime2   NOT NULL CONSTRAINT DF_PurchaseOrderLog_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_PurchaseOrderLog_Order ON dbo.PurchaseOrderLog(PurchaseOrderID);
GO

CREATE VIEW dbo.vw_PurchaseOrders
AS
SELECT po.ID, po.Name,
       po.VendorID,        v.Name     AS VendorName,
       po.CreatedByUserID, cu.FullName AS CreatedByUserName,
       po.StatusID,        s.Code     AS StatusCode, s.Name AS StatusName,
       po.AmountUntaxed, po.AmountTax, po.AmountTotal, po.CurrencyCode, po.CreatedAt,
       po.ApprovedAt, po.ApprovedByUserID, au.FullName AS ApprovedByUserName
FROM dbo.PurchaseOrders po
JOIN dbo.Vendors v                ON v.ID  = po.VendorID
JOIN dbo.Users cu                 ON cu.ID = po.CreatedByUserID
JOIN dbo.PurchaseOrderStatuses s  ON s.ID  = po.StatusID
LEFT JOIN dbo.Users au            ON au.ID = po.ApprovedByUserID;
GO
/* 02_SeedData.sql - sample data (fixed IDs are used by the tests) */
USE PurchaseApprovalDb;
GO

INSERT INTO dbo.Roles (ID, Name) VALUES (1, N'Buyer'), (2, N'Manager');

SET IDENTITY_INSERT dbo.Users ON;
INSERT INTO dbo.Users (ID, UserName, FullName, RoleID) VALUES
 (1, N'buyer',    N'Buyer User',     1),   -- Odoo: Purchase: User
 (2, N'admin',    N'Baraa Mardini',  2),   -- Odoo: Purchase: Administrator (group_purchase_manager)
 (3, N'manager2', N'Second Manager', 2);   -- needed to demo the new "no self-approval" rule
SET IDENTITY_INSERT dbo.Users OFF;

SET IDENTITY_INSERT dbo.Vendors ON;
INSERT INTO dbo.Vendors (ID, Name, Email) VALUES
 (1, N'Acme Corporation', N'acme@example.com'),
 (2, N'Ready Mat',        N'readymat@example.com'),
 (3, N'Wood Corner',      N'woodcorner@example.com');
SET IDENTITY_INSERT dbo.Vendors OFF;

SET IDENTITY_INSERT dbo.Products ON;
INSERT INTO dbo.Products (ID, Code, Name, UnitPrice) VALUES
 (1, N'E-COM10', N'Waste Basket',   10.00),
 (2, N'E-COM08', N'Storage Box',    14.00),
 (3, N'E-COM07', N'Electric Heater',800.00);
SET IDENTITY_INSERT dbo.Products OFF;

INSERT INTO dbo.PurchaseOrderStatuses (ID, Code, Name) VALUES
 (1, 'draft',      N'RFQ'),
 (2, 'sent',       N'RFQ Sent'),
 (3, 'to approve', N'To Approve'),
 (4, 'purchase',   N'Purchase Order'),
 (5, 'cancel',     N'Cancelled');

-- Same values as the Odoo trial: two_step, 5000. New rule starts OFF (= baseline behaviour).
INSERT INTO dbo.CompanySettings (ID, CurrencyCode, ApprovalMode, ApprovalThreshold, PreventSelfApproval)
VALUES (1, 'USD', 'two_step', 5000, 0);
GO
/* =====================================================================
   03_StoredProcedures.sql
   Convention (same as SP_xxxPeople): @Message / @ErrorType OUTPUT
   ErrorType: 0 None | 2 NotFound | 4 Conflict | 5 DatabaseError | 8 InvalidState | 9 ValidationError
   NOTE: business rules (who may approve, which status next) live in the C# service
         (ApprovalPolicy). The SPs only persist, validate data and guard concurrency.
   ===================================================================== */
USE PurchaseApprovalDb;
GO

CREATE PROCEDURE [dbo].[SP_GetUserByID]
    @ID int,
    @Message NVARCHAR(250) OUTPUT,
    @ErrorType INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM [Users] WHERE [ID] = @ID)
        BEGIN
            SET @Message = 'User not found.';
            SET @ErrorType = 2;
            RETURN;
        END

        SELECT u.[ID], u.[UserName], u.[FullName], u.[RoleID], r.[Name] AS RoleName, u.[IsActive]
        FROM [Users] u
        JOIN [Roles] r ON r.[ID] = u.[RoleID]
        WHERE u.[ID] = @ID;

        SET @Message = 'User loaded successfully.';
        SET @ErrorType = 0;
    END TRY
    BEGIN CATCH
        SET @Message = ERROR_MESSAGE() + ' | Line: ' + CAST(ERROR_LINE() AS VARCHAR);
        SET @ErrorType = 5;
    END CATCH
END
GO

CREATE PROCEDURE [dbo].[SP_GetCompanySettings]
    @Message NVARCHAR(250) OUTPUT,
    @ErrorType INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM [CompanySettings] WHERE [ID] = 1)
        BEGIN
            SET @Message = 'Company settings row is missing.';
            SET @ErrorType = 2;
            RETURN;
        END

        SELECT [CurrencyCode], [ApprovalMode], [ApprovalThreshold], [PreventSelfApproval]
        FROM [CompanySettings] WHERE [ID] = 1;

        SET @Message = 'Settings loaded successfully.';
        SET @ErrorType = 0;
    END TRY
    BEGIN CATCH
        SET @Message = ERROR_MESSAGE() + ' | Line: ' + CAST(ERROR_LINE() AS VARCHAR);
        SET @ErrorType = 5;
    END CATCH
END
GO

CREATE PROCEDURE [dbo].[SP_UpdateCompanySettings]
    @ApprovalMode varchar(10) = NULL,
    @ApprovalThreshold decimal(18,2) = NULL,
    @PreventSelfApproval bit = NULL,
    @UpdatedByUserID int,
    @Message NVARCHAR(250) OUTPUT,
    @ErrorType INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        IF @ApprovalMode IS NOT NULL AND @ApprovalMode NOT IN ('one_step','two_step')
        BEGIN
            SET @Message = 'ApprovalMode must be one_step or two_step.';
            SET @ErrorType = 9;
            RETURN;
        END
        IF @ApprovalThreshold IS NOT NULL AND @ApprovalThreshold < 0
        BEGIN
            SET @Message = 'ApprovalThreshold cannot be negative.';
            SET @ErrorType = 9;
            RETURN;
        END

        UPDATE [CompanySettings]
        SET [ApprovalMode]        = COALESCE(@ApprovalMode, [ApprovalMode]),
            [ApprovalThreshold]   = COALESCE(@ApprovalThreshold, [ApprovalThreshold]),
            [PreventSelfApproval] = COALESCE(@PreventSelfApproval, [PreventSelfApproval]),
            [UpdatedAt]           = SYSUTCDATETIME(),
            [UpdatedByUserID]     = @UpdatedByUserID
        WHERE [ID] = 1;

        SET @Message = 'Settings updated successfully.';
        SET @ErrorType = 0;

        SELECT [CurrencyCode], [ApprovalMode], [ApprovalThreshold], [PreventSelfApproval]
        FROM [CompanySettings] WHERE [ID] = 1;
    END TRY
    BEGIN CATCH
        SET @Message = ERROR_MESSAGE() + ' | Line: ' + CAST(ERROR_LINE() AS NVARCHAR);
        SET @ErrorType = 5;
    END CATCH
END
GO

/* Creates the order (status = draft) with its lines. Lines come as a JSON array:
   [{"productID":1,"quantity":90,"unitPrice":10.00,"taxRate":15}]  (unitPrice/taxRate optional) */
CREATE PROCEDURE [dbo].[SP_AddPurchaseOrder]
    @VendorID int,
    @CreatedByUserID int,
    @LinesJson nvarchar(MAX),
    @NewID INT OUTPUT,
    @Message NVARCHAR(250) OUTPUT,
    @ErrorType INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @NewID = -1;

    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM [Vendors] WHERE [ID] = @VendorID)
        BEGIN
            SET @Message = 'Vendor not found.';
            SET @ErrorType = 9;
            RETURN;
        END

        IF NOT EXISTS (SELECT 1 FROM [Users] WHERE [ID] = @CreatedByUserID AND [IsActive] = 1)
        BEGIN
            SET @Message = 'Creator user not found or inactive.';
            SET @ErrorType = 9;
            RETURN;
        END

        IF @LinesJson IS NULL OR ISJSON(@LinesJson) <> 1
        BEGIN
            SET @Message = 'Lines must be a valid JSON array.';
            SET @ErrorType = 9;
            RETURN;
        END

        DECLARE @Lines TABLE (
            ProductID int, Found bit, Quantity decimal(18,2), UnitPrice decimal(18,2), TaxRate decimal(5,2));

        INSERT INTO @Lines (ProductID, Found, Quantity, UnitPrice, TaxRate)
        SELECT j.ProductID,
               CASE WHEN p.[ID] IS NULL THEN 0 ELSE 1 END,
               j.Quantity,
               COALESCE(j.UnitPrice, p.[UnitPrice]),
               COALESCE(j.TaxRate, 0)
        FROM OPENJSON(@LinesJson) WITH (
                ProductID int           '$.productID',
                Quantity  decimal(18,2) '$.quantity',
                UnitPrice decimal(18,2) '$.unitPrice',
                TaxRate   decimal(5,2)  '$.taxRate') AS j
        LEFT JOIN [Products] p ON p.[ID] = j.ProductID;

        IF NOT EXISTS (SELECT 1 FROM @Lines)
        BEGIN
            SET @Message = 'At least one order line is required.';
            SET @ErrorType = 9;
            RETURN;
        END
        IF EXISTS (SELECT 1 FROM @Lines WHERE Found = 0)
        BEGIN
            SET @Message = 'One or more products were not found.';
            SET @ErrorType = 9;
            RETURN;
        END
        IF EXISTS (SELECT 1 FROM @Lines
                   WHERE Quantity IS NULL OR Quantity <= 0 OR UnitPrice IS NULL OR UnitPrice < 0
                      OR TaxRate < 0 OR TaxRate > 100)
        BEGIN
            SET @Message = 'Invalid line: quantity must be > 0, price >= 0, tax rate between 0 and 100.';
            SET @ErrorType = 9;
            RETURN;
        END

        DECLARE @Currency char(3) = (SELECT [CurrencyCode] FROM [CompanySettings] WHERE [ID] = 1);
        DECLARE @Seq int;
        DECLARE @OrderID int;

        BEGIN TRANSACTION;

        SET @Seq = NEXT VALUE FOR dbo.PurchaseOrderNumberSeq;

        INSERT INTO [PurchaseOrders] ([Name], [VendorID], [CreatedByUserID], [StatusID], [CurrencyCode])
        VALUES ('P' + RIGHT('00000' + CAST(@Seq AS varchar(10)), 5), @VendorID, @CreatedByUserID, 1, @Currency);

        SET @OrderID = SCOPE_IDENTITY();

        INSERT INTO [PurchaseOrderLines] ([PurchaseOrderID], [ProductID], [Quantity], [UnitPrice], [TaxRate])
        SELECT @OrderID, ProductID, Quantity, UnitPrice, TaxRate FROM @Lines;

        UPDATE o
        SET [AmountUntaxed] = t.U,
            [AmountTax]     = t.T,
            [AmountTotal]   = t.U + t.T
        FROM [PurchaseOrders] o
        CROSS APPLY (SELECT SUM(l.[LineUntaxed]) AS U, SUM(l.[LineTax]) AS T
                     FROM [PurchaseOrderLines] l WHERE l.[PurchaseOrderID] = o.[ID]) t
        WHERE o.[ID] = @OrderID;

        INSERT INTO [PurchaseOrderLog] ([PurchaseOrderID], [Action], [FromStatusID], [ToStatusID], [ActorUserID])
        VALUES (@OrderID, 'create', NULL, 1, @CreatedByUserID);

        COMMIT TRANSACTION;

        SET @NewID = @OrderID;
        SET @Message = 'Purchase order created successfully.';
        SET @ErrorType = 0;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        SET @NewID = -1;
        SET @Message = ERROR_MESSAGE();
        SET @ErrorType = 5;
    END CATCH
END
GO

/* Result sets: 1) header  2) lines  3) history */
CREATE PROCEDURE [dbo].[SP_GetPurchaseOrderByID]
    @ID int,
    @Message NVARCHAR(250) OUTPUT,
    @ErrorType INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM [PurchaseOrders] WHERE [ID] = @ID)
        BEGIN
            SET @Message = 'Purchase order not found.';
            SET @ErrorType = 2;
            RETURN;
        END

        SELECT * FROM [vw_PurchaseOrders] WHERE [ID] = @ID;

        SELECT l.[ID], l.[ProductID], p.[Code] AS ProductCode, p.[Name] AS ProductName,
               l.[Quantity], l.[UnitPrice], l.[TaxRate], l.[LineUntaxed], l.[LineTax],
               (l.[LineUntaxed] + l.[LineTax]) AS LineTotal
        FROM [PurchaseOrderLines] l
        JOIN [Products] p ON p.[ID] = l.[ProductID]
        WHERE l.[PurchaseOrderID] = @ID
        ORDER BY l.[ID];

        SELECT g.[ID], g.[Action], fs.[Code] AS FromStatusCode, ts.[Code] AS ToStatusCode,
               g.[ActorUserID], u.[FullName] AS ActorUserName, g.[CreatedAt]
        FROM [PurchaseOrderLog] g
        LEFT JOIN [PurchaseOrderStatuses] fs ON fs.[ID] = g.[FromStatusID]
        JOIN [PurchaseOrderStatuses] ts      ON ts.[ID] = g.[ToStatusID]
        JOIN [Users] u                       ON u.[ID]  = g.[ActorUserID]
        WHERE g.[PurchaseOrderID] = @ID
        ORDER BY g.[ID];

        SET @Message = 'Purchase order loaded successfully.';
        SET @ErrorType = 0;
    END TRY
    BEGIN CATCH
        SET @Message = ERROR_MESSAGE() + ' | Line: ' + CAST(ERROR_LINE() AS VARCHAR);
        SET @ErrorType = 5;
    END CATCH
END
GO

CREATE PROCEDURE [dbo].[SP_GetAllPurchaseOrders]
    @Status varchar(20) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM [vw_PurchaseOrders]
    WHERE (@Status IS NULL OR [StatusCode] = @Status)
    ORDER BY [ID] DESC;
END
GO

/* Single persistence point for every status change.
   Concurrency guard: the UPDATE only succeeds if the order is STILL in @ExpectedStatusID. */
CREATE PROCEDURE [dbo].[SP_TransitionPurchaseOrder]
    @ID int,
    @ExpectedStatusID int,
    @NewStatusID int,
    @Action varchar(20),
    @ActorUserID int,
    @ApprovedByUserID int = NULL,
    @Message NVARCHAR(250) OUTPUT,
    @ErrorType INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM [PurchaseOrders] WHERE [ID] = @ID)
        BEGIN
            SET @Message = 'Purchase order not found.';
            SET @ErrorType = 2;
            RETURN;
        END

        BEGIN TRANSACTION;

        UPDATE [PurchaseOrders]
        SET [StatusID]         = @NewStatusID,
            [ApprovedAt]       = CASE WHEN @NewStatusID = 4 THEN SYSUTCDATETIME() ELSE [ApprovedAt] END,
            [ApprovedByUserID] = CASE WHEN @NewStatusID = 4 THEN @ApprovedByUserID ELSE [ApprovedByUserID] END
        WHERE [ID] = @ID AND [StatusID] = @ExpectedStatusID;

        IF @@ROWCOUNT = 0
        BEGIN
            ROLLBACK TRANSACTION;
            SET @Message = 'Purchase order status changed meanwhile; action rejected.';
            SET @ErrorType = 8;
            RETURN;
        END

        INSERT INTO [PurchaseOrderLog] ([PurchaseOrderID], [Action], [FromStatusID], [ToStatusID], [ActorUserID])
        VALUES (@ID, @Action, @ExpectedStatusID, @NewStatusID, @ActorUserID);

        COMMIT TRANSACTION;

        SET @Message = 'Status changed successfully.';
        SET @ErrorType = 0;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        SET @Message = ERROR_MESSAGE() + ' | Line: ' + CAST(ERROR_LINE() AS NVARCHAR);
        SET @ErrorType = 5;
    END CATCH
END
GO

-- Add or update the lookup procedures on an existing purchase approval database.
-- Select the desired database before executing this script.

CREATE OR ALTER PROCEDURE dbo.SP_GetAllActiveUsers
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ID, FullName, RoleID FROM dbo.Users WHERE IsActive = 1 ORDER BY ID;
END;
GO

CREATE OR ALTER PROCEDURE dbo.SP_GetAllVendors
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ID, Name FROM dbo.Vendors ORDER BY Name;
END;
GO

CREATE OR ALTER PROCEDURE dbo.SP_GetAllProducts
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ID, Code, Name, UnitPrice FROM dbo.Products ORDER BY Name;
END;
GO

CREATE OR ALTER PROCEDURE dbo.SP_GetPurchaseLookups
AS
BEGIN
    SET NOCOUNT ON;
    EXEC dbo.SP_GetAllActiveUsers;
    EXEC dbo.SP_GetAllVendors;
    EXEC dbo.SP_GetAllProducts;
END;
GO
