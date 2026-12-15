using System.Drawing;

namespace GUI.Themes
{
    /// <summary>
    /// Bảng màu và quy chuẩn giao diện riêng cho module Hóa đơn & Đổi trả.
    /// Giữ nguyên Theme.cs chung của hệ thống.
    /// </summary>
    public static class InvoiceTheme
    {
        // Dùng chung token của toàn ứng dụng; chỉ giữ riêng màu trạng thái đơn hàng bên dưới.
        public static readonly Color SidebarDark = AppTheme.SidebarBg;
        public static readonly Color HeaderBg = AppTheme.Surface;
        public static readonly Color FormBg = AppTheme.Background;
        public static readonly Color CardBg = AppTheme.Surface;

        // Nút bấm & hành động chính
        public static readonly Color Primary = AppTheme.Primary;
        public static readonly Color PrimaryHover = AppTheme.PrimaryHover;
        public static readonly Color Secondary = AppTheme.Border;
        public static readonly Color SecondaryText = AppTheme.TextDark;
        public static readonly Color Danger = AppTheme.Danger;

        // Phông chữ chuẩn (cùng bộ với AppTheme)
        public static readonly Font HeaderFont = new("Segoe UI", 13F, FontStyle.Bold);
        public static readonly Font SubHeaderFont = new("Segoe UI", 11F, FontStyle.Bold);
        public static readonly Font BodyFont = AppTheme.FontRegular;
        public static readonly Font BodyBoldFont = AppTheme.FontBold;
        public static readonly Font SmallFont = AppTheme.FontSmall;

        // Chip trạng thái (dạng viên thuốc)
        // 1. Đã thanh toán (Paid)
        public static readonly Color StatusPaidBg = Color.FromArgb(219, 234, 254);    // #dbeafe
        public static readonly Color StatusPaidText = Color.FromArgb(30, 64, 175);     // #1e40af

        // 2. Trả một phần (PartiallyReturned)
        public static readonly Color StatusPartialBg = Color.FromArgb(224, 231, 255); // #e0e7ff
        public static readonly Color StatusPartialText = Color.FromArgb(67, 56, 202);  // #4338ca

        // 3. Đã trả hết (FullyReturned)
        public static readonly Color StatusFullBg = Color.FromArgb(243, 244, 246);    // #f3f4f6
        public static readonly Color StatusFullText = Color.FromArgb(55, 65, 81);      // #374151

        // 4. Đã hủy (Cancelled / Rejected)
        public static readonly Color StatusCancelledBg = Color.FromArgb(254, 226, 226); // #fee2e2
        public static readonly Color StatusCancelledText = Color.FromArgb(153, 27, 27);  // #991b1b

        // 5. Chờ duyệt (Pending)
        public static readonly Color StatusPendingBg = Color.FromArgb(254, 243, 199); // #fef3c7
        public static readonly Color StatusPendingText = Color.FromArgb(146, 64, 14);  // #92400e

        // 6. Đã duyệt / Đã nhận (Approved / Received)
        public static readonly Color StatusApprovedBg = Color.FromArgb(224, 242, 254); // xanh da trời nhạt
        public static readonly Color StatusApprovedText = Color.FromArgb(3, 105, 161);

        /// <summary>
        /// Lấy cặp màu (Background, Text) cho trạng thái hóa đơn / yêu cầu đổi trả.
        /// </summary>
        public static (Color Bg, Color Text) GetStatusColors(string status) => status switch
        {
            "Paid" or "Completed" => (StatusPaidBg, StatusPaidText),
            "PartiallyReturned" => (StatusPartialBg, StatusPartialText),
            "FullyReturned" => (StatusFullBg, StatusFullText),
            "Cancelled" or "Rejected" => (StatusCancelledBg, StatusCancelledText),
            "Pending" => (StatusPendingBg, StatusPendingText),
            "Approved" or "Received" => (StatusApprovedBg, StatusApprovedText),
            _ => (StatusFullBg, StatusFullText)
        };
    }
}
