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
