using BLL.DTOs.Customer;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BLL.Services.Interfaces
{
    public interface ICustomerService
    {
        Task<IEnumerable<CustomerDto>> GetAllCustomersAsync();
        Task<CustomerDto?> GetCustomerByIdAsync(int id);
        Task<CustomerDto?> GetCustomerByPhoneAsync(string phone);
        Task<IEnumerable<CustomerDto>> SearchCustomersAsync(string? keyword);
        Task<CustomerDto> CreateCustomerAsync(CreateCustomerDto dto);
        Task<CustomerDto> UpdateCustomerAsync(UpdateCustomerDto dto);
        Task<bool> DeleteCustomerAsync(int id);
        Task<IEnumerable<CustomerInvoiceHistoryDto>> GetPurchaseHistoryAsync(int customerId);
        Task<IEnumerable<CustomerPointHistoryDto>> GetPointHistoryAsync(int customerId);
        Task<int> EarnRewardPointsAsync(int customerId, decimal invoiceTotal);
        Task<CustomerDto> AdjustPointsAsync(int customerId, int pointsDelta, string reason);
        Task<(int TotalCustomers, int VipCount, int TotalPoints)> GetStatsAsync();
        Task<CustomerStatsDto> GetDetailedStatsAsync();
    }
}
