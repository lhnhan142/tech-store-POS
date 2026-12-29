using BLL.Services;
using System.Drawing;

namespace BLL.Helpers
{
    /// <summary>
    /// Quy tắc nghiệp vụ điểm thưởng dùng chung cho toàn hệ thống.
    /// Giá trị được nạp từ appsettings.json lúc khởi động (xem LoyaltySettings).
    /// </summary>
    public static class LoyaltyRules
    {
        private static LoyaltySettings _settings = new();

        public static LoyaltySettings Settings => _settings;

        public static void Configure(LoyaltySettings? settings)
        {
            _settings = settings ?? new LoyaltySettings();
        }

        public static string WalkInPhone => _settings.WalkInPhone;
        public static int WalkInCustomerId => _settings.WalkInCustomerId;
        public static decimal VndPerEarnPoint => Math.Max(1m, _settings.VndPerEarnPoint);
        public static decimal VndPerRedeemPoint => Math.Max(1m, _settings.VndPerRedeemPoint);

        public static bool IsLoyaltyCustomer(int? customerId, string? phone)
        {
            return customerId.HasValue
                   && customerId.Value > 0
                   && customerId.Value != WalkInCustomerId
                   && phone != WalkInPhone;
        }

        /// <summary>Số điểm tích được từ tiền hàng sau chiết khấu (chưa gồm thuế/phí ship).</summary>
        public static int EarnPoints(decimal amountAfterDiscount)
        {
            if (amountAfterDiscount <= 0) return 0;
            return (int)Math.Floor(amountAfterDiscount / VndPerEarnPoint);
        }

        /// <summary>Số tiền giảm tương ứng với số điểm dùng.</summary>
        public static decimal RedeemAmount(int points)
        {
            return points <= 0 ? 0 : points * VndPerRedeemPoint;
        }

        /// <summary>
        /// Tỷ lệ tiền hàng khách trả bằng tiền (không tính phần trừ bằng điểm), dùng khi hoàn tiền trả hàng:
        /// tiền hoàn = LineTotal × hệ số; phần điểm đã dùng được hoàn lại thành điểm.
        /// </summary>
        public static decimal PaidByMoneyFactor(decimal goodsLineTotal, decimal pointsDiscountAmount)
        {
            if (goodsLineTotal <= 0) return 1m;
            return Math.Max(0m, goodsLineTotal - pointsDiscountAmount) / goodsLineTotal;
        }

        /// <summary>
        /// Số điểm tối đa có thể dùng cho một đơn: nhỏ hơn giữa số dư và
        /// số điểm tương ứng với toàn bộ tiền hàng sau chiết khấu.
        /// </summary>
        public static int MaxUsablePoints(int balance, decimal amountAfterDiscount)
        {
            if (balance <= 0 || amountAfterDiscount <= 0) return 0;
            int byAmount = (int)Math.Floor(amountAfterDiscount / VndPerRedeemPoint);
            return Math.Min(balance, byAmount);
        }

        // ---------- Hạng thành viên ----------

        public static string TierName(int points)
        {
            if (points >= _settings.DiamondThreshold) return "Kim Cương";
            if (points >= _settings.GoldThreshold) return "Vàng";
            if (points >= _settings.SilverThreshold) return "Bạc";
            return "Đồng";
        }

        public static Color TierColor(int points)
        {
            if (points >= _settings.DiamondThreshold) return Color.FromArgb(14, 165, 233); // Sky Blue
            if (points >= _settings.GoldThreshold) return Color.FromArgb(234, 179, 8);   // Gold
            if (points >= _settings.SilverThreshold) return Color.FromArgb(100, 116, 139); // Silver
            return Color.FromArgb(180, 83, 9);                                           // Bronze
        }

        /// <summary>(Bg, Fg) dùng cho badge hạng trong lưới khách hàng.</summary>
        public static (Color Bg, Color Fg) TierBadgeColors(int points)
        {
            if (points >= _settings.DiamondThreshold) return (Color.FromArgb(224, 242, 254), Color.FromArgb(2, 132, 199));
            if (points >= _settings.GoldThreshold) return (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9));
            if (points >= _settings.SilverThreshold) return (Color.FromArgb(226, 232, 240), Color.FromArgb(71, 85, 105));
            return (Color.FromArgb(255, 237, 213), Color.FromArgb(154, 52, 18));
        }
    }
}
