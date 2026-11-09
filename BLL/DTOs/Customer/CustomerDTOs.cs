using System;
using System.Drawing;

namespace BLL.DTOs.Customer
{
    public class CustomerDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public int RewardPoints { get; set; }
        public DateTime? CreatedAt { get; set; }
        public decimal TotalSpent { get; set; }
        public int TotalInvoices { get; set; }

        public string TierName
        {
            get
            {
                if (RewardPoints >= 1000) return "Kim Cương";
                if (RewardPoints >= 500) return "Vàng";
                if (RewardPoints >= 100) return "Bạc";
                return "Đồng";
            }
        }

        public Color TierColor
        {
            get
            {
                if (RewardPoints >= 1000) return Color.FromArgb(14, 165, 233); // Sky Blue
                if (RewardPoints >= 500) return Color.FromArgb(234, 179, 8);   // Gold
                if (RewardPoints >= 100) return Color.FromArgb(100, 116, 139); // Silver
                return Color.FromArgb(180, 83, 9);                           // Bronze
            }
        }
    }

    public class CreateCustomerDto
    {
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
    }

    public class UpdateCustomerDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
    }

    public class CustomerInvoiceHistoryDto
    {
        public int InvoiceId { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public decimal SubTotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public int PointsEarned { get; set; }
    }
}
