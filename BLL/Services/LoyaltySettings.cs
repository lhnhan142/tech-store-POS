namespace BLL.Services
{
    /// <summary>
    /// Cấu hình chương trình thành viên, đọc từ mục "Loyalty" trong appsettings.json.
    /// </summary>
    public class LoyaltySettings
    {
        /// <summary>Khách lẻ vãng lai: không tích, không dùng điểm.</summary>
        public string WalkInPhone { get; set; } = "0000000000";
        public int WalkInCustomerId { get; set; } = 4;

        /// <summary>Cứ bao nhiêu tiền hàng sau chiết khấu được 1 điểm.</summary>
        public decimal VndPerEarnPoint { get; set; } = 100_000m;

        /// <summary>1 điểm dùng được bao nhiêu tiền khi thanh toán.</summary>
        public decimal VndPerRedeemPoint { get; set; } = 1_000m;

        /// <summary>Ngưỡng điểm các hạng: Đồng / Bạc / Vàng / Kim Cương.</summary>
        public int SilverThreshold { get; set; } = 100;
        public int GoldThreshold { get; set; } = 500;
        public int DiamondThreshold { get; set; } = 1000;

        /// <summary>Số điểm tối thiểu để tính là VIP trong thống kê.</summary>
        public int VipThreshold { get; set; } = 500;
    }
}
