-- Bổ sung dòng hàng cho 3 hóa đơn mẫu HD-2026-0001..0003 trên CSDL ĐÃ TẠO bằng database.sql bản cũ.
-- Bản cũ gán cứng ProductId 9, 11 nên lệnh INSERT InvoiceItems bị lỗi khóa ngoại và cả lô bị bỏ qua:
-- hóa đơn mẫu không có dòng hàng, Top sản phẩm bán chạy trên Dashboard trống.
-- Chạy được nhiều lần: hóa đơn nào đã có dòng hàng thì bỏ qua.
USE PhuKienMayTinhDB;
GO

SET NOCOUNT ON;

DECLARE @hd1 INT = (SELECT Id FROM Invoices WHERE InvoiceNo = 'HD-2026-0001');
DECLARE @hd2 INT = (SELECT Id FROM Invoices WHERE InvoiceNo = 'HD-2026-0002');
DECLARE @hd3 INT = (SELECT Id FROM Invoices WHERE InvoiceNo = 'HD-2026-0003');

-- HD-2026-0001: Chuột Logitech G102 + Bàn phím cơ Akko 3087 = 1.590.000
IF @hd1 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM InvoiceItems WHERE InvoiceId = @hd1)
    INSERT INTO InvoiceItems (InvoiceId, ProductId, ProductName, Qty, UnitPrice, DiscountAlloc, LineTotal, ReturnedQty, IsReturnable)
    SELECT @hd1, p.Id, p.Name, 1, v.Price, 0, v.Price, 0, 1
    FROM (VALUES ('880123456789', 390000), ('880123456791', 1200000)) AS v(Barcode, Price)
    CROSS APPLY (SELECT TOP 1 Id, Name FROM Products WHERE Barcode = v.Barcode ORDER BY Id) p;

-- HD-2026-0002: SSD Samsung 980 PRO 1TB (3.400.000) nếu đã chạy seed_web_linhkien.sql,
-- nếu không có thì dùng Màn hình LG 24MP60G và chỉnh tổng tiền về 3.200.000
IF @hd2 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM InvoiceItems WHERE InvoiceId = @hd2)
BEGIN
    DECLARE @ssd INT = (SELECT TOP 1 Id FROM Products WHERE Name LIKE N'%980 PRO%1TB%' ORDER BY Id);
    IF @ssd IS NOT NULL
        INSERT INTO InvoiceItems (InvoiceId, ProductId, ProductName, Qty, UnitPrice, DiscountAlloc, LineTotal, ReturnedQty, IsReturnable)
        SELECT @hd2, Id, Name, 1, 3400000, 0, 3400000, 0, 1 FROM Products WHERE Id = @ssd;
    ELSE
    BEGIN
        INSERT INTO InvoiceItems (InvoiceId, ProductId, ProductName, Qty, UnitPrice, DiscountAlloc, LineTotal, ReturnedQty, IsReturnable)
        SELECT TOP 1 @hd2, Id, Name, 1, 3200000, 0, 3200000, 0, 1 FROM Products WHERE Barcode = '880123456795' ORDER BY Id;
        UPDATE Invoices SET SubTotal = 3200000, TotalAmount = 3200000 WHERE Id = @hd2;
        UPDATE InvoicePayments SET Amount = 3200000 WHERE InvoiceId = @hd2;
    END
END

-- HD-2026-0003: Chuột Logitech MX Master 3S, giảm 100.000 = 2.400.000
IF @hd3 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM InvoiceItems WHERE InvoiceId = @hd3)
    INSERT INTO InvoiceItems (InvoiceId, ProductId, ProductName, Qty, UnitPrice, DiscountAlloc, LineTotal, ReturnedQty, IsReturnable)
    SELECT TOP 1 @hd3, Id, Name, 1, 2500000, 100000, 2400000, 0, 1 FROM Products WHERE Barcode = '880123456801' ORDER BY Id;

-- Kiểm tra
SELECT i.InvoiceNo, i.TotalAmount, COUNT(ii.Id) AS SoDong, SUM(ii.LineTotal) AS TongDong
FROM Invoices i LEFT JOIN InvoiceItems ii ON ii.InvoiceId = i.Id
WHERE i.InvoiceNo LIKE 'HD-2026-%'
GROUP BY i.InvoiceNo, i.TotalAmount
ORDER BY i.InvoiceNo;
