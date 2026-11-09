using DAL.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace DAL.Repositories.Interfaces
{
    public interface ICustomerRepository : IRepository<Customer>
    {
        Task<Customer?> GetByPhoneAsync(string phone);
        Task<bool> IsPhoneExistsAsync(string phone, int? excludeId = null);
        Task<IEnumerable<Customer>> SearchAsync(string? keyword);
        Task<Customer?> GetWithInvoicesAsync(int id);
        Task<int> AddPointsAsync(int customerId, int points);
    }
}
