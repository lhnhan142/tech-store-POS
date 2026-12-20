using Common.Enums;

namespace BLL.DTOs.Invoice
{
    /// <summary>
    /// DTO tạo hóa đơn bán lẻ trực tiếp từ màn hình POS.
    /// </summary>
    public sealed record CreateSaleInvoiceDto(
        int? CustomerId,
        decimal SubTotal,
        decimal DiscountAmount,
        decimal TotalAmount,
        PaymentMethod PaymentMethod,
        IReadOnlyList<CreateSaleInvoiceItemDto> Items,
        bool IsShipping = false,
        decimal ShippingFee = 0,
        string? ShippingAddress = null,
        string? Note = null,
        int PointsToUse = 0,
        decimal PointsDiscountAmount = 0
    );

    /// <summary>Kết quả tạo hóa đơn POS, kèm điểm đã tích/đã dùng trong cùng transaction.</summary>
    public sealed record SaleInvoiceResultDto(
        string InvoiceNo,
        int EarnedPoints,
        int RedeemedPoints,
        int BalanceAfter
    );

    /// <summary>
    /// Chi tiết từng món trong hóa đơn bán lẻ.
    /// </summary>
    public sealed record CreateSaleInvoiceItemDto(
        int ProductId,
        string ProductName,
        int Qty,
        decimal UnitPrice,
        decimal DiscountAlloc,
        decimal LineTotal
    );
}
