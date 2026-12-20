using BLL.DTOs.Invoice;
using PdfSharpCore;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;

namespace GUI.Services
{
    /// <summary>
    /// In hóa đơn ra máy in mặc định hoặc xuất PDF. Dùng chung một bố cục
    /// nên nội dung (đặc biệt là dòng điểm thưởng) luôn nhất quán.
    /// </summary>
    public sealed class InvoicePrintService
    {
        private enum Align { Left, Center, Right }

        private sealed record ReceiptLine(
            string Text,
            bool Bold = false,
            Align Align = Align.Left,
            int FontSize = 10);

        private List<ReceiptLine> _lines = new();
        private int _printIndex;

        public void Print(InvoiceDetailDto invoice)
        {
            _lines = BuildLines(invoice);
            _printIndex = 0;

            using var doc = new PrintDocument
            {
                DocumentName = invoice.InvoiceNo,
                PrintController = new StandardPrintController()
            };
            doc.PrintPage += PrintPage;
            doc.Print();
        }

        public void ExportToPdf(InvoiceDetailDto invoice, string filePath)
        {
            _lines = BuildLines(invoice);

            using var pdf = new PdfDocument
            {
                Info = { Title = $"Hóa đơn {invoice.InvoiceNo}", Author = "Tech Store POS" }
            };

            var page = pdf.AddPage();
            page.Size = PageSize.A5;
            var gfx = XGraphics.FromPdfPage(page);

            const double left = 40, top = 40;
            double width = page.Width.Point - left * 2;
            double y = top;

            foreach (var line in _lines)
            {
                double lineHeight = line.FontSize + 7;
                if (y + lineHeight > page.Height.Point - 40)
                {
                    page = pdf.AddPage();
                    gfx = XGraphics.FromPdfPage(page);
                    y = top;
                }

                var font = new XFont("Segoe UI", line.FontSize,
                    line.Bold ? XFontStyle.Bold : XFontStyle.Regular);
                double textWidth = gfx.MeasureString(line.Text, font).Width;
                double x = line.Align switch
                {
                    Align.Right => left + width - textWidth,
                    Align.Center => left + (width - textWidth) / 2,
                    _ => left
                };

                gfx.DrawString(line.Text, font, XBrushes.Black, x, y);
                y += lineHeight;
            }

            pdf.Save(filePath);
        }

        private void PrintPage(object? sender, PrintPageEventArgs e)
        {
            float left = e.MarginBounds.Left;
            float top = e.MarginBounds.Top;
            float width = e.MarginBounds.Width;
            float y = top;

            while (_printIndex < _lines.Count)
            {
                var line = _lines[_printIndex];
                float lineHeight = line.FontSize + 8;
                if (y + lineHeight > e.MarginBounds.Bottom) break;

                DrawLine(e.Graphics!, line, left, y, width);
                y += lineHeight;
                _printIndex++;
            }

            e.HasMorePages = _printIndex < _lines.Count;
        }

        private static void DrawLine(Graphics g, ReceiptLine line, float left, float y, float width)
        {
            using var font = new Font("Segoe UI", line.FontSize,
                line.Bold ? FontStyle.Bold : FontStyle.Regular);
            float textWidth = g.MeasureString(line.Text, font).Width;
            float x = line.Align switch
            {
                Align.Right => left + width - textWidth,
                Align.Center => left + (width - textWidth) / 2,
                _ => left
            };
            g.DrawString(line.Text, font, Brushes.Black, x, y);
        }

        private static List<ReceiptLine> BuildLines(InvoiceDetailDto inv)
        {
            const string sep = "------------------------------------------------";
            var lines = new List<ReceiptLine>
            {
                new("TECH STORE POS", true, Align.Center, 16),
                new("HÓA ĐƠN BÁN HÀNG", true, Align.Center, 12),
                new(sep, false, Align.Left, 9),
                new($"Số HĐ: {inv.InvoiceNo}"),
                new($"Ngày lập: {inv.CreatedAt:dd/MM/yyyy HH:mm}"),
                new($"Khách hàng: {inv.CustomerName ?? "Khách lẻ"}"),
                new($"SĐT: {inv.CustomerPhone ?? "—"}"),
                new($"Thu ngân: {inv.CreatedByUserName}"),
                new(sep, false, Align.Left, 9)
            };

            foreach (var item in inv.Items)
            {
                lines.Add(new($"{item.ProductName}   x{item.Qty}", false, Align.Left, 10));
                lines.Add(new($"{item.Qty} x {item.UnitPrice:N0}đ = {item.LineTotal:N0}đ",
                    false, Align.Right, 9));
            }

            lines.Add(new(sep, false, Align.Left, 9));
            lines.Add(new($"Tiền hàng: {inv.SubTotal:N0}đ", false, Align.Right));
            if (inv.DiscountAmount > 0)
                lines.Add(new($"Chiết khấu: -{inv.DiscountAmount:N0}đ", false, Align.Right));
            if (inv.PointsRedeemed > 0)
                lines.Add(new($"Dùng điểm (-{inv.PointsRedeemed:N0} điểm): -{inv.PointsDiscountAmount:N0}đ",
                    false, Align.Right));
            if (inv.IsShipping && inv.ShippingFee > 0)
                lines.Add(new($"Phí giao hàng: {inv.ShippingFee:N0}đ", false, Align.Right));
            lines.Add(new(sep, false, Align.Left, 9));

            lines.Add(new($"TỔNG THANH TOÁN: {inv.TotalAmount:N0}đ", true, Align.Right, 13));
            string payments = inv.Payments.Count > 0
                ? string.Join(", ", inv.Payments.Select(p => p.MethodDisplayName))
                : "Tiền mặt";
            lines.Add(new($"Hình thức: {payments}", false, Align.Right, 9));

            // Điểm thưởng: luôn in rõ 2 dòng để đối chiếu với sổ cái.
            if (inv.PointsEarned > 0)
                lines.Add(new($"⭐ Điểm tích: +{inv.PointsEarned:N0} điểm", false, Align.Left, 10));
            if (inv.PointsRedeemed > 0)
                lines.Add(new($"⭐ Điểm đã dùng: -{inv.PointsRedeemed:N0} điểm (trừ {inv.PointsDiscountAmount:N0}đ)",
                    false, Align.Left, 10));

            lines.Add(new(sep, false, Align.Left, 9));
            lines.Add(new("Cảm ơn quý khách! Hẹn gặp lại.", true, Align.Center, 10));
            return lines;
        }
    }
}
