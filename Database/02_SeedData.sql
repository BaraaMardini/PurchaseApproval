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
