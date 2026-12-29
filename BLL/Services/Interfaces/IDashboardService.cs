using BLL.DTOs.Dashboard;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BLL.Services.Interfaces
{
    public interface IDashboardService
    {
        /// <summary>Tổng quan. Có fromDate/toDate thì doanh thu và số đơn chỉ tính trong khoảng đó.</summary>
        Task<DashboardSummaryDto> GetSummaryAsync(DateTime? fromDate = null, DateTime? toDate = null);
        Task<IReadOnlyList<RevenueChartPointDto>> GetDailyRevenueChartAsync(DateTime fromDate, DateTime toDate);
        Task<IReadOnlyList<RevenueChartPointDto>> GetMonthlyRevenueChartAsync(int year);
        Task<IReadOnlyList<TopSellingProductDto>> GetTopSellingProductsAsync(DateTime fromDate, DateTime toDate, int top = 5);
        Task<IReadOnlyList<StockCategorySummaryDto>> GetStockByCategoryAsync();
    }
}
