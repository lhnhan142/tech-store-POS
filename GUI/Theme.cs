// GUI/Theme.cs
using System.Drawing;

namespace GUI
{
    /// <summary>
    /// Bảng token dùng chung. Palette theo web Admin Tech Store:
    /// sidebar #1D2638, primary #2563EB, nền #F2F4F8, card trắng.
    /// </summary>
    public static class AppTheme
    {
        public static readonly Color Primary = Color.FromArgb(37, 99, 235);       // #2563EB
        public static readonly Color PrimaryHover = Color.FromArgb(29, 78, 216);  // #1D4ED8
        public static readonly Color Background = Color.FromArgb(242, 244, 248);  // #F2F4F8
        public static readonly Color Surface = Color.White;                       // #FFFFFF
        public static readonly Color ImageBg = Color.FromArgb(238, 241, 246);     // #EEF1F6
        public static readonly Color TextDark = Color.FromArgb(27, 36, 51);       // #1B2433
        public static readonly Color TextMuted = Color.FromArgb(100, 112, 138);   // #64708A
        public static readonly Color SidebarBg = Color.FromArgb(29, 38, 56);      // #1D2638
        public static readonly Color SidebarHover = Color.FromArgb(42, 54, 80);   // #2A3650
        public static readonly Color SidebarSubtle = Color.FromArgb(42, 54, 80);
        public static readonly Color SidebarText = Color.FromArgb(197, 206, 224); // #C5CEE0
        public static readonly Color SidebarHeaderText = Color.FromArgb(226, 232, 240);
        public static readonly Color Border = Color.FromArgb(225, 230, 238);      // #E1E6EE
        public static readonly Color Success = Color.FromArgb(21, 128, 61);       // #15803D
        public static readonly Color Warning = Color.FromArgb(168, 90, 0);        // #A85A00
        public static readonly Color Danger = Color.FromArgb(198, 40, 40);        // #C62828

        // Một bộ font duy nhất: "Segoe UI" (Regular/Bold) + "Segoe UI Semibold".
        public static readonly Font FontRegular = new("Segoe UI", 10F, FontStyle.Regular);
        public static readonly Font FontSemibold = new("Segoe UI Semibold", 10F, FontStyle.Regular);
        public static readonly Font FontBold = new("Segoe UI", 10F, FontStyle.Bold);
        public static readonly Font FontSmall = new("Segoe UI", 9F, FontStyle.Regular);
        public static readonly Font FontTitle = new("Segoe UI", 16F, FontStyle.Regular);
        public static readonly Font FontGridHeader = new("Segoe UI Semibold", 9.5F, FontStyle.Regular);
    }
}
