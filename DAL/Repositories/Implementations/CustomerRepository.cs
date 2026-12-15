using DAL.Context;
using DAL.Entities;
using DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DAL.Repositories.Implementations
{
    public class CustomerRepository : Repository<Customer>, ICustomerRepository
    {
        public CustomerRepository(AppDbContext context) : base(context)
        {
        }

        public async Task<Customer?> GetByPhoneAsync(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return null;
            var cleanPhone = phone.Trim();
            return await _dbSet.FirstOrDefaultAsync(c => c.Phone == cleanPhone);
        }

        public async Task<bool> IsPhoneExistsAsync(string phone, int? excludeId = null)
        {
            if (string.IsNullOrWhiteSpace(phone)) return false;
            var cleanPhone = phone.Trim();
            var query = _dbSet.AsQueryable();
            if (excludeId.HasValue)
            {
                query = query.Where(c => c.Id != excludeId.Value);
            }
            return await query.AnyAsync(c => c.Phone == cleanPhone);
        }

        public async Task<IEnumerable<Customer>> SearchAsync(string? keyword)
        {
            var query = _dbSet.Include(c => c.Invoices).AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim().ToLower();
                query = query.Where(c => c.Name.ToLower().Contains(kw) || c.Phone.Contains(kw));
            }

            return await query.OrderByDescending(c => c.RewardPoints).ToListAsync();
        }

        public async Task<Customer?> GetWithInvoicesAsync(int id)
        {
            return await _dbSet
                .Include(c => c.Invoices)
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<int> AddPointsAsync(int customerId, int points)
        {
            if (points <= 0) return 0;
            var customer = await _dbSet.FindAsync(customerId);
            if (customer != null)
            {
                customer.RewardPoints += points;
                customer.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return customer.RewardPoints;
            }
            return 0;
        }
    }
}
