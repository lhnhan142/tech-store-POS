-- =====================================================================
-- Dọn danh mục bị duplicate do chạy lại phần INSERT của database.sql.
-- Chỉ xóa các danh mục KHÔNG có sản phẩm và đã có một danh mục cùng tên
-- với Id nhỏ hơn (giữ lại bản gốc). Không đụng vào sản phẩm nào.
-- Chạy được nhiều lần (idempotent).
-- =====================================================================
USE PhuKienMayTinhDB;
GO
SET NOCOUNT ON;
GO

SELECT 'Trước khi dọn: ' + CAST(COUNT(*) AS NVARCHAR(10)) + N' danh mục' AS Info FROM dbo.Categories;

DELETE c
FROM dbo.Categories c
WHERE NOT EXISTS (SELECT 1 FROM dbo.Products p WHERE p.CategoryId = c.Id)
  AND EXISTS (
      SELECT 1 FROM dbo.Categories c2
      WHERE c2.Name = c.Name AND c2.Id < c.Id
  );

SELECT 'Sau khi dọn: ' + CAST(COUNT(*) AS NVARCHAR(10)) + N' danh mục' AS Info FROM dbo.Categories;

-- Kiểm tra: mỗi tên danh mục chỉ được phép xuất hiện 1 lần
SELECT Name, COUNT(*) AS SoLuong
FROM dbo.Categories
GROUP BY Name
HAVING COUNT(*) > 1;
GO
