namespace BLL.DTOs
{
    /// <summary>Dữ liệu tối thiểu để hiển thị bảng so sánh sản phẩm (tối đa 3).</summary>
    public sealed record ProductCompareDTO(
        int Id,
        string Name,
        string? Barcode,
        decimal Price,
        int Stock,
        string? ImageFile,
        int CategoryId,
        string CategoryName,
        string? BrandName,
        IReadOnlyDictionary<string, string> Specs);
}
