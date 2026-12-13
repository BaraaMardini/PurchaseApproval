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
