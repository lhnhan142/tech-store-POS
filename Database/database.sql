-- ==========================================
-- TẠO CƠ SỞ DỮ LIỆU
-- Chạy được lần đầu và có thể chạy lại an toàn.
-- ==========================================
IF DB_ID(N'PhuKienMayTinhDB') IS NULL
BEGIN
    CREATE DATABASE PhuKienMayTinhDB;
END;
GO

USE PhuKienMayTinhDB;
GO

-- =============================================================
-- Nâng cấp an toàn cho CSDL cũ: tạo cột nếu chưa tồn tại
-- =============================================================
IF OBJECT_ID(N'dbo.Invoices', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Invoices', N'PointsEarned') IS NULL
        ALTER TABLE dbo.Invoices ADD PointsEarned INT NOT NULL CONSTRAINT DF_Invoices_PointsEarned DEFAULT 0;
    IF COL_LENGTH(N'dbo.Invoices', N'PointsRedeemed') IS NULL
        ALTER TABLE dbo.Invoices ADD PointsRedeemed INT NOT NULL CONSTRAINT DF_Invoices_PointsRedeemed DEFAULT 0;
    IF COL_LENGTH(N'dbo.Invoices', N'PointsDiscountAmount') IS NULL
        ALTER TABLE dbo.Invoices ADD PointsDiscountAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_Invoices_PointsDiscountAmount DEFAULT 0;
END;

IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Customers', N'RewardPoints') IS NULL
        ALTER TABLE dbo.Customers ADD RewardPoints INT NOT NULL CONSTRAINT DF_Customers_RewardPoints DEFAULT 0;
    IF COL_LENGTH(N'dbo.Customers', N'RowVersion') IS NULL
        ALTER TABLE dbo.Customers ADD RowVersion ROWVERSION NOT NULL;
END;
GO

-- =============================================================
-- TẠO BẢNG AN TOÀN: chỉ tạo nếu bảng chưa tồn tại
-- =============================================================

-- ==========================================
-- 1. TẠO BẢNG (SCHEMA)
-- ==========================================

-- Bảng Roles (Phân quyền)
IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
CREATE TABLE Roles (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(50) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL
);

-- Bảng Users (Tài khoản/Nhân viên)
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE Users (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Username NVARCHAR(50) NOT NULL,
    PasswordHash NVARCHAR(MAX) NOT NULL,
    FullName NVARCHAR(100) NOT NULL,
    RoleId INT NOT NULL,
    Status INT NOT NULL DEFAULT 0, -- 0: Active, 1: Inactive, 2: Blocked
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL,
    CONSTRAINT FK_Users_Roles FOREIGN KEY (RoleId) REFERENCES Roles(Id)
);

-- Bảng Attendances (Chấm công)
IF OBJECT_ID(N'dbo.Attendances', N'U') IS NULL
CREATE TABLE Attendances (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NOT NULL,
    Date DATETIME2 NOT NULL,
    CheckIn TIME NULL,
    CheckOut TIME NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL,
    CONSTRAINT FK_Attendances_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
);

-- Bảng Categories (Danh mục sản phẩm)
IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL
CREATE TABLE Categories (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL
);

-- Bảng Brands (Thương hiệu)
IF OBJECT_ID(N'dbo.Brands', N'U') IS NULL
CREATE TABLE Brands (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL
);

-- Bảng Products (Sản phẩm)
IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
CREATE TABLE Products (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(200) NOT NULL,
    Barcode NVARCHAR(50) NULL,
    Price DECIMAL(18,2) NOT NULL,
    StockQuantity INT NOT NULL DEFAULT 0,
    ImageUrl NVARCHAR(MAX) NULL,
    CategoryId INT NOT NULL,
    BrandId INT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL,
    CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryId) REFERENCES Categories(Id),
    CONSTRAINT FK_Products_Brands FOREIGN KEY (BrandId) REFERENCES Brands(Id)
);

-- Bảng ProductSpecifications (Thông số kỹ thuật sản phẩm: Socket, DDR4/DDR5, Công suất...)
IF OBJECT_ID(N'dbo.ProductSpecifications', N'U') IS NULL
CREATE TABLE ProductSpecifications (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    ProductId INT NOT NULL,
    Name NVARCHAR(100) NOT NULL,
    Value NVARCHAR(300) NOT NULL,
    Ordering INT NOT NULL DEFAULT 0,
    CONSTRAINT FK_ProductSpecifications_Products FOREIGN KEY (ProductId) REFERENCES Products(Id) ON DELETE CASCADE
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductSpecifications_ProductId' AND object_id = OBJECT_ID('dbo.ProductSpecifications'))
    CREATE INDEX IX_ProductSpecifications_ProductId ON ProductSpecifications(ProductId, Ordering);

-- Bảng Suppliers (Nhà cung cấp)
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
CREATE TABLE Suppliers (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    Phone NVARCHAR(20) NULL,
    Address NVARCHAR(200) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL
);

-- Bảng InventoryReceipts (Phiếu nhập kho)
IF OBJECT_ID(N'dbo.InventoryReceipts', N'U') IS NULL
CREATE TABLE InventoryReceipts (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    SupplierId INT NOT NULL,
    UserId INT NOT NULL,
    ReceiptDate DATETIME2 NOT NULL,
    TotalAmount DECIMAL(18,2) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL,
    CONSTRAINT FK_InventoryReceipts_Suppliers FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id),
    CONSTRAINT FK_InventoryReceipts_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
);

-- Bảng InventoryReceiptDetails (Chi tiết nhập kho)
IF OBJECT_ID(N'dbo.InventoryReceiptDetails', N'U') IS NULL
CREATE TABLE InventoryReceiptDetails (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    ReceiptId INT NOT NULL,
    ProductId INT NOT NULL,
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(18,2) NOT NULL,
    CONSTRAINT FK_InventoryReceiptDetails_Receipts FOREIGN KEY (ReceiptId) REFERENCES InventoryReceipts(Id),
    CONSTRAINT FK_InventoryReceiptDetails_Products FOREIGN KEY (ProductId) REFERENCES Products(Id)
);

-- Bảng StockIssues (Phiếu xuất kho)
IF OBJECT_ID(N'dbo.StockIssues', N'U') IS NULL
CREATE TABLE StockIssues (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NOT NULL,
    IssueDate DATETIME2 NOT NULL,
    Reason NVARCHAR(100) NOT NULL,
    Note NVARCHAR(200) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL,
    CONSTRAINT FK_StockIssues_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
);

-- Bảng StockIssueDetails (Chi tiết xuất kho)
IF OBJECT_ID(N'dbo.StockIssueDetails', N'U') IS NULL
CREATE TABLE StockIssueDetails (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    IssueId INT NOT NULL,
    ProductId INT NOT NULL,
    Quantity INT NOT NULL,
    CONSTRAINT FK_StockIssueDetails_Issues FOREIGN KEY (IssueId) REFERENCES StockIssues(Id) ON DELETE CASCADE,
    CONSTRAINT FK_StockIssueDetails_Products FOREIGN KEY (ProductId) REFERENCES Products(Id)
);

-- Bảng StockTakes (Phiếu kiểm kê)
IF OBJECT_ID(N'dbo.StockTakes', N'U') IS NULL
CREATE TABLE StockTakes (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NOT NULL,
    TakeDate DATETIME2 NOT NULL,
    Note NVARCHAR(200) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL,
    CONSTRAINT FK_StockTakes_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
);

-- Bảng StockTakeDetails (Chi tiết kiểm kê)
IF OBJECT_ID(N'dbo.StockTakeDetails', N'U') IS NULL
CREATE TABLE StockTakeDetails (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StockTakeId INT NOT NULL,
    ProductId INT NOT NULL,
    SystemQuantity INT NOT NULL,
    ActualQuantity INT NOT NULL,
    CONSTRAINT FK_StockTakeDetails_StockTakes FOREIGN KEY (StockTakeId) REFERENCES StockTakes(Id) ON DELETE CASCADE,
    CONSTRAINT FK_StockTakeDetails_Products FOREIGN KEY (ProductId) REFERENCES Products(Id)
);

-- Bảng Customers (Khách hàng)
IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL
CREATE TABLE Customers (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    Phone NVARCHAR(20) NOT NULL,
    RewardPoints INT NOT NULL DEFAULT 0,
    RowVersion ROWVERSION NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL
);

-- Bảng Orders (Hóa đơn bán hàng)
IF OBJECT_ID(N'dbo.Orders', N'U') IS NULL
CREATE TABLE Orders (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NULL,
    UserId INT NOT NULL,
    OrderDate DATETIME2 NOT NULL,
    TotalAmount DECIMAL(18,2) NOT NULL,
    DiscountAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
    Status INT NOT NULL DEFAULT 0, -- 0: Pending, 1: Completed, 2: Cancelled, 3: Returned
    PaymentMethod INT NOT NULL DEFAULT 0, -- 0: Cash, 1: Transfer, 2: Card
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME2 NULL,
    CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(Id),
    CONSTRAINT FK_Orders_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE NO ACTION
);

-- Bảng OrderDetails (Chi tiết hóa đơn)
IF OBJECT_ID(N'dbo.OrderDetails', N'U') IS NULL
CREATE TABLE OrderDetails (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    OrderId INT NOT NULL,
    ProductId INT NOT NULL,
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(18,2) NOT NULL,
    CONSTRAINT FK_OrderDetails_Orders FOREIGN KEY (OrderId) REFERENCES Orders(Id),
    CONSTRAINT FK_OrderDetails_Products FOREIGN KEY (ProductId) REFERENCES Products(Id)
);
GO

-- ==========================================
-- 2. CHÈN DỮ LIỆU MẪU (MOCK DATA)
-- ==========================================

-- Thêm Quyền (không tạo trùng khi chạy lại script)
IF NOT EXISTS (SELECT 1 FROM Roles WHERE Name = N'Admin') INSERT INTO Roles (Name) VALUES (N'Admin');
IF NOT EXISTS (SELECT 1 FROM Roles WHERE Name = N'Quản lý') INSERT INTO Roles (Name) VALUES (N'Quản lý');
IF NOT EXISTS (SELECT 1 FROM Roles WHERE Name = N'Nhân viên bán hàng') INSERT INTO Roles (Name) VALUES (N'Nhân viên bán hàng');
IF NOT EXISTS (SELECT 1 FROM Roles WHERE Name = N'Nhân viên kho') INSERT INTO Roles (Name) VALUES (N'Nhân viên kho');

-- Thêm Tài khoản (không tạo trùng khi chạy lại script)
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'admin') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('admin', '123456', N'Quản trị viên', 1, 0);
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'quanly1') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('quanly1', '123456', N'Trần Văn Quản', 2, 0);
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'banhang1') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('banhang1', '123456', N'Nguyễn Thị Bán', 3, 0);
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'banhang2') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('banhang2', '123456', N'Lê Bán Hàng', 3, 0);
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'kho1') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('kho1', '123456', N'Phạm Văn Kho', 4, 0);
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'banhang3') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('banhang3', '123456', N'Phạm Hoàng Long', 3, 0);
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'banhang4') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('banhang4', '123456', N'Đỗ Thị Mai', 3, 0);
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'kho2') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('kho2', '123456', N'Vũ Ngọc Tuấn', 4, 0);
IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'kho3') INSERT INTO Users (Username, PasswordHash, FullName, RoleId, Status) VALUES ('kho3', '123456', N'Bùi Thanh Sơn', 4, 1);

-- Thêm Danh mục (chạy lại script sẽ không tạo danh mục trùng)
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Name = N'Chuột máy tính') INSERT INTO Categories (Name) VALUES (N'Chuột máy tính');
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Name = N'Bàn phím') INSERT INTO Categories (Name) VALUES (N'Bàn phím');
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Name = N'Tai nghe') INSERT INTO Categories (Name) VALUES (N'Tai nghe');
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Name = N'Màn hình') INSERT INTO Categories (Name) VALUES (N'Màn hình');
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Name = N'Lót chuột') INSERT INTO Categories (Name) VALUES (N'Lót chuột');
-- RAM/Ổ cứng và Vỏ case/Tản nhiệt do seed_web_linhkien.sql tạo (danh mục chi tiết hơn)
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Name = N'Balo & Túi chống sốc') INSERT INTO Categories (Name) VALUES (N'Balo & Túi chống sốc');
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Name = N'Webcam & Microphone') INSERT INTO Categories (Name) VALUES (N'Webcam & Microphone');
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Name = N'Ghế & Bàn Gaming') INSERT INTO Categories (Name) VALUES (N'Ghế & Bàn Gaming');

-- Thêm Thương hiệu (không tạo trùng khi chạy lại script)
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'Logitech') INSERT INTO Brands (Name) VALUES (N'Logitech');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'Razer') INSERT INTO Brands (Name) VALUES (N'Razer');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'Akko') INSERT INTO Brands (Name) VALUES (N'Akko');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'DareU') INSERT INTO Brands (Name) VALUES (N'DareU');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'HyperX') INSERT INTO Brands (Name) VALUES (N'HyperX');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'Sony') INSERT INTO Brands (Name) VALUES (N'Sony');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'LG') INSERT INTO Brands (Name) VALUES (N'LG');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'Corsair') INSERT INTO Brands (Name) VALUES (N'Corsair');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'Samsung') INSERT INTO Brands (Name) VALUES (N'Samsung');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'Targus') INSERT INTO Brands (Name) VALUES (N'Targus');
IF NOT EXISTS (SELECT 1 FROM Brands WHERE Name = N'DXRacer') INSERT INTO Brands (Name) VALUES (N'DXRacer');

-- Thêm Sản phẩm (không tạo trùng khi chạy lại script)
-- Danh mục lấy theo tên, không gán cứng Id: Id tự tăng có thể lệch giữa các máy
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456789') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Chuột Logitech G102', '880123456789', 390000, 50, 'g102.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Chuột máy tính'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456790') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Chuột Razer DeathAdder Essential', '880123456790', 550000, 30, 'razer_da.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Chuột máy tính'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456791') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Bàn phím cơ Akko 3087', '880123456791', 1200000, 20, 'akko3087.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Bàn phím'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456792') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Bàn phím DareU EK810', '880123456792', 600000, 45, 'dareu.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Bàn phím'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456793') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Tai nghe HyperX Cloud II', '880123456793', 1800000, 15, 'hyperx.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Tai nghe'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456794') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Tai nghe Sony WH-1000XM4', '880123456794', 6500000, 10, 'sony.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Tai nghe'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456795') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Màn hình LG 24MP60G', '880123456795', 3200000, 25, 'lg24.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Màn hình'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456796') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Lót chuột Corsair MM300', '880123456796', 350000, 100, 'corsair.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Lót chuột'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456801') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Chuột không dây Logitech MX Master 3S', '880123456801', 2500000, 15, 'mxmaster3s.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Chuột máy tính'));
-- RAM/SSD có trong seed_web_linhkien.sql với danh mục riêng, không seed lại ở đây
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456815') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Balo Laptop Targus 15.6 inch', '880123456815', 750000, 60, 'balo.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Balo & Túi chống sốc'));
IF NOT EXISTS (SELECT 1 FROM Products WHERE Barcode = '880123456818') INSERT INTO Products (Name, Barcode, Price, StockQuantity, ImageUrl, CategoryId) VALUES (N'Ghế Gaming DXRacer Master Series', '880123456818', 8500000, 5, 'dxracer.jpg', (SELECT MIN(Id) FROM Categories WHERE Name = N'Ghế & Bàn Gaming'));

-- Gán BrandId cho sản phẩm (luôn lấy Id nhỏ nhất nếu tên thương hiệu bị trùng)
UPDATE p SET BrandId = b.MinId
FROM Products p
JOIN (SELECT Name, MIN(Id) MinId FROM Brands GROUP BY Name) b
  ON p.Name LIKE N'%' + b.Name + N'%';

-- Thêm Nhà cung cấp (không tạo trùng khi chạy lại script)
IF NOT EXISTS (SELECT 1 FROM Suppliers WHERE Name = N'Công ty TNHH Logitech Việt Nam') INSERT INTO Suppliers (Name, Phone, Address) VALUES (N'Công ty TNHH Logitech Việt Nam', '0283123456', N'Quận 1, TP.HCM');
IF NOT EXISTS (SELECT 1 FROM Suppliers WHERE Name = N'Đại lý Phân phối Razer') INSERT INTO Suppliers (Name, Phone, Address) VALUES (N'Đại lý Phân phối Razer', '0909123456', N'Quận 3, TP.HCM');
IF NOT EXISTS (SELECT 1 FROM Suppliers WHERE Name = N'Công ty TNHH Máy tính Phong Vũ') INSERT INTO Suppliers (Name, Phone, Address) VALUES (N'Công ty TNHH Máy tính Phong Vũ', '18006868', N'Quận 3, TP.HCM');
IF NOT EXISTS (SELECT 1 FROM Suppliers WHERE Name = N'GearVN Cung ứng sỉ') INSERT INTO Suppliers (Name, Phone, Address) VALUES (N'GearVN Cung ứng sỉ', '18006975', N'Tân Bình, TP.HCM');

-- Thêm Khách hàng (không tạo trùng khi chạy lại script; Id=4 là Khách lẻ hardcode trong POS)
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0901000001') INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Nguyễn Văn A', '0901000001', 150);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0901000002') INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Trần Thị B', '0901000002', 50);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0912345671') INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Đinh Công Thành', '0912345671', 1200);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0000000000') INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Khách Lẻ (Vãng lai)', '0000000000', 0);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0912345677') INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Trịnh Công Sơn', '0912345677', 1500);

-- Thêm Phiếu nhập kho và chi tiết (chỉ khi bảng còn trống, nên chạy lại script không bị nhân đôi).
-- Sản phẩm, nhà cung cấp, người lập lấy theo mã vạch / tên / username thay vì gán cứng Id.
IF NOT EXISTS (SELECT 1 FROM InventoryReceipts)
BEGIN
    DECLARE @kho1 INT = (SELECT Id FROM Users WHERE Username = 'kho1');
    DECLARE @kho2 INT = (SELECT Id FROM Users WHERE Username = 'kho2');
    DECLARE @r1 INT, @r2 INT, @r3 INT;

    INSERT INTO InventoryReceipts (SupplierId, UserId, ReceiptDate, TotalAmount)
    SELECT Id, @kho1, GETDATE(), 19500000 FROM Suppliers WHERE Name = N'Công ty TNHH Logitech Việt Nam';
    SET @r1 = CASE WHEN @@ROWCOUNT = 1 THEN SCOPE_IDENTITY() END;

    INSERT INTO InventoryReceipts (SupplierId, UserId, ReceiptDate, TotalAmount)
    SELECT Id, @kho1, DATEADD(day, -1, GETDATE()), 35000000 FROM Suppliers WHERE Name = N'Công ty TNHH Máy tính Phong Vũ';
    SET @r2 = CASE WHEN @@ROWCOUNT = 1 THEN SCOPE_IDENTITY() END;

    INSERT INTO InventoryReceipts (SupplierId, UserId, ReceiptDate, TotalAmount)
    SELECT Id, @kho2, DATEADD(day, -2, GETDATE()), 85000000 FROM Suppliers WHERE Name = N'GearVN Cung ứng sỉ';
    SET @r3 = CASE WHEN @@ROWCOUNT = 1 THEN SCOPE_IDENTITY() END;

    -- Chi tiết nhập kho (tổng từng phiếu khớp TotalAmount ở trên)
    INSERT INTO InventoryReceiptDetails (ReceiptId, ProductId, Quantity, UnitPrice)
    SELECT v.ReceiptId, p.Id, v.Quantity, v.UnitPrice
    FROM (VALUES
        (@r1, '880123456789', 50, 390000),    -- Chuột Logitech G102: 19.500.000
        (@r2, '880123456794', 5,  5000000),   -- Tai nghe Sony WH-1000XM4: 25.000.000
        (@r2, '880123456795', 4,  2500000),   -- Màn hình LG 24MP60G: 10.000.000
        (@r3, '880123456818', 10, 8500000)    -- Ghế DXRacer: 85.000.000
    ) AS v(ReceiptId, Barcode, Quantity, UnitPrice)
    JOIN Products p ON p.Barcode = v.Barcode
    WHERE v.ReceiptId IS NOT NULL;
END;

-- Thêm Đơn hàng mẫu (Orders, bảng phiên bản đầu) và chi tiết, chỉ khi bảng còn trống.
IF NOT EXISTS (SELECT 1 FROM Orders)
BEGIN
    DECLARE @bh1 INT = (SELECT Id FROM Users WHERE Username = 'banhang1');
    DECLARE @bh3 INT = (SELECT Id FROM Users WHERE Username = 'banhang3');
    DECLARE @bh4 INT = (SELECT Id FROM Users WHERE Username = 'banhang4');
    DECLARE @ordered TABLE (Seq INT, OrderId INT);

    -- Seq dùng để nối đơn với chi tiết bên dưới; khách hàng lấy theo số điện thoại.
    MERGE INTO Orders AS t
    USING (
        SELECT v.Seq, cu.CustomerId, v.UserId, v.OrderDate, v.TotalAmount, v.DiscountAmount, v.Status, v.PaymentMethod
        FROM (VALUES
        (1, '0901000001', @bh1, GETDATE(),                     1590000, 0,      1, 0),
        (2, '0912345671', @bh1, GETDATE(),                     3400000, 0,      1, 1),
        (3, '0000000000', @bh3, GETDATE(),                     2500000, 100000, 1, 2),
        (4, '0000000000', @bh1, DATEADD(day, -1, GETDATE()),   750000,  0,      1, 0),
        (5, '0901000002', @bh3, DATEADD(day, -1, GETDATE()),   6200000, 200000, 1, 1),
        (6, '0912345677', @bh4, GETDATE(),                     1990000, 0,      0, 1),
        (7, '0901000001', @bh1, DATEADD(day, -2, GETDATE()),   1450000, 0,      2, 0),
        (8, '0912345671', @bh3, DATEADD(day, -3, GETDATE()),   1650000, 0,      3, 2)
    ) AS v(Seq, Phone, UserId, OrderDate, TotalAmount, DiscountAmount, Status, PaymentMethod)
    OUTER APPLY (SELECT MIN(c.Id) AS CustomerId FROM Customers c WHERE c.Phone = v.Phone) AS cu
    ) AS s
    ON 1 = 0
    WHEN NOT MATCHED THEN
        INSERT (CustomerId, UserId, OrderDate, TotalAmount, DiscountAmount, Status, PaymentMethod)
        VALUES (s.CustomerId, s.UserId, s.OrderDate, s.TotalAmount, s.DiscountAmount, s.Status, s.PaymentMethod)
    OUTPUT s.Seq, inserted.Id INTO @ordered (Seq, OrderId);

    -- Chi tiết hóa đơn bán hàng (sản phẩm lấy theo mã vạch)
    INSERT INTO OrderDetails (OrderId, ProductId, Quantity, UnitPrice)
    SELECT o.OrderId, p.Id, v.Quantity, v.UnitPrice
    FROM (VALUES
        (1, '880123456789', 1, 390000),    -- Chuột Logitech G102
        (1, '880123456791', 1, 1200000),   -- Bàn phím cơ Akko 3087
        (2, '880123456795', 1, 3400000),   -- Màn hình LG 24MP60G
        (3, '880123456801', 1, 2500000),   -- Chuột Logitech MX Master 3S
        (4, '880123456796', 2, 350000),    -- Lót chuột Corsair MM300
        (5, '880123456794', 1, 6200000),   -- Tai nghe Sony WH-1000XM4
        (6, '880123456792', 1, 1990000),   -- Bàn phím DareU EK810
        (7, '880123456793', 1, 1450000),   -- Tai nghe HyperX Cloud II
        (8, '880123456790', 3, 550000)     -- Chuột Razer DeathAdder Essential
    ) AS v(Seq, Barcode, Quantity, UnitPrice)
    JOIN @ordered o ON o.Seq = v.Seq
    JOIN Products p ON p.Barcode = v.Barcode;
END;
GO


-- =====================================================================
-- 3. MODULE QUẢN LÝ HÓA ĐƠN & ĐỔI TRẢ (INVOICES & RETURNS)
-- =====================================================================

-- Bảng ReturnPolicies (Chính sách đổi trả cấu hình được)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ReturnPolicies')
BEGIN
    CREATE TABLE ReturnPolicies (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        ReturnWindowDays INT NOT NULL DEFAULT 7,
        ApprovalThresholdAmount DECIMAL(15,2) NOT NULL DEFAULT 5000000.00,
        IsActive BIT NOT NULL DEFAULT 1,
        UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        UpdatedByUserId INT NULL,
        CONSTRAINT FK_ReturnPolicies_Users FOREIGN KEY (UpdatedByUserId) REFERENCES Users(Id) ON DELETE SET NULL
    );

    INSERT INTO ReturnPolicies (ReturnWindowDays, ApprovalThresholdAmount, IsActive)
    VALUES (7, 5000000.00, 1);
END;

-- Bảng Invoices (Hóa đơn bán lẻ & đổi hàng)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Invoices')
BEGIN
    CREATE TABLE Invoices (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        InvoiceNo NVARCHAR(50) NOT NULL UNIQUE,
        OrderId INT NULL,
        CustomerId INT NULL,
        CreatedByUserId INT NOT NULL,
        Status NVARCHAR(30) NOT NULL,
        Type NVARCHAR(30) NOT NULL,
        ParentInvoiceId INT NULL,
        SubTotal DECIMAL(15,2) NOT NULL DEFAULT 0,
        DiscountAmount DECIMAL(15,2) NOT NULL DEFAULT 0,
        TotalAmount DECIMAL(15,2) NOT NULL DEFAULT 0,
        PointsEarned INT NOT NULL DEFAULT 0,
        PointsRedeemed INT NOT NULL DEFAULT 0,
        PointsDiscountAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
        IsShipping BIT NOT NULL DEFAULT 0,
        ShippingFee DECIMAL(18,2) NOT NULL DEFAULT 0,
        ShippingAddress NVARCHAR(500) NULL,
        Note NVARCHAR(500) NULL,
        CancelReason NVARCHAR(500) NULL,
        CancelledAt DATETIME2 NULL,
        CancelledByUserId INT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        RowVersion ROWVERSION NOT NULL,
        CONSTRAINT FK_Invoices_Orders FOREIGN KEY (OrderId) REFERENCES Orders(Id) ON DELETE SET NULL,
        CONSTRAINT FK_Invoices_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE SET NULL,
        CONSTRAINT FK_Invoices_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id),
        CONSTRAINT FK_Invoices_CancelledByUser FOREIGN KEY (CancelledByUserId) REFERENCES Users(Id),
        CONSTRAINT FK_Invoices_ParentInvoice FOREIGN KEY (ParentInvoiceId) REFERENCES Invoices(Id)
    );

    CREATE INDEX IX_Invoices_CreatedAt ON Invoices(CreatedAt);
    CREATE INDEX IX_Invoices_CustomerId ON Invoices(CustomerId);
    CREATE INDEX IX_Invoices_Status ON Invoices(Status);
END;

-- Bảng sổ cái biến động điểm thưởng
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CustomerPointTransactions')
BEGIN
    CREATE TABLE CustomerPointTransactions (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        CustomerId INT NOT NULL,
        InvoiceId INT NULL,
        Type INT NOT NULL,
        PointsDelta INT NOT NULL,
        BalanceAfter INT NOT NULL,
        ReferenceType NVARCHAR(60) NULL,
        ReferenceId INT NULL,
        Note NVARCHAR(500) NULL,
        CreatedByUserId INT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_CustomerPointTransactions_Customers
            FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE CASCADE,
        CONSTRAINT FK_CustomerPointTransactions_Invoices
            FOREIGN KEY (InvoiceId) REFERENCES Invoices(Id) ON DELETE SET NULL
    );

    CREATE INDEX IX_CustomerPointTransactions_CustomerId_CreatedAt
        ON CustomerPointTransactions(CustomerId, CreatedAt);
    CREATE INDEX IX_CustomerPointTransactions_InvoiceId
        ON CustomerPointTransactions(InvoiceId);
    CREATE UNIQUE INDEX IX_CustomerPointTransactions_Reference_Unique
        ON CustomerPointTransactions(ReferenceType, ReferenceId, Type)
        WHERE ReferenceType IS NOT NULL;
END;

-- Bảng InvoiceItems (Chi tiết dòng hàng trong hóa đơn)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InvoiceItems')
BEGIN
    CREATE TABLE InvoiceItems (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        InvoiceId INT NOT NULL,
        ProductId INT NOT NULL,
        ProductName NVARCHAR(250) NOT NULL,
        Qty INT NOT NULL,
        UnitPrice DECIMAL(15,2) NOT NULL,
        DiscountAlloc DECIMAL(15,2) NOT NULL DEFAULT 0,
        LineTotal DECIMAL(15,2) NOT NULL,
        ReturnedQty INT NOT NULL DEFAULT 0,
        IsReturnable BIT NOT NULL DEFAULT 1,
        RowVersion ROWVERSION NOT NULL,
        CONSTRAINT CK_InvoiceItem_ReturnedQty CHECK (ReturnedQty <= Qty),
        CONSTRAINT FK_InvoiceItems_Invoices FOREIGN KEY (InvoiceId) REFERENCES Invoices(Id) ON DELETE CASCADE,
        CONSTRAINT FK_InvoiceItems_Products FOREIGN KEY (ProductId) REFERENCES Products(Id)
    );
END;

-- Bảng InvoicePayments (Bản ghi thanh toán hóa đơn)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InvoicePayments')
BEGIN
    CREATE TABLE InvoicePayments (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        InvoiceId INT NOT NULL,
        Method NVARCHAR(30) NOT NULL,
        Amount DECIMAL(15,2) NOT NULL,
        TransactionCode NVARCHAR(100) NULL,
        Note NVARCHAR(500) NULL,
        PaidAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_InvoicePayments_Invoices FOREIGN KEY (InvoiceId) REFERENCES Invoices(Id) ON DELETE CASCADE
    );
END;

-- Bảng ReturnRequests (Yêu cầu đổi trả hàng)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ReturnRequests')
BEGIN
    CREATE TABLE ReturnRequests (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        RequestNo NVARCHAR(50) NOT NULL UNIQUE,
        InvoiceId INT NOT NULL,
        Type NVARCHAR(30) NOT NULL,
        Channel NVARCHAR(30) NOT NULL,
        Status NVARCHAR(30) NOT NULL,
        ReasonCode NVARCHAR(50) NULL,
        ReasonNote NVARCHAR(500) NULL,
        TotalRefund DECIMAL(15,2) NOT NULL DEFAULT 0,
        ExchangeInvoiceId INT NULL,
        CreatedByUserId INT NOT NULL,
        ApprovedByUserId INT NULL,
        ApprovedAt DATETIME2 NULL,
        ReceivedByUserId INT NULL,
        ReceivedAt DATETIME2 NULL,
        RejectReason NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        RowVersion ROWVERSION NOT NULL,
        CONSTRAINT FK_ReturnRequests_Invoices FOREIGN KEY (InvoiceId) REFERENCES Invoices(Id) ON DELETE CASCADE,
        CONSTRAINT FK_ReturnRequests_ExchangeInvoice FOREIGN KEY (ExchangeInvoiceId) REFERENCES Invoices(Id),
        CONSTRAINT FK_ReturnRequests_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id),
        CONSTRAINT FK_ReturnRequests_ApprovedByUser FOREIGN KEY (ApprovedByUserId) REFERENCES Users(Id),
        CONSTRAINT FK_ReturnRequests_ReceivedByUser FOREIGN KEY (ReceivedByUserId) REFERENCES Users(Id)
    );

    CREATE INDEX IX_ReturnRequests_InvoiceId ON ReturnRequests(InvoiceId);
    CREATE INDEX IX_ReturnRequests_Status ON ReturnRequests(Status);
    CREATE INDEX IX_ReturnRequests_CreatedAt ON ReturnRequests(CreatedAt);
END;

-- Bảng ReturnItems (Chi tiết sản phẩm yêu cầu đổi trả)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ReturnItems')
BEGIN
    CREATE TABLE ReturnItems (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        ReturnRequestId INT NOT NULL,
        InvoiceItemId INT NOT NULL,
        ProductId INT NOT NULL,
        Qty INT NOT NULL,
        Condition NVARCHAR(30) NOT NULL,
        Restock BIT NOT NULL DEFAULT 1,
        RefundAmount DECIMAL(15,2) NOT NULL DEFAULT 0,
        CONSTRAINT FK_ReturnItems_ReturnRequests FOREIGN KEY (ReturnRequestId) REFERENCES ReturnRequests(Id) ON DELETE CASCADE,
        CONSTRAINT FK_ReturnItems_InvoiceItems FOREIGN KEY (InvoiceItemId) REFERENCES InvoiceItems(Id),
        CONSTRAINT FK_ReturnItems_Products FOREIGN KEY (ProductId) REFERENCES Products(Id)
    );
END;

-- Bảng ReturnAttachments (File/Ảnh đính kèm yêu cầu)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ReturnAttachments')
BEGIN
    CREATE TABLE ReturnAttachments (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        ReturnRequestId INT NOT NULL,
        FilePath NVARCHAR(MAX) NOT NULL,
        FileName NVARCHAR(255) NOT NULL,
        UploadedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_ReturnAttachments_ReturnRequests FOREIGN KEY (ReturnRequestId) REFERENCES ReturnRequests(Id) ON DELETE CASCADE
    );
END;

-- Bảng Refunds (Bản ghi hoàn tiền)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Refunds')
BEGIN
    CREATE TABLE Refunds (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        ReturnRequestId INT NOT NULL,
        InvoicePaymentId INT NULL,
        Method NVARCHAR(30) NOT NULL,
        Amount DECIMAL(15,2) NOT NULL,
        RefundedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        ProcessedByUserId INT NOT NULL,
        Note NVARCHAR(500) NULL,
        CONSTRAINT FK_Refunds_ReturnRequests FOREIGN KEY (ReturnRequestId) REFERENCES ReturnRequests(Id) ON DELETE CASCADE,
        CONSTRAINT FK_Refunds_InvoicePayments FOREIGN KEY (InvoicePaymentId) REFERENCES InvoicePayments(Id),
        CONSTRAINT FK_Refunds_Users FOREIGN KEY (ProcessedByUserId) REFERENCES Users(Id)
    );
END;

-- Bảng StockMovements (Sổ theo dõi biến động kho)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StockMovements')
BEGIN
    CREATE TABLE StockMovements (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        ProductId INT NOT NULL,
        MovementType NVARCHAR(30) NOT NULL,
        Quantity INT NOT NULL,
        UnitPrice DECIMAL(15,2) NOT NULL DEFAULT 0,
        ReferenceType NVARCHAR(50) NOT NULL,
        ReferenceId INT NOT NULL,
        Note NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CreatedByUserId INT NOT NULL,
        CONSTRAINT FK_StockMovements_Products FOREIGN KEY (ProductId) REFERENCES Products(Id),
        CONSTRAINT FK_StockMovements_Users FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id)
    );

    CREATE INDEX IX_StockMovements_ProductId ON StockMovements(ProductId);
    CREATE INDEX IX_StockMovements_MovementType ON StockMovements(MovementType);
    CREATE INDEX IX_StockMovements_CreatedAt ON StockMovements(CreatedAt);
    CREATE INDEX IX_StockMovements_Reference ON StockMovements(ReferenceType, ReferenceId);
END;

-- Bảng AuditLogs (Nhật ký kiểm toán thao tác)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AuditLogs')
BEGIN
    CREATE TABLE AuditLogs (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        Action NVARCHAR(50) NOT NULL,
        EntityType NVARCHAR(100) NOT NULL,
        EntityId INT NOT NULL,
        OldValues NVARCHAR(MAX) NULL,
        NewValues NVARCHAR(MAX) NULL,
        UserId INT NOT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_AuditLogs_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
    );

    CREATE INDEX IX_AuditLogs_Entity ON AuditLogs(EntityType, EntityId);
    CREATE INDEX IX_AuditLogs_CreatedAt ON AuditLogs(CreatedAt);
END;

-- Dữ liệu mẫu ban đầu cho Hóa đơn (Invoices & InvoiceItems)
IF NOT EXISTS (SELECT * FROM Invoices WHERE InvoiceNo = 'HD-2026-0001')
BEGIN
    INSERT INTO Invoices (InvoiceNo, OrderId, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount, CreatedAt)
    VALUES 
    ('HD-2026-0001', 1, 1, 3, 'Paid', 'Sale', 1590000, 0, 1590000, DATEADD(day, -2, GETDATE())),
    ('HD-2026-0002', 2, 3, 3, 'Paid', 'Sale', 3200000, 0, 3200000, DATEADD(day, -1, GETDATE())),
    ('HD-2026-0003', 3, 4, 6, 'Paid', 'Sale', 2500000, 100000, 2400000, GETDATE());

    -- Tra Id theo số hóa đơn / mã vạch thay vì gán cứng 1, 2, 9, 11:
    -- Id tự tăng có thể lệch, và SSD 980 PRO chỉ có sau khi chạy seed_web_linhkien.sql
    -- (gán cứng từng làm lỗi khóa ngoại, khiến hóa đơn mẫu không có dòng hàng nào).
    DECLARE @hd1 INT = (SELECT Id FROM Invoices WHERE InvoiceNo = 'HD-2026-0001');
    DECLARE @hd2 INT = (SELECT Id FROM Invoices WHERE InvoiceNo = 'HD-2026-0002');
    DECLARE @hd3 INT = (SELECT Id FROM Invoices WHERE InvoiceNo = 'HD-2026-0003');

    INSERT INTO InvoiceItems (InvoiceId, ProductId, ProductName, Qty, UnitPrice, DiscountAlloc, LineTotal, ReturnedQty, IsReturnable)
    SELECT v.InvoiceId, p.Id, p.Name, v.Qty, v.UnitPrice, v.DiscountAlloc, v.LineTotal, 0, 1
    FROM (VALUES
        (@hd1, '880123456789', 1, 390000,  0,      390000),   -- Chuột Logitech G102
        (@hd1, '880123456791', 1, 1200000, 0,      1200000),  -- Bàn phím cơ Akko 3087
        (@hd2, '880123456795', 1, 3200000, 0,      3200000),  -- Màn hình LG 24MP60G
        (@hd3, '880123456801', 1, 2500000, 100000, 2400000)   -- Chuột Logitech MX Master 3S
    ) AS v(InvoiceId, Barcode, Qty, UnitPrice, DiscountAlloc, LineTotal)
    JOIN Products p ON p.Barcode = v.Barcode;

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    VALUES
    (@hd1, 'Cash', 1590000, DATEADD(day, -2, GETDATE())),
    (@hd2, 'Card', 3200000, DATEADD(day, -1, GETDATE())),
    (@hd3, 'Transfer', 2400000, GETDATE());
END;
GO

-- =====================================================================
-- 4. MODULE QUẢN LÝ NHÂN SỰ, CHẤM CÔNG & TÍNH LƯƠNG (MODULE 8 & 9)
-- =====================================================================

-- Bảng Employees (Hồ sơ nhân viên)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Employees')
BEGIN
    CREATE TABLE Employees (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        EmployeeCode NVARCHAR(20) NOT NULL UNIQUE,
        FullName NVARCHAR(100) NOT NULL,
        DateOfBirth DATETIME2 NULL,
        Gender NVARCHAR(10) NULL,
        PhoneNumber NVARCHAR(20) NULL,
        Email NVARCHAR(100) NULL,
        Address NVARCHAR(250) NULL,
        Position NVARCHAR(50) NOT NULL,
        HireDate DATETIME2 NOT NULL DEFAULT GETDATE(),
        BaseSalary DECIMAL(18,2) NOT NULL DEFAULT 0,
        Allowance DECIMAL(18,2) NOT NULL DEFAULT 0,
        Status INT NOT NULL DEFAULT 0, -- 0: Active, 1: OnLeave, 2: Resigned
        UserId INT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        UpdatedAt DATETIME2 NULL,
        CONSTRAINT FK_Employees_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE SET NULL
    );

    CREATE INDEX IX_Employees_EmployeeCode ON Employees(EmployeeCode);
    CREATE INDEX IX_Employees_Position ON Employees(Position);
    CREATE INDEX IX_Employees_Status ON Employees(Status);
END;
GO

-- Cập nhật cấu trúc bảng Attendances nếu chưa có các trường mở rộng
IF COL_LENGTH('Attendances', 'EmployeeId') IS NULL
BEGIN
    ALTER TABLE Attendances ADD EmployeeId INT NULL;
    ALTER TABLE Attendances ADD HoursWorked DECIMAL(5,2) NOT NULL DEFAULT 0;
    ALTER TABLE Attendances ADD OvertimeHours DECIMAL(5,2) NOT NULL DEFAULT 0;
    ALTER TABLE Attendances ADD Status INT NOT NULL DEFAULT 0; -- 0: Present, 1: Late, 2: EarlyLeave, 3: Overtime, 4: Absent
    ALTER TABLE Attendances ADD Note NVARCHAR(250) NULL;
    ALTER TABLE Attendances ADD CONSTRAINT FK_Attendances_Employees FOREIGN KEY (EmployeeId) REFERENCES Employees(Id);
END;
GO

-- Bảng Payrolls (Bảng lương tháng)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Payrolls')
BEGIN
    CREATE TABLE Payrolls (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        PayrollCode NVARCHAR(30) NOT NULL UNIQUE,
        Month INT NOT NULL,
        Year INT NOT NULL,
        StandardWorkDays INT NOT NULL DEFAULT 26,
        TotalGrossAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
        TotalNetAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
        TotalEmployees INT NOT NULL DEFAULT 0,
        Status INT NOT NULL DEFAULT 0, -- 0: Draft, 1: Finalized
        Note NVARCHAR(250) NULL,
        CreatedByUserId INT NOT NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedByUserId INT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        UpdatedAt DATETIME2 NULL,
        CONSTRAINT FK_Payrolls_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id),
        CONSTRAINT FK_Payrolls_FinalizedByUser FOREIGN KEY (FinalizedByUserId) REFERENCES Users(Id),
        CONSTRAINT UQ_Payrolls_Month_Year UNIQUE (Month, Year)
    );
END;
GO

-- Bảng PayrollDetails (Chi tiết lương nhân viên)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PayrollDetails')
BEGIN
    CREATE TABLE PayrollDetails (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        PayrollId INT NOT NULL,
        EmployeeId INT NOT NULL,
        EmployeeCode NVARCHAR(20) NOT NULL,
        EmployeeName NVARCHAR(100) NOT NULL,
        Position NVARCHAR(50) NOT NULL,
        BaseSalary DECIMAL(18,2) NOT NULL,
        StandardWorkDays INT NOT NULL DEFAULT 26,
        ActualWorkDays DECIMAL(5,2) NOT NULL DEFAULT 0,
        TotalHoursWorked DECIMAL(6,2) NOT NULL DEFAULT 0,
        OvertimeHours DECIMAL(5,2) NOT NULL DEFAULT 0,
        SalaryByWorkDays DECIMAL(18,2) NOT NULL DEFAULT 0,
        OvertimePay DECIMAL(18,2) NOT NULL DEFAULT 0,
        Allowance DECIMAL(18,2) NOT NULL DEFAULT 0,
        Bonus DECIMAL(18,2) NOT NULL DEFAULT 0,
        Deductions DECIMAL(18,2) NOT NULL DEFAULT 0,
        NetSalary DECIMAL(18,2) NOT NULL DEFAULT 0,
        Note NVARCHAR(250) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        UpdatedAt DATETIME2 NULL,
        CONSTRAINT FK_PayrollDetails_Payrolls FOREIGN KEY (PayrollId) REFERENCES Payrolls(Id) ON DELETE CASCADE,
        CONSTRAINT FK_PayrollDetails_Employees FOREIGN KEY (EmployeeId) REFERENCES Employees(Id),
        CONSTRAINT UQ_PayrollDetails_Payroll_Employee UNIQUE (PayrollId, EmployeeId)
    );
END;
GO

-- =====================================================================
-- 5. MOCK DATA NHÂN VIÊN, CHẤM CÔNG & BẢNG LƯƠNG
-- =====================================================================

-- Thêm Hồ sơ nhân viên tương ứng với 9 tài khoản User có sẵn
IF NOT EXISTS (SELECT * FROM Employees WHERE EmployeeCode = 'NV001')
BEGIN
    INSERT INTO Employees (EmployeeCode, FullName, DateOfBirth, Gender, PhoneNumber, Email, Address, Position, HireDate, BaseSalary, Allowance, Status, UserId)
    VALUES
    ('NV001', N'Quản trị viên', '1990-01-15', N'Nam', '0909000001', 'admin@techstore.vn', N'Quận 1, TP.HCM', N'Giám đốc điều hành', '2023-01-01', 25000000, 3000000, 0, 1),
    ('NV002', N'Trần Văn Quản', '1993-05-20', N'Nam', '0909000002', 'quanly1@techstore.vn', N'Quận 3, TP.HCM', N'Quản lý cửa hàng', '2023-03-15', 18000000, 2000000, 0, 2),
    ('NV003', N'Nguyễn Thị Bán', '1998-08-10', N'Nữ', '0909000003', 'banhang1@techstore.vn', N'Bình Thạnh, TP.HCM', N'Nhân viên bán hàng', '2023-06-01', 8500000, 1000000, 0, 3),
    ('NV004', N'Lê Bán Hàng', '1999-11-25', N'Nam', '0909000004', 'banhang2@techstore.vn', N'Phú Nhuận, TP.HCM', N'Nhân viên bán hàng', '2023-08-10', 8000000, 1000000, 0, 4),
    ('NV005', N'Phạm Văn Kho', '1995-02-18', N'Nam', '0909000005', 'kho1@techstore.vn', N'Tân Bình, TP.HCM', N'Thủ kho trưởng', '2023-04-01', 11000000, 1500000, 0, 5),
    ('NV006', N'Phạm Hoàng Long', '1997-07-14', N'Nam', '0909000006', 'banhang3@techstore.vn', N'Gò Vấp, TP.HCM', N'Nhân viên bán hàng', '2023-09-01', 8500000, 1000000, 0, 6),
    ('NV007', N'Đỗ Thị Mai', '2000-03-08', N'Nữ', '0909000007', 'banhang4@techstore.vn', N'Quận 10, TP.HCM', N'Nhân viên thu ngân', '2024-01-15', 8000000, 800000, 0, 7),
    ('NV008', N'Vũ Ngọc Tuấn', '1996-09-30', N'Nam', '0909000008', 'kho2@techstore.vn', N'Quận 12, TP.HCM', N'Nhân viên kho', '2023-10-01', 9000000, 1000000, 0, 8),
    ('NV009', N'Bùi Thanh Sơn', '1994-12-12', N'Nam', '0909000009', 'kho3@techstore.vn', N'Tân Phú, TP.HCM', N'Nhân viên kho', '2023-05-15', 9000000, 1000000, 1, 9);
END;
GO

-- Cập nhật dữ liệu mẫu Chấm công cho tháng hiện tại
IF NOT EXISTS (SELECT * FROM Attendances WHERE EmployeeId IS NOT NULL)
BEGIN
    -- Gán EmployeeId cho các bản ghi cũ nếu có
    UPDATE a SET a.EmployeeId = e.Id
    FROM Attendances a JOIN Employees e ON a.UserId = e.UserId;

    -- Thêm chấm công mẫu cho các ngày gần đây
    INSERT INTO Attendances (UserId, EmployeeId, Date, CheckIn, CheckOut, HoursWorked, OvertimeHours, Status, Note)
    VALUES
    (3, 3, CAST(GETDATE() AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (4, 4, CAST(GETDATE() AS DATE), '08:15', '17:00', 7.75, 0, 1, N'Đi muộn 15p'),
    (5, 5, CAST(GETDATE() AS DATE), '07:55', '19:00', 9.0, 2.0, 3, N'Tăng ca kiểm kho'),
    (6, 6, CAST(GETDATE() AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (7, 7, CAST(GETDATE() AS DATE), '08:05', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (8, 8, CAST(GETDATE() AS DATE), '07:50', '17:00', 8.0, 0, 0, N'Đúng giờ'),

    -- Ngày hôm qua
    (3, 3, CAST(DATEADD(day, -1, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (4, 4, CAST(DATEADD(day, -1, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (5, 5, CAST(DATEADD(day, -1, GETDATE()) AS DATE), '08:00', '17:30', 8.5, 0.5, 3, N'Tăng ca nhập hàng'),
    (6, 6, CAST(DATEADD(day, -1, GETDATE()) AS DATE), '08:00', '16:00', 7.0, 0, 2, N'Về sớm việc gia đình'),
    (7, 7, CAST(DATEADD(day, -1, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (8, 8, CAST(DATEADD(day, -1, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),

    -- Ngày hôm kia
    (3, 3, CAST(DATEADD(day, -2, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (4, 4, CAST(DATEADD(day, -2, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (5, 5, CAST(DATEADD(day, -2, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (6, 6, CAST(DATEADD(day, -2, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (7, 7, CAST(DATEADD(day, -2, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ'),
    (8, 8, CAST(DATEADD(day, -2, GETDATE()) AS DATE), '08:00', '17:00', 8.0, 0, 0, N'Đúng giờ');
END;
GO

-- ==========================================
-- DỮ LIỆU MẪU BỔ SUNG PHONG PHÚ
-- Không thêm/sửa bảng Products trong block này.
-- ==========================================

-- Khách hàng bổ sung: đủ điểm Đồng/Bạc/Vàng/Kim Cương
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0901111001')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Nguyễn Minh Anh', '0901111001', 35);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0902222002')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Trần Quốc Bảo', '0902222002', 180);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0903333003')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Lê Thị Hoa', '0903333003', 620);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0904444004')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Phạm Văn Đức', '0904444004', 1080);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0905555005')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Võ Thanh Hà', '0905555005', 860);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0906666006')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Hồ Gia Khang', '0906666006', 45);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0907777007')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Ngô Mai Linh', '0907777007', 240);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0908888008')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Bùi Quang Minh', '0908888008', 420);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0909999009')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Đặng Thu Trang', '0909999009', 1250);
IF NOT EXISTS (SELECT 1 FROM Customers WHERE Phone = '0910101010')
    INSERT INTO Customers (Name, Phone, RewardPoints) VALUES (N'Vũ Hải Nam', '0910101010', 75);

-- Hóa đơn mẫu đã thanh toán
IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1001')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1001', c.Id, 3, N'Paid', N'Sale', 2450000, 50000, 2400000, 24, 0, 0, 0, 0, NULL,
           '2026-11-02 09:15:00'
    FROM Customers c WHERE c.Phone = '0901111001';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Transfer', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1001';
END;

IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1002')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1002', c.Id, 3, N'Paid', N'Sale', 890000, 0, 890000, 8, 0, 0, 0, 0, NULL,
           '2026-11-03 13:40:00'
    FROM Customers c WHERE c.Phone = '0902222002';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Cash', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1002';
END;

-- Hóa đơn có dùng điểm
IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1003')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1003', c.Id, 4, N'Paid', N'Sale', 3200000, 200000, 3040000, 30, 100, 100000, 1, 40000,
           N'123 Nguyễn Trãi, Quận 5, TP.HCM', '2026-11-05 10:05:00'
    FROM Customers c WHERE c.Phone = '0903333003';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Card', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1003';
END;

IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1004')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1004', c.Id, 3, N'Paid', N'Sale', 6500000, 300000, 6200000, 62, 0, 0, 0, 0, NULL,
           '2026-11-06 16:25:00'
    FROM Customers c WHERE c.Phone = '0904444004';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Transfer', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1004';
END;

IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1005')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1005', c.Id, 4, N'PartiallyReturned', N'Sale', 1800000, 100000, 1700000, 17, 50, 50000, 0, 0, NULL,
           '2026-11-08 11:10:00'
    FROM Customers c WHERE c.Phone = '0905555005';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Cash', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1005';
END;

IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1006')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1006', c.Id, 3, N'FullyReturned', N'Sale', 1200000, 0, 1200000, 12, 0, 0, 0, 0, NULL,
           '2026-11-09 15:30:00'
    FROM Customers c WHERE c.Phone = '0906666006';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'EWallet', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1006';
END;

IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1007')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1007', c.Id, 3, N'Paid', N'Sale', 3600000, 600000, 3050000, 30, 200, 200000, 1, 50000,
           N'45 Điện Biên Phủ, Quận 1, TP.HCM', '2026-11-10 08:50:00'
    FROM Customers c WHERE c.Phone = '0907777007';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Transfer', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1007';
END;

IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1008')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1008', c.Id, 4, N'Paid', N'Sale', 1450000, 50000, 1400000, 14, 0, 0, 0, 0, NULL,
           '2026-11-11 17:20:00'
    FROM Customers c WHERE c.Phone = '0908888008';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Card', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1008';
END;

IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1009')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress, CreatedAt)
    SELECT N'HD-2026-1009', c.Id, 3, N'Paid', N'Sale', 5200000, 200000, 5000000, 50, 300, 300000, 0, 0, NULL,
           '2026-11-12 09:45:00'
    FROM Customers c WHERE c.Phone = '0909999009';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Transfer', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1009';
END;

IF NOT EXISTS (SELECT 1 FROM Invoices WHERE InvoiceNo = 'HD-2026-1010')
BEGIN
    INSERT INTO Invoices
        (InvoiceNo, CustomerId, CreatedByUserId, Status, Type, SubTotal, DiscountAmount, TotalAmount,
         PointsEarned, PointsRedeemed, PointsDiscountAmount, IsShipping, ShippingFee, ShippingAddress,
         CancelReason, CancelledAt, CancelledByUserId, CreatedAt)
    SELECT N'HD-2026-1010', c.Id, 3, N'Cancelled', N'Sale', 750000, 0, 750000, 0, 0, 0, 0, 0, NULL,
           N'Khách đổi ý không nhận hàng', '2026-11-13 14:10:00', 2, '2026-11-13 13:55:00'
    FROM Customers c WHERE c.Phone = '0910101010';

    INSERT INTO InvoicePayments (InvoiceId, Method, Amount, PaidAt)
    SELECT Id, N'Cash', TotalAmount, CreatedAt FROM Invoices WHERE InvoiceNo = 'HD-2026-1010';
END;

-- Chi tiết dòng hàng mẫu cho các hóa đơn mới (không tạo mới sản phẩm)
IF EXISTS (SELECT 1 FROM Invoices i WHERE i.InvoiceNo LIKE 'HD-2026-10%' AND NOT EXISTS
            (SELECT 1 FROM InvoiceItems ii WHERE ii.InvoiceId = i.Id))
BEGIN
    DECLARE @seedP1 INT = (SELECT TOP 1 Id FROM Products ORDER BY Id);
    DECLARE @seedPName1 NVARCHAR(250) = (SELECT Name FROM Products WHERE Id = @seedP1);

    INSERT INTO InvoiceItems
        (InvoiceId, ProductId, ProductName, Qty, UnitPrice, DiscountAlloc, LineTotal, ReturnedQty, IsReturnable)
    SELECT i.Id, @seedP1, @seedPName1, 1,
           i.SubTotal - i.DiscountAmount,
           i.DiscountAmount,
           i.SubTotal - i.DiscountAmount,
           CASE WHEN i.Status = N'FullyReturned' THEN 1 ELSE 0 END,
           1
    FROM Invoices i
    WHERE i.InvoiceNo LIKE 'HD-2026-10%'
      AND NOT EXISTS (SELECT 1 FROM InvoiceItems ii WHERE ii.InvoiceId = i.Id);
END;

-- Sổ cái điểm tích cho các hóa đơn mới
INSERT INTO CustomerPointTransactions
    (CustomerId, InvoiceId, Type, PointsDelta, BalanceAfter, ReferenceType, ReferenceId, Note, CreatedByUserId, CreatedAt)
SELECT i.CustomerId, i.Id, 0, i.PointsEarned,
       COALESCE(c.RewardPoints, 0) + i.PointsEarned,
       'Invoice', i.Id, N'Tích điểm từ hóa đơn ' + i.InvoiceNo, i.CreatedByUserId, i.CreatedAt
FROM Invoices i
JOIN Customers c ON c.Id = i.CustomerId
WHERE i.InvoiceNo LIKE 'HD-2026-10%'
  AND i.PointsEarned > 0
  AND i.Status = N'Paid'
  AND NOT EXISTS (
      SELECT 1 FROM CustomerPointTransactions cpt
      WHERE cpt.ReferenceType = 'Invoice' AND cpt.ReferenceId = i.Id AND cpt.Type = 0);

-- Sổ cái điểm cho hai hóa đơn dùng điểm
IF NOT EXISTS (
    SELECT 1 FROM CustomerPointTransactions cpt
    JOIN Invoices i ON i.Id = cpt.InvoiceId
    WHERE i.InvoiceNo = 'HD-2026-1003' AND cpt.Type = 1)
BEGIN
    DECLARE @inv3 INT = (SELECT Id FROM Invoices WHERE InvoiceNo = 'HD-2026-1003');
    DECLARE @c3 INT = (SELECT CustomerId FROM Invoices WHERE Id = @inv3);
    IF @c3 IS NOT NULL
        INSERT INTO CustomerPointTransactions
            (CustomerId, InvoiceId, Type, PointsDelta, BalanceAfter, ReferenceType, ReferenceId, Note, CreatedByUserId, CreatedAt)
        VALUES (@c3, @inv3, 1, -100, 520, 'Invoice', @inv3, N'Sử dụng điểm trừ 100.000đ', 4, '2026-11-05 10:05:00');
END;

IF NOT EXISTS (
    SELECT 1 FROM CustomerPointTransactions cpt
    JOIN Invoices i ON i.Id = cpt.InvoiceId
    WHERE i.InvoiceNo = 'HD-2026-1007' AND cpt.Type = 1)
BEGIN
    DECLARE @inv7 INT = (SELECT Id FROM Invoices WHERE InvoiceNo = 'HD-2026-1007');
    DECLARE @c7 INT = (SELECT CustomerId FROM Invoices WHERE Id = @inv7);
    IF @c7 IS NOT NULL
        INSERT INTO CustomerPointTransactions
            (CustomerId, InvoiceId, Type, PointsDelta, BalanceAfter, ReferenceType, ReferenceId, Note, CreatedByUserId, CreatedAt)
        VALUES (@c7, @inv7, 1, -200, 40, 'Invoice', @inv7, N'Sử dụng điểm trừ 200.000đ', 3, '2026-11-10 08:50:00');
END;

PRINT N'Đã bổ sung dữ liệu seed cho khách hàng, hóa đơn và sổ điểm.';
GO


