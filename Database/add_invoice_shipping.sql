-- Thêm các cột giao hàng / ghi chú cho hóa đơn (chạy được nhiều lần)
USE PhuKienMayTinhDB;
GO

IF COL_LENGTH('dbo.Invoices', 'IsShipping') IS NULL
    ALTER TABLE dbo.Invoices ADD IsShipping BIT NOT NULL DEFAULT 0;
IF COL_LENGTH('dbo.Invoices', 'ShippingFee') IS NULL
    ALTER TABLE dbo.Invoices ADD ShippingFee DECIMAL(18,2) NOT NULL DEFAULT 0;
IF COL_LENGTH('dbo.Invoices', 'ShippingAddress') IS NULL
    ALTER TABLE dbo.Invoices ADD ShippingAddress NVARCHAR(500) NULL;
IF COL_LENGTH('dbo.Invoices', 'Note') IS NULL
    ALTER TABLE dbo.Invoices ADD Note NVARCHAR(500) NULL;
GO
