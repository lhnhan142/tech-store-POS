using BLL.DTOs.Customer;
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

        public CustomerService(ICustomerRepository customerRepo, IInvoiceRepository invoiceRepo)
        {
            _customerRepo = customerRepo;
            _invoiceRepo = invoiceRepo;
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

        public async Task<(int TotalCustomers, int VipCount, int TotalPoints)> GetStatsAsync()
        {
            var all = await _customerRepo.GetAllAsync();
            var list = all.Where(c => c.Phone != "0000000000").ToList();

            int totalCustomers = list.Count;
            int vipCount = list.Count(c => c.RewardPoints >= 500); // Hạng Vàng & Kim Cương
            int totalPoints = list.Sum(c => c.RewardPoints);

            return (totalCustomers, vipCount, totalPoints);
        }

        private static CustomerDto MapToDto(Customer c)
        {
            decimal totalSpent = 0;
            int totalInvoices = 0;

            if (c.Invoices != null && c.Invoices.Any())
            {
                totalSpent = c.Invoices.Where(i => i.Status == Common.Enums.InvoiceStatus.Paid).Sum(i => i.TotalAmount);
                totalInvoices = c.Invoices.Count(i => i.Status == Common.Enums.InvoiceStatus.Paid);
            }

            return new CustomerDto
            {
                Id = c.Id,
                Name = c.Name,
                Phone = c.Phone,
                RewardPoints = c.RewardPoints,
                CreatedAt = c.CreatedAt,
                TotalSpent = totalSpent,
                TotalInvoices = totalInvoices
            };
        }
    }
}
