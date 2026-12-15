using BLL.DTOs.BuildPc;

namespace BLL.Services.Interfaces
{
    /// <summary>
    /// Service tư vấn Build PC / cấu hình máy tính.
    /// Ánh xạ sản phẩm theo slot linh kiện, kiểm tra tương thích & công suất, gợi ý theo ngân sách.
    /// </summary>
    public interface IBuildPcService
    {
        /// <summary>Lấy toàn bộ sản phẩm còn tồn kho phân theo từng slot linh kiện.</summary>
        Task<BuildPcCatalogDTO> GetCatalogAsync();

        /// <summary>Kiểm tra cấu hình đang chọn: đủ slot bắt buộc, tương thích socket/RAM, công suất PSU.</summary>
        BuildPcCheckResult CheckConfig(IDictionary<PcSlot, BuildPcItemDTO?> selected);

        /// <summary>Gợi ý các phương án xây dựng PC phù hợp với ngân sách.</summary>
        Task<BuildPcSuggestResponse> SuggestAsync(BuildPcSuggestRequest request);
    }
}
