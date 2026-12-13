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
