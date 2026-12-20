using Common.Enums;
using System.ComponentModel.DataAnnotations;

namespace DAL.Entities
{
    /// <summary>
    /// Sổ cái biến động điểm thưởng. Mỗi dòng là một lần cộng/trừ điểm,
    /// có ReferenceType/ReferenceId để chống ghi trùng cho cùng một hóa đơn / yêu cầu trả hàng.
    /// </summary>
    public class CustomerPointTransaction
    {
        public int Id { get; set; }

        public int CustomerId { get; set; }
        public Customer Customer { get; set; } = null!;

        /// <summary>Hóa đơn phát sinh điểm (nếu có).</summary>
        public int? InvoiceId { get; set; }
        public Invoice? Invoice { get; set; }

        public PointTransactionType Type { get; set; }

        /// <summary>Số điểm thay đổi: dương = cộng, âm = trừ.</summary>
        public int PointsDelta { get; set; }

        /// <summary>Số dư của khách sau giao dịch này.</summary>
        public int BalanceAfter { get; set; }

        /// <summary>VD: "Invoice" / "ReturnRequest" / "Manual".</summary>
        [MaxLength(60)]
        public string? ReferenceType { get; set; }
        public int? ReferenceId { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }

        public int? CreatedByUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
