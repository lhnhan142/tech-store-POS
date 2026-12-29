using BLL.DTOs.Customer;
using BLL.Helpers;
using BLL.Services.Interfaces;
using DAL.Entities;
using DAL.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BLL.Services.Implementations
{
    public class CustomerService : ICustomerService
    {
        private readonly ICustomerRepository _customerRepo;
        private readonly IInvoiceRepository _invoiceRepo;
        private readonly IUnitOfWork _uow;
        private readonly ICurrentUserService? _currentUser;

        public CustomerService(
            ICustomerRepository customerRepo,
            IInvoiceRepository invoiceRepo,
            IUnitOfWork uow,
            ICurrentUserService? currentUser = null)
        {
            _customerRepo = customerRepo;
            _invoiceRepo = invoiceRepo;
            _uow = uow;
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

            // Khách lẻ mặc định không được xóa
            if (customer.Phone == LoyaltyRules.WalkInPhone || customer.Id == LoyaltyRules.WalkInCustomerId)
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
                PointsEarned = i.PointsEarned
            }).ToList();
        }

        public async Task<IEnumerable<CustomerPointHistoryDto>> GetPointHistoryAsync(int customerId)
        {
            // Lịch sử đọc từ sổ cái thật, không dựng lại từ hóa đơn như trước.
            var ledger = await _uow.CustomerPointTransactions.FindAsync(x => x.CustomerId == customerId);
            return ledger
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new CustomerPointHistoryDto
                {
                    CreatedAt = x.CreatedAt,
                    Title = TitleOf(x.Type),
                    Note = x.Note,
                    PointsDelta = x.PointsDelta,
                    BalanceAfter = x.BalanceAfter,
                    Source = x.ReferenceType ?? "Manual"
                })
                .ToList();
        }

        private static string TitleOf(Common.Enums.PointTransactionType type) => type switch
        {
            Common.Enums.PointTransactionType.Earn => "Tích điểm mua hàng",
            Common.Enums.PointTransactionType.Redeem => "Dùng điểm thanh toán",
            Common.Enums.PointTransactionType.ManualAdjust => "Điều chỉnh điểm thủ công",
            Common.Enums.PointTransactionType.ReturnAdjust => "Trả hàng - điều chỉnh điểm",
            Common.Enums.PointTransactionType.CancelAdjust => "Hủy hóa đơn - điều chỉnh điểm",
            _ => "Biến động điểm"
        };

        public async Task<CustomerDto> AdjustPointsAsync(int customerId, int pointsDelta, string reason)
        {
            if (pointsDelta == 0)
                throw new ArgumentException("Số điểm điều chỉnh phải khác 0.");

            int userId = _currentUser != null && _currentUser.UserId > 0 ? _currentUser.UserId : 1;
            await _uow.ExecuteInTransactionAsync(async () =>
            {
                await PointLedger.ApplyManualAdjustAsync(_uow, customerId, pointsDelta, reason, userId);
                await _uow.SaveChangesAsync();
            });

            var customer = await _customerRepo.GetWithInvoicesAsync(customerId);
            return MapToDto(customer ?? await _customerRepo.GetByIdAsync(customerId)
                ?? throw new KeyNotFoundException($"Không tìm thấy khách hàng ID {customerId}."));
        }

        public async Task<(int TotalCustomers, int VipCount, int TotalPoints)> GetStatsAsync()
        {
            var stats = await GetDetailedStatsAsync();
            return (stats.TotalCustomers, stats.VipCount, stats.TotalPoints);
        }

        public async Task<CustomerStatsDto> GetDetailedStatsAsync()
        {
            var all = await _customerRepo.GetAllAsync();
            var list = all.Where(c => c.Phone != LoyaltyRules.WalkInPhone).ToList();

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
                VipCount = list.Count(c => c.RewardPoints >= LoyaltyRules.Settings.VipThreshold),
                TotalPoints = list.Sum(c => c.RewardPoints)
            };
        }

        private static CustomerDto MapToDto(Customer c)
        {
            decimal totalSpent = 0;
            int totalInvoices = 0;
            DateTime? lastPurchase = null;

            if (c.Invoices != null && c.Invoices.Any())
            {
                // Hóa đơn trả hàng một phần vẫn là một lần mua: tính vào số đơn / lần mua gần nhất,
                // tổng chi tiêu trừ đi số tiền đã hoàn của các yêu cầu đổi trả đã hoàn tất.
                var paidInvoices = c.Invoices
                    .Where(i => i.Status == Common.Enums.InvoiceStatus.Paid
                             || i.Status == Common.Enums.InvoiceStatus.PartiallyReturned)
                    .ToList();
                totalSpent = paidInvoices.Sum(i => i.TotalAmount - (i.ReturnRequests?
                    .Where(r => r.Status == Common.Enums.ReturnStatus.Completed)
                    .Sum(r => r.TotalRefund) ?? 0m));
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
