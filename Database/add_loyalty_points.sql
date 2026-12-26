/* =====================================================================
   CẬP NHẬT CSDL — NGHIỆP VỤ TÍCH ĐIỂM / DÙNG ĐIỂM (GIAI ĐOẠN 1)
   Áp dụng cho database được tạo từ Database\database.sql.
   Có thể chạy nhiều lần (kiểm tra tồn tại trước khi ALTER/CREATE).
   ===================================================================== */
SET NOCOUNT ON;
GO

-- 1. Lưu số điểm phát sinh trên từng hóa đơn (snapshot để in và xử lý trả hàng)
IF COL_LENGTH(N'dbo.Invoices', N'PointsEarned') IS NULL
    ALTER TABLE dbo.Invoices ADD PointsEarned int NOT NULL
        CONSTRAINT DF_Invoices_PointsEarned DEFAULT 0;
GO
IF COL_LENGTH(N'dbo.Invoices', N'PointsRedeemed') IS NULL
    ALTER TABLE dbo.Invoices ADD PointsRedeemed int NOT NULL
        CONSTRAINT DF_Invoices_PointsRedeemed DEFAULT 0;
GO
IF COL_LENGTH(N'dbo.Invoices', N'PointsDiscountAmount') IS NULL
    ALTER TABLE dbo.Invoices ADD PointsDiscountAmount decimal(18,2) NOT NULL
        CONSTRAINT DF_Invoices_PointsDiscountAmount DEFAULT 0;
GO

-- 2. Khóa lạc quan cho Customers (chống mất điểm khi 2 hóa đơn cùng chốt)
IF COL_LENGTH(N'dbo.Customers', N'RowVersion') IS NULL
    ALTER TABLE dbo.Customers ADD RowVersion rowversion NOT NULL;
GO

-- 3. Sổ cái biến động điểm
IF OBJECT_ID(N'dbo.CustomerPointTransactions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CustomerPointTransactions
    (
        Id                  int IDENTITY(1,1) PRIMARY KEY,
        CustomerId          int NOT NULL,
        InvoiceId           int NULL,
        Type                int NOT NULL,               -- 0 Earn, 1 Redeem, 2 Manual, 3 Return, 4 Cancel
        PointsDelta         int NOT NULL,
        BalanceAfter        int NOT NULL,
        ReferenceType       nvarchar(60) NULL,          -- "Invoice" / "ReturnRequest" / "Manual"
        ReferenceId         int NULL,
        Note                nvarchar(500) NULL,
        CreatedByUserId     int NULL,
        CreatedAt           datetime2 NOT NULL DEFAULT GETDATE(),

        CONSTRAINT FK_CPT_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(Id) ON DELETE CASCADE,
        CONSTRAINT FK_CPT_Invoices  FOREIGN KEY (InvoiceId)  REFERENCES dbo.Invoices(Id)  ON DELETE SET NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CustomerPointTransactions')
                                            AND name = N'IX_CPT_Customer_Date')
    CREATE INDEX IX_CPT_Customer_Date ON dbo.CustomerPointTransactions(CustomerId, CreatedAt);
GO

-- Chống ghi trùng điểm cho cùng 1 hóa đơn / yêu cầu trả / loại giao dịch
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CustomerPointTransactions')
                                            AND name = N'IX_CPT_Ref_Unique')
    CREATE UNIQUE INDEX IX_CPT_Ref_Unique
        ON dbo.CustomerPointTransactions(ReferenceType, ReferenceId, Type)
        WHERE ReferenceType IS NOT NULL;
GO

PRINT N'Xong: thêm PointsEarned/PointsRedeemed/PointsDiscountAmount, RowVersion và bảng CustomerPointTransactions.';
GO
