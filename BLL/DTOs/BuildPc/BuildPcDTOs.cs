namespace BLL.DTOs.BuildPc
{
    // ------------------------------------------------------------------ Danh mục slot Build PC
    public enum PcSlot
    {
        CPU,
        Mainboard,
        RAM,
        Storage,
        GPU,
        PSU,
        Case,
        Cooling
    }

    // ------------------------------------------------------------------ Thông tin 1 lựa chọn linh kiện
    public record BuildPcItemDTO(
        int ProductId,
        string Name,
        decimal Price,
        int Stock,
        string? ImageUrl,
        PcSlot Slot,
        string? CategoryName,
        string? BrandName,
        string? Note,
        IReadOnlyDictionary<string, string>? Specs = null
    );

    // ------------------------------------------------------------------ Kết quả kiểm tra cấu hình
    public class BuildPcCheckResult
    {
        public bool IsValid { get; set; }
        public decimal TotalPrice { get; set; }
        public int EstimatedWatt { get; set; }
        public int RecommendedPsuWatt { get; set; }
        public int? PsuWatt { get; set; }
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<BuildPcItemDTO> SelectedItems { get; set; } = new();
    }

    // ------------------------------------------------------------------ Yêu cầu gợi ý theo ngân sách
    public record BuildPcSuggestRequest(
        decimal Budget,
        bool IncludeGpu = true
    );

    // ------------------------------------------------------------------ Kết quả gợi ý 1 phương án
    public class BuildPcSuggestPlan
    {
        public string PlanName { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal TotalPrice { get; set; }
        public decimal Remaining { get; set; }
        // false = thiếu ít nhất một linh kiện bắt buộc; không nên áp dụng phương án này.
        public bool IsComplete { get; set; }
        public List<BuildPcItemDTO> Items { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
    }

    // ------------------------------------------------------------------ Tổng kết quả gợi ý
    public class BuildPcSuggestResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public List<BuildPcSuggestPlan> Plans { get; set; } = new();
    }

    // ------------------------------------------------------------------ Danh sách sản phẩm theo slot
    public class BuildPcCatalogDTO
    {
        public List<BuildPcItemDTO> CPUs { get; set; } = new();
        public List<BuildPcItemDTO> Mainboards { get; set; } = new();
        public List<BuildPcItemDTO> RAMs { get; set; } = new();
        public List<BuildPcItemDTO> Storages { get; set; } = new();
        public List<BuildPcItemDTO> GPUs { get; set; } = new();
        public List<BuildPcItemDTO> PSUs { get; set; } = new();
        public List<BuildPcItemDTO> Cases { get; set; } = new();
        public List<BuildPcItemDTO> Coolings { get; set; } = new();

        public List<BuildPcItemDTO> GetBySlot(PcSlot slot) => slot switch
        {
            PcSlot.CPU       => CPUs,
            PcSlot.Mainboard => Mainboards,
            PcSlot.RAM       => RAMs,
            PcSlot.Storage   => Storages,
            PcSlot.GPU       => GPUs,
            PcSlot.PSU       => PSUs,
            PcSlot.Case      => Cases,
            PcSlot.Cooling   => Coolings,
            _                => new List<BuildPcItemDTO>()
        };
    }
}
