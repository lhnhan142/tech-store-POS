-- =====================================================================
-- Dọn toàn bộ dữ liệu bị nhân đôi do chạy lại phần INSERT của database.sql.
-- Nguyên tắc: giữ bản gốc (Id nhỏ nhất) cho mỗi tên/mã, chỉ xóa bản trùng
-- khi không có bảng nào tham chiếu tới Id của bản trùng. Chạy nhiều lần được.
-- =====================================================================
USE PhuKienMayTinhDB;
GO
SET NOCOUNT ON;
GO

SELECT N'Trước: Categories=' + CAST((SELECT COUNT(*) FROM dbo.Categories) AS nvarchar(10))
     + N', Products=' + CAST((SELECT COUNT(*) FROM dbo.Products) AS nvarchar(10))
     + N', Brands=' + CAST((SELECT COUNT(*) FROM dbo.Brands) AS nvarchar(10))
     + N', Users=' + CAST((SELECT COUNT(*) FROM dbo.Users) AS nvarchar(10))
     + N', Roles=' + CAST((SELECT COUNT(*) FROM dbo.Roles) AS nvarchar(10)) AS Info;

-- ---------------------------------------------------------------- Brand trùng:
-- Trỏ các sản phẩm đang dùng BrandId trùng về đúng BrandId gốc.
DECLARE @DupBrand TABLE (DupId int PRIMARY KEY, CanonId int NOT NULL);
INSERT INTO @DupBrand (DupId, CanonId)
SELECT b.Id, c.MinId
FROM dbo.Brands b
JOIN (SELECT Name, MIN(Id) MinId FROM dbo.Brands GROUP BY Name HAVING COUNT(*) > 1) c
  ON c.Name = b.Name AND b.Id <> c.MinId;

UPDATE p SET BrandId = d.CanonId
FROM dbo.Products p JOIN @DupBrand d ON p.BrandId = d.DupId;

-- ---------------------------------------------------------------- Sản phẩm trùng mã vạch:
DELETE p
FROM dbo.Products p
JOIN (SELECT Barcode, MIN(Id) MinId FROM dbo.Products GROUP BY Barcode HAVING COUNT(*) > 1) d
  ON d.Barcode = p.Barcode AND p.Id <> d.MinId
WHERE NOT EXISTS (SELECT 1 FROM dbo.OrderDetails x WHERE x.ProductId = p.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.InvoiceItems x WHERE x.ProductId = p.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.ReturnItems x WHERE x.ProductId = p.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.StockMovements x WHERE x.ProductId = p.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.InventoryReceiptDetails x WHERE x.ProductId = p.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.StockIssueDetails x WHERE x.ProductId = p.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.ProductSpecifications x WHERE x.ProductId = p.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.StockTakeDetails x WHERE x.ProductId = p.Id);

-- ---------------------------------------------------------------- User trùng tên đăng nhập:
DELETE u
FROM dbo.Users u
JOIN (SELECT Username, MIN(Id) MinId FROM dbo.Users GROUP BY Username HAVING COUNT(*) > 1) d
  ON d.Username = u.Username AND u.Id <> d.MinId
WHERE NOT EXISTS (SELECT 1 FROM dbo.Attendances x WHERE x.UserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.AuditLogs x WHERE x.UserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.Employees x WHERE x.UserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.InventoryReceipts x WHERE x.UserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.Invoices x WHERE x.CreatedByUserId = u.Id OR x.CancelledByUserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.Orders x WHERE x.UserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.Payrolls x WHERE x.CreatedByUserId = u.Id OR x.FinalizedByUserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.Refunds x WHERE x.ProcessedByUserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.ReturnPolicies x WHERE x.UpdatedByUserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.ReturnRequests x WHERE x.CreatedByUserId = u.Id OR x.ApprovedByUserId = u.Id OR x.ReceivedByUserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.StockIssues x WHERE x.UserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.StockMovements x WHERE x.CreatedByUserId = u.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.StockTakes x WHERE x.UserId = u.Id);

-- ---------------------------------------------------------------- Role & Brand trùng (sau khi đã dọn user/product):
DELETE r
FROM dbo.Roles r
JOIN (SELECT Name, MIN(Id) MinId FROM dbo.Roles GROUP BY Name HAVING COUNT(*) > 1) d
  ON d.Name = r.Name AND r.Id <> d.MinId
WHERE NOT EXISTS (SELECT 1 FROM dbo.Users x WHERE x.RoleId = r.Id);

DELETE b
FROM dbo.Brands b
JOIN (SELECT Name, MIN(Id) MinId FROM dbo.Brands GROUP BY Name HAVING COUNT(*) > 1) d
  ON d.Name = b.Name AND b.Id <> d.MinId
WHERE NOT EXISTS (SELECT 1 FROM dbo.Products x WHERE x.BrandId = b.Id);

-- ---------------------------------------------------------------- Kiểm tra lại:
SELECT N'Sau: Categories=' + CAST((SELECT COUNT(*) FROM dbo.Categories) AS nvarchar(10))
     + N', Products=' + CAST((SELECT COUNT(*) FROM dbo.Products) AS nvarchar(10))
     + N', Brands=' + CAST((SELECT COUNT(*) FROM dbo.Brands) AS nvarchar(10))
     + N', Users=' + CAST((SELECT COUNT(*) FROM dbo.Users) AS nvarchar(10))
     + N', Roles=' + CAST((SELECT COUNT(*) FROM dbo.Roles) AS nvarchar(10)) AS Info;

SELECT 'Products dup' Loai, Name, COUNT(*) So FROM dbo.Products GROUP BY Name HAVING COUNT(*) > 1
UNION ALL SELECT 'Brands dup', Name, COUNT(*) FROM dbo.Brands GROUP BY Name HAVING COUNT(*) > 1
UNION ALL SELECT 'Users dup', Username, COUNT(*) FROM dbo.Users GROUP BY Username HAVING COUNT(*) > 1
UNION ALL SELECT 'Roles dup', Name, COUNT(*) FROM dbo.Roles GROUP BY Name HAVING COUNT(*) > 1;
GO
