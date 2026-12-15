using BLL.DTOs.BuildPc;
using BLL.Services.Interfaces;
using DAL.Entities;
using DAL.Repositories.Interfaces;
using System.Text.RegularExpressions;

namespace BLL.Services.Implementations
{
    /// <summary>
    /// Triển khai IBuildPcService.
    /// Đọc thông số kỹ thuật trực tiếp từ bảng ProductSpecifications (Socket, DDR4/5, Công suất,
    /// Kích thước Mainboard/Case, Chiều dài VGA, Socket tản nhiệt), có fallback phân tích theo tên.
    /// </summary>
    public class BuildPcService : IBuildPcService
    {
        private static readonly (string[] Keywords, PcSlot Slot)[] CategorySlotMap =
        {
            (new[] { "cpu", "vi xử lý", "bộ xử lý", "processor" },                PcSlot.CPU),
            (new[] { "mainboard", "bo mạch chủ", "motherboard" },                  PcSlot.Mainboard),
            (new[] { "ram", "bộ nhớ", "memory" },                                  PcSlot.RAM),
            (new[] { "ssd", "hdd", "ổ cứng", "storage", "nvme" },                 PcSlot.Storage),
            (new[] { "gpu", "vga", "card đồ họa", "card màn hình", "graphic" },    PcSlot.GPU),
            (new[] { "psu", "nguồn", "power supply" },                             PcSlot.PSU),
            (new[] { "vỏ case", "case", "vỏ máy", "thùng máy", "chassis" },        PcSlot.Case),
            (new[] { "tản nhiệt", "cooling", "aio", "water cool" },                PcSlot.Cooling),
        };

        private static readonly (string[] Keywords, PcSlot Slot)[] ProductNameSlotMap =
        {
            (new[] { "ssd", "hdd", "nvme", "ổ cứng", "980 pro", "970 evo", "sn850", "kc3000" }, PcSlot.Storage),
            (new[] { "ram ", "ddr4", "ddr5", "vengeance", "trident z", "fury beast" },          PcSlot.RAM),
            (new[] { "mainboard", "b660", "b760", "h610", "z690", "z790", "b550", "b650", "x670", "a520" }, PcSlot.Mainboard),
            (new[] { "rtx ", "gtx ", "rx ", "radeon", "geforce", "card màn hình", "vga" },      PcSlot.GPU),
            (new[] { "nguồn", "psu", "80 plus", "650w", "750w", "850w", "550w", "600w", "1000w" }, PcSlot.PSU),
            (new[] { "tản nhiệt", "aio", "heatsink", "hyper 212", "ak400", "ak620" },           PcSlot.Cooling),
            (new[] { "case ", "vỏ case", "thùng máy", "mid tower", "mini tower" },              PcSlot.Case),
            (new[] { "cpu ", "core i3", "core i5", "core i7", "core i9", "ryzen 3", "ryzen 5", "ryzen 7", "ryzen 9", "pentium", "celeron" }, PcSlot.CPU),
        };

        private static readonly PcSlot[] RequiredSlots = { PcSlot.CPU, PcSlot.Mainboard, PcSlot.RAM, PcSlot.Storage, PcSlot.PSU };

        private static readonly Regex NumberRegex = new(@"\d+", RegexOptions.Compiled);
        private static readonly Regex UnitNumberRegex = new(@"(\d+(?:\.\d+)?)\s*(mm|w\b)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SocketTokenRegex = new(@"(LGA\s*\d+|AM\s*\d+|SP\d+|TR4|sTRX4)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        // Không giới hạn ở một danh sách công suất cố định (ví dụ 900W trước đây bị bỏ qua).
        private static readonly Regex WattRegex = new(@"\b(\d{3,4})\s*w\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly IProductRepository _productRepo;

        public BuildPcService(IProductRepository productRepo)
        {
            _productRepo = productRepo;
        }

        // ================================================================ GetCatalogAsync
        public async Task<BuildPcCatalogDTO> GetCatalogAsync()
        {
            var products = await _productRepo.GetAllWithSpecsAsync();
            var catalog = new BuildPcCatalogDTO();

            foreach (var p in products.Where(x => x.StockQuantity > 0).OrderBy(x => x.Price).ThenBy(x => x.Name))
            {
                var categoryName = p.Category?.Name ?? "";
                var slot = MapToSlot(categoryName, p.Name);
                if (slot == null) continue;

                var specsDict = BuildSpecsDictionary(p.Specifications);
                var note = BuildQuickNote(p.Name, slot.Value, specsDict);

                var item = new BuildPcItemDTO(
                    p.Id,
                    p.Name,
                    p.Price,
                    p.StockQuantity,
                    p.ImageUrl,
                    slot.Value,
                    categoryName,
                    p.Brand?.Name,
                    note,
                    specsDict);

                catalog.GetBySlot(slot.Value).Add(item);
            }

            return catalog;
        }

        // ================================================================ CheckConfig
        public BuildPcCheckResult CheckConfig(IDictionary<PcSlot, BuildPcItemDTO?> selected)
        {
            var result = new BuildPcCheckResult();
            result.SelectedItems = selected.Values.Where(v => v != null).Select(v => v!).ToList();
            result.TotalPrice = result.SelectedItems.Sum(i => i.Price);

            if (result.SelectedItems.Count == 0)
            {
                result.Errors.Add("Chưa chọn linh kiện nào. Vui lòng chọn ít nhất các linh kiện bắt buộc (CPU, Mainboard, RAM, Ổ cứng, Nguồn).");
                result.IsValid = false;
                return result;
            }

            // 1. Slot bắt buộc
            foreach (var slot in RequiredSlots)
            {
                if (!selected.TryGetValue(slot, out var item) || item == null)
                    result.Errors.Add($"Thiếu {SlotLabel(slot)} (bắt buộc).");
            }

            // 2. Tồn kho
            foreach (var item in result.SelectedItems)
            {
                if (item.Stock <= 0)
                    result.Errors.Add($"\"{item.Name}\" đã hết hàng trong kho.");
                else if (item.Stock <= 3)
                    result.Warnings.Add($"\"{item.Name}\" sắp hết hàng (chỉ còn {item.Stock} chiếc).");
            }

            selected.TryGetValue(PcSlot.CPU, out var cpu);
            selected.TryGetValue(PcSlot.Mainboard, out var mainboard);
            selected.TryGetValue(PcSlot.RAM, out var ram);
            selected.TryGetValue(PcSlot.GPU, out var gpu);
            selected.TryGetValue(PcSlot.PSU, out var psu);
            selected.TryGetValue(PcSlot.Case, out var pcCase);
            selected.TryGetValue(PcSlot.Cooling, out var cooling);

            // 3. Socket CPU ↔ Mainboard
            var cpuSocket = GetSocket(cpu);
            var mbSocket = GetSocket(mainboard);
            if (cpu != null && mainboard != null && cpuSocket != null && mbSocket != null &&
                !SocketEquals(cpuSocket, mbSocket))
            {
                result.Errors.Add($"Xung đột Socket: CPU dùng {cpuSocket}, trong khi Mainboard hỗ trợ {mbSocket}.");
            }

            // 4. Loại RAM ↔ Mainboard
            var ramType = GetRamType(ram, isMainboard: false);
            var mbRamType = GetRamType(mainboard, isMainboard: true);
            if (ram != null && mainboard != null && ramType != null && mbRamType != null &&
                !RamCompatible(ramType, mbRamType))
            {
                result.Errors.Add($"Xung đột RAM: RAM chuẩn {ramType}, không khớp với Mainboard hỗ trợ {mbRamType}.");
            }

            // 5. Kích thước Mainboard ↔ Vỏ Case
            if (mainboard != null && pcCase != null)
            {
                var mbForm = GetSpec(mainboard, "Form factor", "Kích thước");
                var caseSupport = GetSpec(pcCase, "Hỗ trợ mainboard", "Hỗ trợ form factor");
                if (!CaseSupportsFormFactor(mbForm, caseSupport))
                {
                    result.Errors.Add($"Mainboard chuẩn {mbForm} không lắp vừa vỏ case \"{pcCase.Name}\" (hỗ trợ: {caseSupport}).");
                }
            }

            // 6. Chiều dài VGA ↔ Vỏ Case
            if (gpu != null && pcCase != null)
            {
                var vgaLen = ParseFirstInt(GetSpec(gpu, "Chiều dài"));
                var caseMaxVga = ParseFirstInt(GetSpec(pcCase, "Chiều dài VGA tối đa"));
                if (vgaLen > 0 && caseMaxVga > 0 && vgaLen > caseMaxVga)
                {
                    result.Errors.Add($"Card màn hình dài {vgaLen}mm vượt quá chiều dài tối đa {caseMaxVga}mm của vỏ case.");
                }
            }

            // 7. Socket tản nhiệt ↔ CPU
            if (cooling != null && cpu != null && cpuSocket != null)
            {
                var coolerSockets = GetSpec(cooling, "Socket hỗ trợ", "Hỗ trợ socket", "Socket");
                if (!string.IsNullOrWhiteSpace(coolerSockets) && !CoolerSupportsSocket(coolerSockets, cpuSocket))
                {
                    result.Errors.Add($"Tản nhiệt \"{cooling.Name}\" không hỗ trợ socket {cpuSocket} (hỗ trợ: {coolerSockets}).");
                }
            }

            // 8. Công suất tiêu thụ & PSU
            int neededWatt = EstimateNeededWatt(cpu, gpu);
            int recommendedPsuWatt = GetRecommendedPsuWatt(cpu, gpu, neededWatt);
            result.EstimatedWatt = neededWatt;
            result.RecommendedPsuWatt = recommendedPsuWatt;

            if (psu != null)
            {
                int psuWatt = GetPsuWatt(psu);
                if (psuWatt > 0)
                {
                    result.PsuWatt = psuWatt;
                    if (psuWatt < recommendedPsuWatt)
                    {
                        result.Errors.Add($"Nguồn {psuWatt}W quá yếu! Cấu hình khuyến nghị nguồn tối thiểu {recommendedPsuWatt}W (hệ thống tiêu thụ ~{neededWatt}W).");
                    }
                    else if (psuWatt - recommendedPsuWatt < 50)
                    {
                        result.Warnings.Add($"Nguồn {psuWatt}W hơi sát mức khuyến nghị {recommendedPsuWatt}W. Nên chọn dư tải thêm để ổn định.");
                    }
                }
            }

            // 9. Cảnh báo slot tùy chọn
            if (pcCase == null)
                result.Warnings.Add("Chưa chọn vỏ case (tùy chọn).");
            if (cooling == null)
                result.Warnings.Add("Chưa chọn tản nhiệt rời (dùng tản mặc định đi kèm CPU nếu có).");
            if (gpu == null)
                result.Warnings.Add("Chưa chọn card đồ họa rời (VGA) — phù hợp cấu hình văn phòng / CPU có iGPU.");

            result.IsValid = result.Errors.Count == 0;
            return result;
        }

        // ================================================================ SuggestAsync
        public async Task<BuildPcSuggestResponse> SuggestAsync(BuildPcSuggestRequest request)
        {
            if (request.Budget <= 0)
            {
                return new BuildPcSuggestResponse
                {
                    Success = false,
                    Message = "Vui lòng nhập ngân sách lớn hơn 0."
                };
            }

            var catalog = await GetCatalogAsync();

            var missingCategories = new List<string>();
            if (catalog.CPUs.Count == 0) missingCategories.Add("CPU");
            if (catalog.Mainboards.Count == 0) missingCategories.Add("Mainboard");
            if (catalog.RAMs.Count == 0) missingCategories.Add("RAM");
            if (catalog.Storages.Count == 0) missingCategories.Add("Ổ cứng / SSD");
            if (catalog.PSUs.Count == 0) missingCategories.Add("Nguồn (PSU)");

            if (missingCategories.Count > 0)
            {
                return new BuildPcSuggestResponse
                {
                    Success = false,
                    Message = $"Kho hiện chưa có sản phẩm tồn kho cho các nhóm bắt buộc: {string.Join(", ", missingCategories)}."
                };
            }

            var plans = new List<BuildPcSuggestPlan>();
            var profiles = new[]
            {
                (Ratio: 0.70m, Name: "Tiết kiệm",  Desc: "Tối ưu chi phí, giữ lại khoảng 30% ngân sách."),
                (Ratio: 0.90m, Name: "Cân bằng",   Desc: "Hiệu năng / giá thành tối ưu trong tầm tiền."),
                (Ratio: 1.00m, Name: "Hiệu năng",  Desc: "Tận dụng tối đa ngân sách cho cấu hình mạnh nhất."),
            };

            foreach (var p in profiles)
            {
                var targetBudget = request.Budget * p.Ratio;
                var plan = BuildPlan(catalog, targetBudget, p.Name, p.Desc, request.IncludeGpu);
                // Chỉ trả phương án có đủ linh kiện bắt buộc, nếu không khi áp dụng
                // CheckConfig sẽ báo "Thiếu ... (bắt buộc)" dù gợi ý nói là tương thích.
                if (plan.IsComplete && plan.Items.Count > 0 && !plans.Any(x => SameConfig(x, plan)))
                    plans.Add(plan);
            }

            if (plans.Count == 0)
            {
                return new BuildPcSuggestResponse
                {
                    Success = false,
                    Message = $"Ngân sách {request.Budget:N0} đ chưa đủ để lắp cấu hình tương thích trong kho."
                };
            }

            return new BuildPcSuggestResponse
            {
                Success = true,
                Message = $"Đã tạo {plans.Count} phương án gợi ý tương thích trong ngân sách {request.Budget:N0} đ.",
                Plans = plans
            };
        }

        // ================================================================ Plan builder

        private BuildPcSuggestPlan BuildPlan(
            BuildPcCatalogDTO catalog,
            decimal budget,
            string planName,
            string description,
            bool includeGpu)
        {
            var plan = new BuildPcSuggestPlan { PlanName = planName, Description = description };
            decimal remaining = budget;

            var allocations = includeGpu
                ? new[]
                {
                    (catalog.CPUs,       0.23m, PcSlot.CPU,       true),
                    (catalog.Mainboards, 0.15m, PcSlot.Mainboard, true),
                    (catalog.GPUs,       0.28m, PcSlot.GPU,       false),
                    (catalog.RAMs,       0.09m, PcSlot.RAM,       true),
                    (catalog.Storages,   0.09m, PcSlot.Storage,   true),
                    (catalog.PSUs,       0.08m, PcSlot.PSU,       true),
                    (catalog.Cases,      0.05m, PcSlot.Case,      false),
                    (catalog.Coolings,   0.03m, PcSlot.Cooling,   false),
                }
                : new[]
                {
                    (catalog.CPUs,       0.33m, PcSlot.CPU,       true),
                    (catalog.Mainboards, 0.23m, PcSlot.Mainboard, true),
                    (catalog.RAMs,       0.14m, PcSlot.RAM,       true),
                    (catalog.Storages,   0.14m, PcSlot.Storage,   true),
                    (catalog.PSUs,       0.08m, PcSlot.PSU,       true),
                    (catalog.Cases,      0.05m, PcSlot.Case,      false),
                    (catalog.Coolings,   0.03m, PcSlot.Cooling,   false),
                };

            var chosen = new Dictionary<PcSlot, BuildPcItemDTO>();
            var missingRequired = new List<string>();

            foreach (var (items, ratio, slot, required) in allocations)
            {
                if (items.Count == 0)
                {
                    if (required)
                    {
                        plan.Warnings.Add($"Kho chưa có {SlotLabel(slot)}.");
                        missingRequired.Add(SlotLabel(slot));
                    }
                    continue;
                }

                var compatible = items.Where(c => IsCompatibleWithChosen(c, slot, chosen)).ToList();
                if (compatible.Count == 0)
                {
                    if (required)
                    {
                        plan.Warnings.Add($"Không tìm thấy {SlotLabel(slot)} tương thích trong tầm giá.");
                        missingRequired.Add(SlotLabel(slot));
                    }
                    continue;
                }

                decimal cap = budget * ratio;
                var pick = compatible
                    .Where(i => i.Price <= cap && i.Price <= remaining)
                    .OrderByDescending(i => i.Price)
                    .FirstOrDefault()
                    ?? compatible
                        .Where(i => i.Price <= remaining)
                        .OrderBy(i => i.Price)
                        .FirstOrDefault();

                if (pick != null)
                {
                    chosen[slot] = pick;
                    plan.Items.Add(pick);
                    remaining -= pick.Price;
                }
                else if (required)
                {
                    plan.Warnings.Add($"Ngân sách không đủ chọn {SlotLabel(slot)}.");
                    missingRequired.Add(SlotLabel(slot));
                }
            }

            plan.IsComplete = missingRequired.Count == 0;
            if (!plan.IsComplete)
                plan.Warnings.Add("Phương án thiếu: " + string.Join(", ", missingRequired) + ".");
            plan.TotalPrice = plan.Items.Sum(i => i.Price);
            plan.Remaining = Math.Max(0, budget - plan.TotalPrice);
            return plan;
        }

        private static bool IsCompatibleWithChosen(
            BuildPcItemDTO candidate,
            PcSlot slot,
            Dictionary<PcSlot, BuildPcItemDTO> chosen)
        {
            chosen.TryGetValue(PcSlot.CPU, out var cpu);
            chosen.TryGetValue(PcSlot.Mainboard, out var mb);
            chosen.TryGetValue(PcSlot.GPU, out var gpu);

            if (slot == PcSlot.Mainboard && cpu != null)
            {
                var cpuSock = GetSocket(cpu);
                var mbSock = GetSocket(candidate);
                if (cpuSock != null && mbSock != null && !SocketEquals(cpuSock, mbSock))
                    return false;
            }

            if (slot == PcSlot.RAM && mb != null)
            {
                var ramType = GetRamType(candidate, isMainboard: false);
                var mbType = GetRamType(mb, isMainboard: true);
                if (ramType != null && mbType != null && !RamCompatible(ramType, mbType))
                    return false;
            }

            if (slot == PcSlot.Case)
            {
                if (mb != null)
                {
                    var mbForm = GetSpec(mb, "Kích thước", "Form factor");
                    var caseSupport = GetSpec(candidate, "Hỗ trợ mainboard", "Hỗ trợ form factor");
                    if (!CaseSupportsFormFactor(mbForm, caseSupport))
                        return false;
                }
                if (gpu != null)
                {
                    var vgaLen = ParseFirstInt(GetSpec(gpu, "Chiều dài"));
                    var caseMax = ParseFirstInt(GetSpec(candidate, "Chiều dài VGA tối đa"));
                    if (vgaLen > 0 && caseMax > 0 && vgaLen > caseMax)
                        return false;
                }
            }

            if (slot == PcSlot.Cooling && cpu != null)
            {
                var cpuSock = GetSocket(cpu);
                var coolerSockets = GetSpec(candidate, "Socket hỗ trợ", "Hỗ trợ socket", "Socket");
                if (cpuSock != null && !string.IsNullOrWhiteSpace(coolerSockets) && !CoolerSupportsSocket(coolerSockets, cpuSock))
                    return false;
            }

            if (slot == PcSlot.PSU)
            {
                int needed = EstimateNeededWatt(cpu, gpu);
                int rec = GetRecommendedPsuWatt(cpu, gpu, needed);
                int psuW = GetPsuWatt(candidate);
                if (psuW > 0 && psuW < rec)
                    return false;
            }

            return true;
        }

        private static bool SameConfig(BuildPcSuggestPlan a, BuildPcSuggestPlan b)
        {
            var idsA = a.Items.Select(i => i.ProductId).OrderBy(x => x);
            var idsB = b.Items.Select(i => i.ProductId).OrderBy(x => x);
            return idsA.SequenceEqual(idsB);
        }

        // ================================================================ Spec & Name Helpers

        private static IReadOnlyDictionary<string, string> BuildSpecsDictionary(ICollection<ProductSpecification>? specs)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (specs == null) return dict;
            foreach (var s in specs.OrderBy(x => x.Ordering))
            {
                if (!string.IsNullOrWhiteSpace(s.Name) && !dict.ContainsKey(s.Name.Trim()))
                    dict[s.Name.Trim()] = s.Value?.Trim() ?? string.Empty;
            }
            return dict;
        }

        private static string? GetSpec(BuildPcItemDTO? item, params string[] keys)
        {
            if (item?.Specs == null) return null;
            foreach (var k in keys)
            {
                if (item.Specs.TryGetValue(k, out var val) && !string.IsNullOrWhiteSpace(val))
                    return val.Trim();
            }
            return null;
        }

        private static PcSlot? MapToSlot(string categoryName, string productName)
        {
            var catLower = categoryName.ToLowerInvariant();
            var matched = new List<PcSlot>();

            foreach (var (keywords, slot) in CategorySlotMap)
            {
                if (keywords.Any(kw => catLower.Contains(kw)))
                {
                    // "CPU - Bộ vi xử lý" khớp cả "cpu" lẫn "vi xử lý" trong cùng một rule.
                    if (!matched.Contains(slot)) matched.Add(slot);
                    break; // ưu tiên rule đầu tiên khớp
                }
            }

            if (matched.Count == 1)
                return matched[0];

            var prodLower = productName.ToLowerInvariant();
            foreach (var (keywords, slot) in ProductNameSlotMap)
            {
                if (keywords.Any(kw => prodLower.Contains(kw)))
                    return slot;
            }

            return matched.Count > 0 ? matched[0] : null;
        }

        private static string? BuildQuickNote(string productName, PcSlot slot, IReadOnlyDictionary<string, string> specs)
        {
            if (specs.Count > 0)
            {
                var picks = slot switch
                {
                    PcSlot.CPU       => new[] { "Socket", "Số nhân / luồng", "TDP" },
                    PcSlot.Mainboard => new[] { "Socket", "Loại RAM hỗ trợ", "Kích thước" },
                    PcSlot.RAM       => new[] { "Loại RAM", "Dung lượng", "Bus" },
                    PcSlot.Storage   => new[] { "Dung lượng", "Chuẩn kết nối" },
                    PcSlot.GPU       => new[] { "Bộ nhớ", "Nguồn đề nghị", "Chiều dài" },
                    PcSlot.PSU       => new[] { "Công suất", "Chuẩn hiệu suất" },
                    PcSlot.Case      => new[] { "Hỗ trợ mainboard", "Chiều dài VGA tối đa" },
                    PcSlot.Cooling   => new[] { "Loại tản nhiệt", "Socket hỗ trợ" },
                    _                => Array.Empty<string>()
                };
                var vals = picks
                    .Select(k => specs.TryGetValue(k, out var v) ? v : null)
                    .Where(v => !string.IsNullOrWhiteSpace(v))
                    .Take(3)
                    .ToList();
                if (vals.Count > 0) return string.Join(" • ", vals);
            }

            // Fallback suy luận từ tên nếu sản phẩm chưa có thông số trong DB
            var tags = new List<string>();
            if (slot is PcSlot.CPU or PcSlot.Mainboard)
            {
                var sock = DetectSocketFromName(productName);
                if (sock != null) tags.Add(sock);
            }
            if (slot is PcSlot.RAM or PcSlot.Mainboard)
            {
                var ddr = DetectRamTypeFromName(productName);
                if (ddr != null) tags.Add(ddr);
            }
            if (slot == PcSlot.PSU)
            {
                var m = WattRegex.Match(productName);
                if (m.Success) tags.Add($"{m.Groups[1].Value}W");
            }
            return tags.Count > 0 ? string.Join(" • ", tags) : null;
        }

        private static string? GetSocket(BuildPcItemDTO? item)
        {
            if (item == null) return null;
            var spec = GetSpec(item, "Socket");
            return NormalizeSocket(spec) ?? DetectSocketFromName(item.Name);
        }

        private static string? GetRamType(BuildPcItemDTO? item, bool isMainboard)
        {
            if (item == null) return null;
            var spec = isMainboard
                ? GetSpec(item, "Loại RAM hỗ trợ", "Loại RAM")
                : GetSpec(item, "Loại RAM", "Loại RAM hỗ trợ");
            if (!string.IsNullOrWhiteSpace(spec)) return spec.ToUpperInvariant();
            return DetectRamTypeFromName(item.Name);
        }

        private static string? NormalizeSocket(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            return Regex.Replace(s.Trim().ToUpperInvariant(), @"\s+", "");
        }

        private static bool SocketEquals(string a, string b) =>
            string.Equals(NormalizeSocket(a), NormalizeSocket(b), StringComparison.OrdinalIgnoreCase);

        private static bool RamCompatible(string ramType, string mbRamSupport) =>
            mbRamSupport.Contains(ramType, StringComparison.OrdinalIgnoreCase) ||
            ramType.Contains(mbRamSupport, StringComparison.OrdinalIgnoreCase);

        private static bool CaseSupportsFormFactor(string? mbForm, string? caseSupport)
        {
            if (string.IsNullOrWhiteSpace(mbForm) || string.IsNullOrWhiteSpace(caseSupport)) return true;
            // "Kích thước" đôi khi là kích thước vật lý (30.5 x 24.4 cm), không phải form factor.
            if (Regex.IsMatch(mbForm, @"\d\s*[x×]\s*\d|\b(cm|mm)\b", RegexOptions.IgnoreCase))
                return true;

            var form = mbForm.Trim();
            var supported = caseSupport.Split(new[] { ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return supported.Any(s =>
                string.Equals(s, form, StringComparison.OrdinalIgnoreCase) ||
                s.Contains(form, StringComparison.OrdinalIgnoreCase) ||
                form.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        private static bool CoolerSupportsSocket(string coolerSockets, string cpuSocket)
        {
            // Trích socket theo token (LGA1700, AM5...) để "Intel LGA1700" không bị đọc thành "INTELLGA1700".
            var targets = SocketTokenRegex.Matches(cpuSocket)
                .Select(m => NormalizeSocket(m.Value))
                .Where(s => s != null)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (targets.Count == 0) return true;

            var list = SocketTokenRegex.Matches(coolerSockets)
                .Select(m => NormalizeSocket(m.Value))
                .Where(s => s != null);
            var found = list.Any(s => targets.Contains(s!));
            if (found) return true;

            // Fallback cho dữ liệu không theo token chuẩn.
            var target = NormalizeSocket(cpuSocket);
            return coolerSockets.Split(new[] { ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(s => string.Equals(NormalizeSocket(s), target, StringComparison.OrdinalIgnoreCase));
        }

        private static int ParseFirstInt(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            // Ưu tiên số có đơn vị: "2 slot / 300mm" phải lấy 300, không phải 2.
            var withUnit = UnitNumberRegex.Match(text);
            if (withUnit.Success && int.TryParse(withUnit.Groups[1].Value, out var unitVal))
                return unitVal;
            var m = NumberRegex.Match(text);
            return m.Success && int.TryParse(m.Value, out var val) ? val : 0;
        }

        private static int GetPsuWatt(BuildPcItemDTO psu)
        {
            var specW = ParseFirstInt(GetSpec(psu, "Công suất"));
            if (specW > 0) return specW;
            var m = WattRegex.Match(psu.Name);
            return m.Success && int.TryParse(m.Groups[1].Value, out var w) ? w : 0;
        }

        private static int EstimateNeededWatt(BuildPcItemDTO? cpu, BuildPcItemDTO? gpu)
        {
            int total = 65; // mainboard + RAM + SSD + fan
            if (cpu != null)
            {
                int tdp = ParseFirstInt(GetSpec(cpu, "TDP"));
                if (tdp > 0) total += tdp;
                else
                {
                    var n = cpu.Name.ToLowerInvariant();
                    if (n.Contains("i9") || n.Contains("ryzen 9")) total += 150;
                    else if (n.Contains("i7") || n.Contains("ryzen 7")) total += 110;
                    else total += 65;
                }
            }
            if (gpu != null)
            {
                int recGpuPsu = ParseFirstInt(GetSpec(gpu, "Nguồn đề nghị"));
                if (recGpuPsu >= 400) total += (int)(recGpuPsu * 0.45);
                else
                {
                    var n = gpu.Name.ToLowerInvariant();
                    if (n.Contains("4090") || n.Contains("7900")) total += 400;
                    else if (n.Contains("4080") || n.Contains("7800") || n.Contains("4070 ti")) total += 285;
                    else if (n.Contains("4070") || n.Contains("3080") || n.Contains("7700")) total += 220;
                    else if (n.Contains("4060") || n.Contains("3060") || n.Contains("6600") || n.Contains("6700")) total += 160;
                    else total += 120;
                }
            }
            return total;
        }

        private static int GetRecommendedPsuWatt(BuildPcItemDTO? cpu, BuildPcItemDTO? gpu, int neededWatt)
        {
            int fromGpu = gpu != null ? ParseFirstInt(GetSpec(gpu, "Nguồn đề nghị")) : 0;
            return Math.Max(neededWatt + 80, fromGpu);
        }

        private static string? DetectSocketFromName(string name)
        {
            var n = name.ToLowerInvariant();
            if (n.Contains("lga1851") || n.Contains("z890") || n.Contains("b860") || n.Contains("ultra "))
                return "LGA1851";
            if (n.Contains("lga1700") || n.Contains("lga 1700") || n.Contains("b660") || n.Contains("b760") ||
                n.Contains("h610") || n.Contains("z690") || n.Contains("z790") ||
                Regex.IsMatch(n, @"\bi[3579]-1[234]\d{2}"))
                return "LGA1700";
            if (n.Contains("lga1200") || n.Contains("b460") || n.Contains("b560") || n.Contains("h410") || n.Contains("h510"))
                return "LGA1200";
            if (n.Contains("am5") || n.Contains("b650") || n.Contains("x670") || n.Contains("a620") ||
                Regex.IsMatch(n, @"ryzen\s*[3579]\s*[789]\d{3}"))
                return "AM5";
            if (n.Contains("am4") || n.Contains("b450") || n.Contains("b550") || n.Contains("a520") || n.Contains("x570") ||
                Regex.IsMatch(n, @"ryzen\s*[3579]\s*[345]\d{3}"))
                return "AM4";
            return null;
        }

        private static string? DetectRamTypeFromName(string name)
        {
            var n = name.ToLowerInvariant();
            if (n.Contains("ddr5") || n.Contains(" d5")) return "DDR5";
            if (n.Contains("ddr4") || n.Contains(" d4")) return "DDR4";
            return null;
        }

        public static string SlotLabel(PcSlot slot) => slot switch
        {
            PcSlot.CPU       => "Bộ xử lý (CPU)",
            PcSlot.Mainboard => "Bo mạch chủ (Mainboard)",
            PcSlot.RAM       => "Bộ nhớ (RAM)",
            PcSlot.Storage   => "Ổ cứng (SSD/HDD)",
            PcSlot.GPU       => "Card đồ họa (VGA)",
            PcSlot.PSU       => "Nguồn máy tính (PSU)",
            PcSlot.Case      => "Vỏ máy (Case)",
            PcSlot.Cooling   => "Tản nhiệt",
            _                => slot.ToString()
        };
    }
}
