using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DAL.Entities
{
    public class Customer
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public required string Name { get; set; }

        [Required, MaxLength(20)]
        public required string Phone { get; set; }

        public int RewardPoints { get; set; } = 0;

        /// <summary>Khóa lạc quan: chống mất điểm khi 2 đơn cùng cập nhật một khách.</summary>
        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        // Navigation
        [InverseProperty("Customer")]
        public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();

        public ICollection<CustomerPointTransaction> PointTransactions { get; set; } = new List<CustomerPointTransaction>();
    }
}
