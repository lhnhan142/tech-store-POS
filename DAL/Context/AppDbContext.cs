using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using DAL.Entities; // Chứa các Models (User, Product, Order...)

namespace DAL.Context
{
    // Bắt buộc kế thừa DbContext từ EntityFrameworkCore
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        // Khai báo các bảng dữ liệu (DbSets)
        public DbSet<Role> Roles { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Attendance> Attendances { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Brand> Brands { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<ProductSpecification> ProductSpecifications { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<InventoryReceipt> InventoryReceipts { get; set; }
        public DbSet<InventoryReceiptDetail> InventoryReceiptDetails { get; set; }
        public DbSet<StockIssue> StockIssues { get; set; }
        public DbSet<StockIssueDetail> StockIssueDetails { get; set; }
        public DbSet<StockTake> StockTakes { get; set; }
        public DbSet<StockTakeDetail> StockTakeDetails { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<CustomerPointTransaction> CustomerPointTransactions { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderDetail> OrderDetails { get; set; }

        // DbSets cho Module Quản lý Hóa đơn & Đổi trả
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<InvoiceItem> InvoiceItems { get; set; }
        public DbSet<InvoicePayment> InvoicePayments { get; set; }
        public DbSet<ReturnRequest> ReturnRequests { get; set; }
        public DbSet<ReturnItem> ReturnItems { get; set; }
        public DbSet<ReturnAttachment> ReturnAttachments { get; set; }
        public DbSet<Refund> Refunds { get; set; }
        public DbSet<ReturnPolicy> ReturnPolicies { get; set; }
        public DbSet<StockMovement> StockMovements { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }

        // DbSets cho Module Quản lý Nhân sự & Tiền lương (Module 8 & 9)
        public DbSet<Employee> Employees { get; set; }
        public DbSet<Payroll> Payrolls { get; set; }
        public DbSet<PayrollDetail> PayrollDetails { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Nạp toàn bộ EntityTypeConfiguration của module
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

            // Seed data cơ bản cho Roles
            modelBuilder.Entity<Role>().HasData(
                new Role { Id = 1, Name = "Admin" },
                new Role { Id = 2, Name = "Quản lý" },
                new Role { Id = 3, Name = "Nhân viên bán hàng" },
                new Role { Id = 4, Name = "Nhân viên kho" }
            );

            // Sản phẩm: không cho xóa danh mục / thương hiệu đang có sản phẩm (khớp FK trong SQL)
            modelBuilder.Entity<Product>()
                .HasOne(p => p.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Product>()
                .HasOne(p => p.Brand)
                .WithMany(b => b.Products)
                .HasForeignKey(p => p.BrandId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ProductSpecification>()
                .HasOne(s => s.Product)
                .WithMany(p => p.Specifications)
                .HasForeignKey(s => s.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // Cấu hình Relationship tránh lỗi vòng lặp cascade delete
            modelBuilder.Entity<Order>()
                .HasOne(o => o.User)
                .WithMany()
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Không cho xóa nhà cung cấp đã có phiếu nhập (khớp FK trong PhuKienMayTinhDB.sql)
            modelBuilder.Entity<InventoryReceipt>()
                .HasOne(r => r.Supplier)
                .WithMany(s => s.InventoryReceipts)
                .HasForeignKey(r => r.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);

            // Phiếu xuất / kiểm kê: không xóa người lập hay sản phẩm đã nằm trong phiếu;
            // xóa phiếu thì xóa luôn các dòng chi tiết
            modelBuilder.Entity<StockIssue>()
                .HasOne(i => i.User)
                .WithMany()
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StockIssueDetail>()
                .HasOne(d => d.Issue)
                .WithMany(i => i.Details)
                .HasForeignKey(d => d.IssueId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StockIssueDetail>()
                .HasOne(d => d.Product)
                .WithMany()
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StockTake>()
                .HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StockTakeDetail>()
                .HasOne(d => d.StockTake)
                .WithMany(t => t.Details)
                .HasForeignKey(d => d.StockTakeId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StockTakeDetail>()
                .HasOne(d => d.Product)
                .WithMany()
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Invoice>()
                .Property(i => i.PointsDiscountAmount).HasPrecision(18, 2);
            modelBuilder.Entity<Invoice>()
                .Property(i => i.ShippingFee).HasPrecision(18, 2);

            // Sổ cái điểm thưởng: mỗi hóa đơn / yêu cầu trả chỉ được ghi một dòng cho mỗi loại.
            modelBuilder.Entity<CustomerPointTransaction>(e =>
            {
                e.HasOne(x => x.Customer)
                    .WithMany(c => c.PointTransactions)
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(x => x.Invoice)
                    .WithMany(i => i.PointTransactions)
                    .HasForeignKey(x => x.InvoiceId)
                    .OnDelete(DeleteBehavior.SetNull);

                e.HasIndex(x => new { x.CustomerId, x.CreatedAt });

                e.HasIndex(x => new { x.ReferenceType, x.ReferenceId, x.Type })
                    .IsUnique()
                    .HasFilter("[ReferenceType] IS NOT NULL");
            });
        }
    }
}