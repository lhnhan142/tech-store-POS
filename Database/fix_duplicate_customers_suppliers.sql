-- Dọn khách hàng / nhà cung cấp bị nhân đôi do chạy lại database.sql.
-- Giữ bản gốc (Id nhỏ nhất), chỉ xóa bản trùng không bị hóa đơn/phiếu nhập tham chiếu.
USE PhuKienMayTinhDB;
GO
SET NOCOUNT ON;
GO

DELETE c FROM dbo.Customers c
JOIN (SELECT Phone, MIN(Id) MinId FROM dbo.Customers GROUP BY Phone HAVING COUNT(*) > 1) d
  ON d.Phone = c.Phone AND c.Id <> d.MinId
WHERE NOT EXISTS (SELECT 1 FROM dbo.Invoices i WHERE i.CustomerId = c.Id);
GO

DELETE s FROM dbo.Suppliers s
JOIN (SELECT Name, MIN(Id) MinId FROM dbo.Suppliers GROUP BY Name HAVING COUNT(*) > 1) d
  ON d.Name = s.Name AND s.Id <> d.MinId
WHERE NOT EXISTS (SELECT 1 FROM dbo.InventoryReceipts r WHERE r.SupplierId = s.Id);
GO

SELECT 'Customers' Bang, COUNT(*) So FROM dbo.Customers
UNION ALL SELECT 'Suppliers', COUNT(*) FROM dbo.Suppliers;
GO
