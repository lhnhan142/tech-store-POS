using BLL.DTOs.Customer;
using BLL.Services.Interfaces;
using DAL.Entities;
using DAL.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace BLL.Services.Implementations
{
    public class CustomerService : ICustomerService
    {
        private const string PointAuditEntityType = "CustomerPoints";
        private readonly ICustomerRepository _customerRepo;
        private readonly IInvoiceRepository _invoiceRepo;
        private readonly IRepository<AuditLog>? _auditLogRepo;
        private readonly ICurrentUserService? _currentUser;

        public CustomerService(
            ICustomerRepository customerRepo,
            IInvoiceRepository invoiceRepo,
            IRepository<AuditLog>? auditLogRepo = null,
            ICurrentUserService? currentUser = null)
        {
            _customerRepo = customerRepo;
            _invoiceRepo = invoiceRepo;
            _auditLogRepo = auditLogRepo;
            _currentUser = currentUser;
        }

        public async Task<IEnumerable<CustomerDto>> GetAllCustomersAsync()
        {
            return await SearchCustomersAsync(null);
        }

        public async Task<CustomerDto?> GetCustomerByIdAsync(int id)
        {
            var customer = await _customerRepo.GetWithInvoicesAsync(id);
            if (customer == null) return null;

            return MapToDto(customer);
        }

        public async Task<CustomerDto?> GetCustomerByPhoneAsync(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return null;
            var customer = await _customerRepo.GetByPhoneAsync(phone);
            if (customer == null) return null;

            var withInvoices = await _customerRepo.GetWithInvoicesAsync(customer.Id);
            return MapToDto(withInvoices ?? customer);
        }

        public async Task<IEnumerable<CustomerDto>> SearchCustomersAsync(string? keyword)
        {
            var customers = await _customerRepo.SearchAsync(keyword);
            return customers.Select(MapToDto).ToList();
        }

        public async Task<CustomerDto> CreateCustomerAsync(CreateCustomerDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new ArgumentException("Tên khách hàng không được để trống.");

            var cleanPhone = dto.Phone?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(cleanPhone))
                throw new ArgumentException("Số điện thoại không được để trống.");

            if (await _customerRepo.IsPhoneExistsAsync(cleanPhone))
                throw new InvalidOperationException($"Số điện thoại '{cleanPhone}' đã tồn tại trong hệ thống.");

            var customer = new Customer
            {
                Name = dto.Name.Trim(),
                Phone = cleanPhone,
                RewardPoints = 0,
                CreatedAt = DateTime.UtcNow
            };

            await _customerRepo.AddAsync(customer);
            await _customerRepo.SaveChangesAsync();

            return MapToDto(customer);
        }

        public async Task<CustomerDto> UpdateCustomerAsync(UpdateCustomerDto dto)
        {
            var customer = await _customerRepo.GetByIdAsync(dto.Id);
            if (customer == null)
                throw new KeyNotFoundException($"Không tìm thấy khách hàng ID {dto.Id}.");

            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new ArgumentException("Tên khách hàng không được để trống.");

            var cleanPhone = dto.Phone?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(cleanPhone))
                throw new ArgumentException("Số điện thoại không được để trống.");

            if (await _customerRepo.IsPhoneExistsAsync(cleanPhone, dto.Id))
                throw new InvalidOperationException($"Số điện thoại '{cleanPhone}' đã được sử dụng bởi khách hàng khác.");

            customer.Name = dto.Name.Trim();
            customer.Phone = cleanPhone;
            customer.UpdatedAt = DateTime.UtcNow;

            _customerRepo.Update(customer);
            await _customerRepo.SaveChangesAsync();

            var withInvoices = await _customerRepo.GetWithInvoicesAsync(customer.Id);
            return MapToDto(withInvoices ?? customer);
        }

        public async Task<bool> DeleteCustomerAsync(int id)
        {
            var customer = await _customerRepo.GetWithInvoicesAsync(id);
            if (customer == null) return false;

            // Khách lẻ mặc định (Id: 4 hoặc SĐT 0000000000) không được xóa
            if (customer.Phone == "0000000000" || customer.Id == 4)
                throw new InvalidOperationException("Không thể xóa tài khoản Khách lẻ mặc định của hệ thống.");

            if (customer.Invoices != null && customer.Invoices.Any())
                throw new InvalidOperationException("Khách hàng đã có phát sinh hóa đơn bán hàng, không thể xóa để đảm bảo toàn vẹn dữ liệu sổ sách.");

            _customerRepo.Delete(customer);
            await _customerRepo.SaveChangesAsync();
            return true;
        }

        public async Task<IEnumerable<CustomerInvoiceHistoryDto>> GetPurchaseHistoryAsync(int customerId)
        {
            var invoices = await _invoiceRepo.FindAsync(i => i.CustomerId == customerId);
            return invoices.OrderByDescending(i => i.CreatedAt).Select(i => new CustomerInvoiceHistoryDto
            {
                InvoiceId = i.Id,
                InvoiceNo = i.InvoiceNo,
                CreatedAt = i.CreatedAt,
                SubTotal = i.SubTotal,
                DiscountAmount = i.DiscountAmount,
                TotalAmount = i.TotalAmount,
                PaymentMethod = i.Payments != null && i.Payments.Any() ? i.Payments.First().Method.ToString() : "Tiền mặt",
                PointsEarned = (int)Math.Floor(i.TotalAmount / 100_000m)
            }).ToList();
        }

        public async Task<IEnumerable<CustomerPointHistoryDto>> GetPointHistoryAsync(int customerId)
        {
            var items = new List<CustomerPointHistoryDto>();

            var invoices = await _invoiceRepo.FindAsync(i => i.CustomerId == customerId && i.Status == Common.Enums.InvoiceStatus.Paid);
            foreach (var inv in invoices)
            {
                int pts = (int)Math.Floor(inv.TotalAmount / 100_000m);
                if (pts > 0)
                {
                    items.Add(new CustomerPointHistoryDto
                    {
                        CreatedAt = inv.CreatedAt,
                        Title = $"{inv.InvoiceNo} - Mua hàng",
                        Note = $"Giá trị đơn {inv.TotalAmount:N0}đ",
                        PointsDelta = pts,
                        Source = "Invoice"
                    });
                }
            }

            if (_auditLogRepo != null)
            {
                var logs = await _auditLogRepo.FindAsync(a => a.EntityType == PointAuditEntityType && a.EntityId == customerId);
                foreach (var log in logs)
                {
                    var (delta, reason) = ParsePointAuditPayload(log.NewValues);
                    if (delta == 0) continue;

                    string defaultTitle = delta > 0 ? "Cộng điểm thưởng" : "Trừ / Đổi điểm thưởng";
                    items.Add(new CustomerPointHistoryDto
                    {
                        CreatedAt = log.CreatedAt,
                        Title = string.IsNullOrWhiteSpace(reason) ? defaultTitle : reason,
                        Note = delta > 0 ? "Điều chỉnh cộng điểm" : "Điều chỉnh trừ điểm",
                        PointsDelta = delta,
                        Source = "Manual"
                    });
                }
            }

            return items.OrderByDescending(x => x.CreatedAt).ToList();
        }

        public async Task<int> EarnRewardPointsAsync(int customerId, decimal invoiceTotal)
        {
            if (customerId <= 0 || invoiceTotal <= 0) return 0;

            // Không tích điểm cho khách lẻ vãng lai (Phone: 0000000000)
            var customer = await _customerRepo.GetByIdAsync(customerId);
            if (customer == null || customer.Phone == "0000000000") return 0;

            // Quy tắc: 100.000 VNĐ = 1 điểm thưởng
            int pointsEarned = (int)Math.Floor(invoiceTotal / 100_000m);
            if (pointsEarned > 0)
            {
                await _customerRepo.AddPointsAsync(customerId, pointsEarned);
            }
            return pointsEarned;
        }

        public async Task<CustomerDto> AdjustPointsAsync(int customerId, int pointsDelta, string reason)
        {
            if (pointsDelta == 0)
                throw new ArgumentException("Số điểm điều chỉnh phải khác 0.");

            var customer = await _customerRepo.GetByIdAsync(customerId);
            if (customer == null)
                throw new KeyNotFoundException($"Không tìm thấy khách hàng ID {customerId}.");

            if (customer.Phone == "0000000000")
                throw new InvalidOperationException("Không thể điều chỉnh điểm cho Khách lẻ vãng lai.");

            int oldPoints = customer.RewardPoints;
            int newPoints = oldPoints + pointsDelta;
            if (newPoints < 0)
                throw new InvalidOperationException($"Khách hàng chỉ còn {oldPoints:N0} điểm, không đủ để trừ {Math.Abs(pointsDelta):N0} điểm.");

            customer.RewardPoints = newPoints;
            customer.UpdatedAt = DateTime.UtcNow;

            _customerRepo.Update(customer);
            await _customerRepo.SaveChangesAsync();

            if (_auditLogRepo != null)
            {
                try
                {
                    string cleanReason = string.IsNullOrWhiteSpace(reason)
                        ? (pointsDelta > 0 ? "Cộng điểm thưởng" : "Trừ điểm thưởng")
                        : reason.Trim();

                    await _auditLogRepo.AddAsync(new AuditLog
                    {
                        Action = pointsDelta > 0 ? "EARN_POINTS" : "DEDUCT_POINTS",
                        EntityType = PointAuditEntityType,
                        EntityId = customer.Id,
                        OldValues = JsonSerializer.Serialize(new { Points = oldPoints }),
                        NewValues = JsonSerializer.Serialize(new { Points = newPoints, Delta = pointsDelta, Reason = cleanReason }),
                        UserId = _currentUser != null && _currentUser.UserId > 0 ? _currentUser.UserId : 1,
                        CreatedAt = DateTime.Now
                    });
                    await _auditLogRepo.SaveChangesAsync();
                }
                catch
                {
                    // Không làm hỏng thao tác cập nhật điểm nếu log kiểm toán lỗi
                }
            }

            var withInvoices = await _customerRepo.GetWithInvoicesAsync(customer.Id);
            return MapToDto(withInvoices ?? customer);
        }

        public async Task<(int TotalCustomers, int VipCount, int TotalPoints)> GetStatsAsync()
        {
            var stats = await GetDetailedStatsAsync();
            return (stats.TotalCustomers, stats.VipCount, stats.TotalPoints);
        }

        public async Task<CustomerStatsDto> GetDetailedStatsAsync()
        {
            var all = await _customerRepo.GetAllAsync();
            var list = all.Where(c => c.Phone != "0000000000").ToList();

            var now = DateTime.Now;
            var thisMonthStart = new DateTime(now.Year, now.Month, 1);
            var lastMonthStart = thisMonthStart.AddMonths(-1);

            int newThisMonth = list.Count(c =>
            {
                if (!c.CreatedAt.HasValue) return false;
                var local = c.CreatedAt.Value.Kind == DateTimeKind.Utc ? c.CreatedAt.Value.ToLocalTime() : c.CreatedAt.Value;
                return local >= thisMonthStart;
            });

            int newLastMonth = list.Count(c =>
            {
                if (!c.CreatedAt.HasValue) return false;
                var local = c.CreatedAt.Value.Kind == DateTimeKind.Utc ? c.CreatedAt.Value.ToLocalTime() : c.CreatedAt.Value;
                return local >= lastMonthStart && local < thisMonthStart;
            });

            int priorTotal = list.Count - newThisMonth;
            double? totalGrowth = priorTotal > 0 ? Math.Round(newThisMonth * 100.0 / priorTotal, 1) : null;
            double? newGrowth = newLastMonth > 0 ? Math.Round((newThisMonth - newLastMonth) * 100.0 / newLastMonth, 1) : null;

            return new CustomerStatsDto
            {
                TotalCustomers = list.Count,
                NewCustomersThisMonth = newThisMonth,
                TotalGrowthPercent = totalGrowth,
                NewCustomerGrowthPercent = newGrowth,
                VipCount = list.Count(c => c.RewardPoints >= 500),
                TotalPoints = list.Sum(c => c.RewardPoints)
            };
        }

        private static (int Delta, string Reason) ParsePointAuditPayload(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return (0, string.Empty);
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                int delta = root.TryGetProperty("Delta", out var dProp) ? dProp.GetInt32() : 0;
                string reason = root.TryGetProperty("Reason", out var rProp) ? (rProp.GetString() ?? string.Empty) : string.Empty;
                return (delta, reason);
            }
            catch
            {
                return (0, string.Empty);
            }
        }

        private static CustomerDto MapToDto(Customer c)
        {
            decimal totalSpent = 0;
            int totalInvoices = 0;
            DateTime? lastPurchase = null;

            if (c.Invoices != null && c.Invoices.Any())
            {
                var paidInvoices = c.Invoices.Where(i => i.Status == Common.Enums.InvoiceStatus.Paid).ToList();
                totalSpent = paidInvoices.Sum(i => i.TotalAmount);
                totalInvoices = paidInvoices.Count;
                lastPurchase = paidInvoices
                    .OrderByDescending(i => i.CreatedAt)
                    .Select(i => (DateTime?)i.CreatedAt)
                    .FirstOrDefault();
            }

            return new CustomerDto
            {
                Id = c.Id,
                Name = c.Name,
                Phone = c.Phone,
                RewardPoints = c.RewardPoints,
                CreatedAt = c.CreatedAt,
                LastPurchaseDate = lastPurchase,
                TotalSpent = totalSpent,
                TotalInvoices = totalInvoices
            };
        }
    }
}
