// GUI/Theme.cs
using System.Drawing;

namespace GUI
{
    /// <summary>
    /// Bảng token dùng chung cho toàn bộ ứng dụng. Mọi form nên lấy màu/font ở đây
    /// thay vì hardcode Color.FromArgb / new Font để giao diện đồng bộ.
    /// </summary>
    public static class AppTheme
    {
        public static readonly Color Primary = Color.FromArgb(0, 112, 243);      // xanh nút, giá
        public static readonly Color PrimaryHover = Color.FromArgb(0, 90, 200);
        public static readonly Color Background = Color.FromArgb(245, 245, 245); // nền vùng trái
        public static readonly Color Surface = Color.White;                      // card, panel phải
        public static readonly Color ImageBg = Color.FromArgb(235, 235, 235);    // nền ô ảnh
        public static readonly Color TextDark = Color.FromArgb(15, 15, 60);      // tên sản phẩm / sidebar
        public static readonly Color TextMuted = Color.FromArgb(160, 164, 174);  // chữ phụ
        public static readonly Color SidebarBg = TextDark;                       // sidebar đậm
        public static readonly Color SidebarHover = Color.FromArgb(35, 35, 90);
        public static readonly Color SidebarSubtle = Color.FromArgb(22, 22, 75); // header nhóm
        public static readonly Color SidebarText = Color.FromArgb(215, 220, 235);
        public static readonly Color SidebarHeaderText = Color.FromArgb(170, 195, 245);
        public static readonly Color Border = Color.FromArgb(222, 226, 234);
        public static readonly Color Success = Color.FromArgb(16, 185, 129);
        public static readonly Color Warning = Color.FromArgb(245, 158, 11);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);

        // Một bộ font duy nhất: "Segoe UI" (Regular/Bold) + "Segoe UI Semibold".
        public static readonly Font FontRegular = new("Segoe UI", 10F, FontStyle.Regular);
        public static readonly Font FontSemibold = new("Segoe UI Semibold", 10F, FontStyle.Regular);
        public static readonly Font FontBold = new("Segoe UI", 10F, FontStyle.Bold);
        public static readonly Font FontSmall = new("Segoe UI", 9F, FontStyle.Regular);
        public static readonly Font FontTitle = new("Segoe UI", 16F, FontStyle.Regular);
        public static readonly Font FontGridHeader = new("Segoe UI Semibold", 9.5F, FontStyle.Regular);
    }
}
