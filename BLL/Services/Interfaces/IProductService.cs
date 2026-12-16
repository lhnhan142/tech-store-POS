using BLL.DTOs;

namespace BLL.Services.Interfaces
{
    public interface IProductService
    {
        Task<IReadOnlyList<ProductListItemDTO>> GetAllAsync();

        /// <summary>Sản phẩm kèm danh mục/thương hiệu/thông số để so sánh (tối đa chọn 3).</summary>
        Task<IReadOnlyList<ProductCompareDTO>> GetCompareItemsAsync();

        Task<int> CreateAsync(ProductInputDTO input);

        Task UpdateAsync(int id, ProductInputDTO input);

        Task DeleteAsync(int id);

        /// <summary>
        /// Chép ảnh người dùng chọn vào thư mục ảnh sản phẩm, trả về TÊN FILE để lưu vào Product.ImageUrl.
        /// </summary>
        string SaveImage(string sourcePath);
    }
}
