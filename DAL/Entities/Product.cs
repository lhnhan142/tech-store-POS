using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DAL.Entities
{
    public class Product
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(200)]
        public required string Name { get; set; }

        [MaxLength(50)]
        public string? Barcode { get; set; } // Thêm ? vì có thể null

        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        public int StockQuantity { get; set; }

        public string? ImageUrl { get; set; } // Thêm ? vì có thể null

        public int CategoryId { get; set; }
        [ForeignKey("CategoryId")]
        public Category? Category { get; set; }

        // Thương hiệu (không bắt buộc)
        public int? BrandId { get; set; }
        [ForeignKey("BrandId")]
        public Brand? Brand { get; set; }

        // Thông số kỹ thuật (Socket, DDR4/DDR5, Công suất PSU...)
        public ICollection<ProductSpecification>? Specifications { get; set; }
    }
}