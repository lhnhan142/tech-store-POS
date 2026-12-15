-- =====================================================================
-- Gom các danh mục bị trùng/chứa chéo:
--   "Linh kiện PC (RAM, Ổ cứng)"  -> "RAM - Bộ nhớ trong" / "SSD - Ổ cứng thể rắn"
--   "Vỏ Case & Tản nhiệt"         -> bỏ (đã có "Vỏ case" và "Tản nhiệt")
--   "Phụ kiện (chuột, bàn phím...)" -> đổi tên thành "Loa & Âm thanh"
-- (chạy được nhiều lần)
-- =====================================================================
USE PhuKienMayTinhDB;
GO
SET NOCOUNT ON;
GO

-- Chuyển 2 sản phẩm RAM/SSD sang đúng danh mục mới
UPDATE p
SET CategoryId = c.Id
FROM dbo.Products p
JOIN dbo.Categories c ON c.Name = CASE
        WHEN p.Name LIKE N'RAM%' THEN N'RAM - Bộ nhớ trong'
        ELSE N'SSD - Ổ cứng thể rắn' END
WHERE p.CategoryId IN (SELECT Id FROM dbo.Categories WHERE Name = N'Linh kiện PC (RAM, Ổ cứng)');
GO

-- Xóa các danh mục cũ đã hết sản phẩm (và đã có danh mục thay thế)
DELETE FROM dbo.Categories
WHERE Name IN (N'Linh kiện PC (RAM, Ổ cứng)', N'Vỏ Case & Tản nhiệt')
  AND NOT EXISTS (SELECT 1 FROM dbo.Products p WHERE p.CategoryId = dbo.Categories.Id);
GO

-- Đổi tên danh mục chứa toàn bộ loa (tên cũ gây hiểu nhầm là chuột/bàn phím)
UPDATE dbo.Categories
SET Name = N'Loa & Âm thanh'
WHERE Name = N'Phụ kiện (chuột, bàn phím...)'
  AND NOT EXISTS (SELECT 1 FROM dbo.Categories c2 WHERE c2.Name = N'Loa & Âm thanh');
GO

SELECT c.Id, c.Name, COUNT(p.Id) AS SoSP
FROM dbo.Categories c LEFT JOIN dbo.Products p ON p.CategoryId = c.Id
GROUP BY c.Id, c.Name
ORDER BY c.Name;
GO
