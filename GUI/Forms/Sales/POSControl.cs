using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using BLL.DTOs;
using BLL.DTOs.Customer;
using BLL.DTOs.Invoice;
using BLL.Helpers;
using BLL.Services.Interfaces;
using GUI.Forms.Customers;
using GUI.Services;
using GUI.UserControls;
using Microsoft.Extensions.DependencyInjection;

namespace GUI.Forms.Sales
{
    public partial class POSControl : UserControl
    {
        private const int MinCardWidth = 260;
        // Phân trang POS: hiển thị tối đa 20 sản phẩm trên mỗi trang.
        private const int CardsPerPage = 20;
        private const int CardGap = 16;
        private const int GridPad = 16; // lề trên và dưới của lưới
        private static readonly CultureInfo Vi = new("vi-VN");
        private static readonly Color Primary = AppTheme.Primary;
        private static readonly Color TextDark = AppTheme.TextDark;

        // ĐỔI 1: thêm ImageFile (tên file ảnh trong Images\Products)
        private record ProductItem(int Id, string Name, decimal Price, int Stock, int CategoryId, string Barcode,
            string? ImageFile, IReadOnlyDictionary<string, string>? Specs = null, string? BrandName = null);

        private readonly ToolTip _facetTip = new(); // hiện tên đầy đủ khi nhãn facet bị rút gọn
        private readonly List<ProductItem> _allProducts = new();
        private readonly List<CartItemDTO> _cart = new();
        private readonly List<(Button Btn, int CategoryId)> _chips = new();
        private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 300 };
        private Panel pnlGrid = null!;       // thay cho flpProducts, xếp thẻ bằng tọa độ
        private FlowLayoutPanel pnlFacets = null!; // bộ lọc theo thông số kỹ thuật
        private readonly Dictionary<string, string> _facets = new(StringComparer.OrdinalIgnoreCase);
        private string _selectedBrand = "";
        private int _selectedCategoryId = 0; // 0 = Tất cả
        private int _currentPage = 0;
        private const int WalkInCustomerId = 4; // Id của "Khách Lẻ (Vãng lai)" trong database.sql
        private ShippingInfo _shipping = new(false, 0, "", "");
        private readonly List<ProductCompareDTO> _compareItems = new();
        private readonly Dictionary<int, string> _categoryNames = new();
        private Panel pnlCompareBar = null!;
        private Label lblCompareInfo = null!;
        private Button btnOpenCompare = null!;
        private decimal _discount = 0;       // Tiền giảm giá thực tế (VNĐ)
        private decimal _discountPercent = 0; // % giảm giá nếu áp dụng theo %
        private bool _isDiscountPercent = false; // Đang giảm theo % hay VNĐ
        private string _discountReason = ""; // Ghi chú / lý do giảm giá
        private decimal _tax = 0;            // sau này tính theo cấu hình VAT

        // Quản lý khách hàng chọn tại POS
        private CustomerDto? _selectedCustomer;
        private Panel pnlCustomerHeader = null!;
        private Label lblCustomerName = null!;
        private Label lblCustomerInfo = null!;
        private Button btnSelectCustomer = null!;
        private Button btnCompare = null!;

        public POSControl()
        {
            InitializeComponent();

            // Dùng chung style với các form khác (font/màu/border) + bo góc.
            UiKit.StyleFlatButton(btnSearch, "Tìm kiếm", primary: true);
            btnSearch.TextAlign = ContentAlignment.MiddleCenter;
            UiKit.Round(btnSearch, 8);
            btnSearch.Resize += (_, _) => UiKit.Round(btnSearch, 8);
            UiKit.StyleFlatButton(btnPay, "Thanh toán", primary: true);
            UiKit.Round(btnPay, 10);
            btnPay.Resize += (_, _) => UiKit.Round(btnPay, 10);

            pnlSearchBox.Width = this.S(640); // chừa chỗ cho nút So sánh

            var btnCompare = new Button
            {
                Text = "So sánh",
                Dock = DockStyle.Right,
                Width = 110,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleCenter,
                FlatStyle = FlatStyle.Flat,
                BackColor = UiKit.InputBg,
                ForeColor = AppTheme.Primary,
                Font = AppTheme.FontBold,
                Cursor = Cursors.Hand,
                Margin = Padding.Empty
            };
            btnCompare.FlatAppearance.BorderSize = 1;
            btnCompare.FlatAppearance.BorderColor = AppTheme.Primary;
            btnCompare.Click += (_, _) => OpenCompareForm();
            pnlTop.Controls.Add(btnCompare);

            SetupGridPanel();
            LoadProducts();
            SetupCategoryChips();
            SetupSearch();
            SetupDiscountInteractions();
            SetupCustomerInteractions();

            flpCart.Resize += (s, e) => ResizeCartItems();
            btnPay.Click += BtnPay_Click;
            SetupCompareBar();

            ApplyFilter();
            RefreshCart();

            // Timer WinForms không nằm trong components nên phải tự dispose
            Disposed += (s, e) =>
            {
                _searchTimer.Stop();
                _searchTimer.Dispose();
            };
        }

        private static string Money(decimal v) => v.ToString("N0", Vi) + "đ";

        // ĐỔI 2: ghép tên file thành đường dẫn đầy đủ, null nếu không có
        private static string? ImagePathOf(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            return Path.Combine(Application.StartupPath, "Images", "Products", fileName);
        }

        // Bỏ dấu tiếng Việt để tìm "chuot" ra "Chuột"
        private static string Normalize(string s)
        {
            var d = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var ch in d)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            return sb.ToString().Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
        }

        // ---------- Panel lưới sản phẩm (thay flpProducts) ----------
        private void SetupGridPanel()
        {
            pnlGrid = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = flpProducts.BackColor
            };

            var parent = flpProducts.Parent!;
            parent.Controls.Add(pnlGrid);
            parent.Controls.SetChildIndex(pnlGrid, 0); // đứng đầu để Dock Fill chừa chỗ cho thanh tìm kiếm và chip

            flpProducts.Visible = false;
            flpProducts.Dock = DockStyle.None;

            pnlFacets = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowOnly,
                WrapContents = true,
                BackColor = AppTheme.Background,
                Padding = new Padding(this.S(4), this.S(4), this.S(4), this.S(0)),
                Margin = new Padding(this.S(0), this.S(0), this.S(14), this.S(0))
            };
            parent.Controls.Add(pnlFacets);
            // Đặt sau pnlTop nhưng trước chip danh mục: pnlTop → facets → chips → lưới.
            parent.Controls.SetChildIndex(pnlFacets, 3);

            pnlGrid.Resize += (s, e) => LayoutCards();
            RebuildFacets();
        }

        // ---------- Lọc theo thông số kỹ thuật (facet) ----------
        private static readonly string[] PreferredFacetKeys =
        {
            "Socket", "Loại RAM", "Loại RAM hỗ trợ", "Dung lượng", "Bus", "Chipset",
            "GPU", "Bộ nhớ", "Công suất", "Chuẩn kết nối", "Kích thước", "TDP",
            "Độ phân giải", "Tần số quét", "Loại tản nhiệt", "Socket hỗ trợ"
        };

        private void RebuildFacets()
        {
            pnlFacets.SuspendLayout();
            foreach (Control c in pnlFacets.Controls.Cast<Control>().ToList())
            {
                pnlFacets.Controls.Remove(c);
                c.Dispose();
            }

            // Chỉ cho phép lọc khi đã chọn một danh mục linh kiện cụ thể.
            // Ở chip "Tất cả" (categoryId = 0) ẩn toàn bộ bộ lọc và xóa sạch trạng thái lọc.
            if (_selectedCategoryId == 0)
            {
                _facets.Clear();
                _selectedBrand = "";
                pnlFacets.Visible = false;
                pnlFacets.ResumeLayout(true);
                return;
            }
            pnlFacets.Visible = true;

            // Thứ tự lọc: Danh mục (chip) -> Thương hiệu -> Thông số của đúng hãng đó.
            var inCategory = _allProducts
                .Where(p => p.CategoryId == _selectedCategoryId)
                .ToList();

            var brands = inCategory.Where(p => !string.IsNullOrWhiteSpace(p.BrandName))
                .Select(p => p.BrandName!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(b => b, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (brands.Count > 1 && !brands.Contains(_selectedBrand, StringComparer.OrdinalIgnoreCase))
                _selectedBrand = "";
            if (brands.Count <= 1) _selectedBrand = "";

            if (brands.Count > 1)
            {
                AddFacetCell("Thương hiệu", brands, _selectedBrand, value =>
                {
                    _selectedBrand = value;
                    _facets.Clear(); // thông số của mỗi hãng khác nhau
                    ApplyFilter();
                    // Không dispose combo ngay trong event của chính nó.
                    BeginInvoke(new Action(RebuildFacets));
                });
            }

            var scope = inCategory.Where(p => _selectedBrand.Length == 0 ||
                string.Equals(p.BrandName, _selectedBrand, StringComparison.OrdinalIgnoreCase)).ToList();
            var keys = scope.Where(p => p.Specs != null)
                .SelectMany(p => p.Specs!.Keys)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(k => new
                {
                    Key = k,
                    Values = scope.Where(p => p.Specs != null &&
                            p.Specs.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v))
                        .Select(p => p.Specs![k])
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                })
                .Where(x => x.Values.Count >= 2 && x.Values.Count <= 24)
                .OrderBy(x => { int i = Array.IndexOf(PreferredFacetKeys, x.Key); return i < 0 ? 100 : i; })
                .ThenByDescending(x => x.Values.Count)
                .Take(4)
                .ToList();

            foreach (var item in keys)
            {
                var key = item.Key;
                string current = _facets.TryGetValue(key, out var saved) ? saved : "";
                AddFacetCell(key, item.Values.OrderBy(v => v, StringComparer.OrdinalIgnoreCase), current,
                    value =>
                    {
                        if (value.Length == 0) _facets.Remove(key);
                        else _facets[key] = value;
                        ApplyFilter();
                    });
            }

            // Chỉ hiện "Xóa lọc" khi người dùng đã thực sự chọn hãng hoặc thông số.
            if (_selectedBrand.Length > 0 || _facets.Any(f => !string.IsNullOrEmpty(f.Value)))
            {
                var clear = new Button { Size = new Size(this.S(122), this.S(32)), Margin = new Padding(this.S(0), this.S(4), this.S(0), this.S(0)) };
                UiKit.StyleFlatButton(clear, "✕ Xóa lọc", primary: false, AppTheme.FontSmall);
                clear.Click += (_, _) =>
                {
                    _facets.Clear();
                    _selectedBrand = "";
                    ApplyFilter();
                    BeginInvoke(new Action(RebuildFacets));
                };
                pnlFacets.Controls.Add(clear);
            }

            pnlFacets.ResumeLayout(true);
        }

        // Nhãn facet luôn 1 dòng; quá dài thì cắt có dấu "…" (tránh chữ bị gãy 2 hàng).
        private static string FitText(string text, Font font, int maxWidth)
        {
            if (string.IsNullOrEmpty(text) || TextRenderer.MeasureText(text, font).Width <= maxWidth)
                return text;
            string s = text;
            while (s.Length > 1 && TextRenderer.MeasureText(s + "…", font).Width > maxWidth)
                s = s.Substring(0, s.Length - 1);
            return s + "…";
        }

        private void AddFacetCell(string label, IEnumerable<string> values, string current, Action<string> onChanged)
        {
            var cell = new Panel { Size = new Size(this.S(302), this.S(38)), Margin = new Padding(this.S(0), this.S(0), this.S(8), this.S(2)) };
            var lbl = new Label
            {
                // Cắt theo độ rộng thật của nhãn (đã nhân hệ số DPI), không dùng số cố định 130px
                Text = FitText(label, AppTheme.FontSmall, this.S(134) - 4),
                UseMnemonic = false,
                Size = new Size(this.S(134), this.S(38)),
                Font = AppTheme.FontSmall,
                ForeColor = UiKit.LabelGray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            var cbo = new FlatComboBox
            {
                Location = new Point(this.S(134), this.S(4)),
                Size = new Size(this.S(164), this.S(30)),
                Font = AppTheme.FontSmall,
                BackColor = UiKit.InputBg,
                ForeColor = AppTheme.TextDark,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cbo.Items.Add("Tất cả");
            foreach (var v in values) cbo.Items.Add(v); // giữ nguyên giá trị để lọc đúng
            cbo.SelectedIndex = current.Length == 0 ? 0 : Math.Max(0, cbo.Items.IndexOf(current));
            cbo.SelectedIndexChanged += (_, _) =>
                onChanged(cbo.SelectedIndex <= 0 ? "" : cbo.SelectedItem!.ToString()!);

            if (lbl.Text != label) _facetTip.SetToolTip(lbl, label);
            cell.Controls.Add(cbo);
            cell.Controls.Add(lbl);
            pnlFacets.Controls.Add(cell);
        }

        // ---------- Dữ liệu sản phẩm ----------
        // Dữ liệu giả theo SQL. Sau này thay bằng IProductService.
        private void LoadProducts()
        {
            LoadFakeProducts();
            _ = LoadProductsFromDbAsync();
        }

        private async Task LoadProductsFromDbAsync()
        {
            try
            {
                if (Program.ServiceProvider == null) return;

                using var scope = Program.ServiceProvider.CreateScope();
                var productService = scope.ServiceProvider.GetService<IProductService>();
                if (productService == null) return;

                // Dùng cùng nguồn với màn hình so sánh: đã kèm Danh mục/Thương hiệu/Thông số.
                var dbProducts = await productService.GetCompareItemsAsync();
                if (dbProducts == null || dbProducts.Count == 0) return;

                void ApplyProducts()
                {
                    if (IsDisposed) return;

                    _allProducts.Clear();
                    foreach (var p in dbProducts)
                    {
                        _allProducts.Add(new ProductItem(
                            p.Id,
                            p.Name,
                            p.Price,
                            p.Stock,
                            p.CategoryId,
                            p.Barcode ?? "",
                            p.ImageFile,
                            p.Specs,
                            p.BrandName
                        ));
                    }
                    RebuildFacets();
                    ApplyFilterKeepPosition();
                }

                // POSControl thường được tạo trong lúc MainForm đang Load: lúc này handle
                // chưa tồn tại -> BeginInvoke sẽ throw và bị catch ở dưới -> chỉ còn hàng giả.
                if (IsHandleCreated)
                    BeginInvoke(new Action(ApplyProducts));
                else
                {
                    EventHandler? onHandleCreated = null;
                    onHandleCreated = (_, _) =>
                    {
                        HandleCreated -= onHandleCreated;
                        if (!IsDisposed)
                            BeginInvoke(new Action(ApplyProducts));
                    };
                    HandleCreated += onHandleCreated;
                }
            }
            catch
            {
                // Giữ danh sách sản phẩm mẫu nếu không đọc được CSDL.
            }
        }

        private void LoadFakeProducts()
        {
            _allProducts.Clear();
            _allProducts.AddRange(new[]
            {
                new ProductItem(1,  "Chuột Logitech G102", 5000, 50, 1, "880123456789", "g102.jpg"),
                new ProductItem(2,  "Chuột Razer DeathAdder Essential", 550000, 30, 1, "880123456790", "deathadder.jpg"),
                new ProductItem(3,  "Bàn phím cơ Akko 3087", 1200000, 20, 2, "880123456791", "akko3087.jpg"),
                new ProductItem(4,  "Bàn phím DareU EK810", 600000, 45, 2, "880123456792", "dareu-ek810.jpg"),
                new ProductItem(5,  "Tai nghe HyperX Cloud II", 1800000, 15, 3, "880123456793", "hyperx-cloud2.jpg"),
                new ProductItem(6,  "Tai nghe Sony WH-1000XM4", 6500000, 10, 3, "880123456794", "sony-xm4.jpg"),
                new ProductItem(7,  "Màn hình LG 24MP60G", 3200000, 25, 4, "880123456795", "lg-24mp60g.jpg"),
                new ProductItem(8,  "Lót chuột Corsair MM300", 350000, 100, 5, "880123456796", "corsair-mm300.jpg"),
                new ProductItem(9,  "Chuột không dây Logitech MX Master 3S", 2500000, 15, 1, "880123456801", "mx-master3s.jpg"),
                new ProductItem(10, "RAM Corsair Vengeance RGB Pro 16GB (2x8GB)", 1450000, 50, 13, "880123456809", "corsair-vengeance.jpg"),
                new ProductItem(11, "Ổ cứng SSD Samsung 980 PRO 1TB PCIe 4.0", 2300000, 40, 15, "880123456810", "samsung-980pro.jpg"),
                new ProductItem(12, "Balo Laptop Targus 15.6 inch", 750000, 60, 8, "880123456815", "targus-156.jpg"),
                new ProductItem(13, "Ghế Gaming DXRacer Master Series", 8500000, 5, 10, "880123456818", "dxracer.jpg"),
            });
        }

        // ---------- Chip danh mục (đọc từ bảng Categories thay vì hardcode) ----------
        private static readonly Font ChipFont = AppTheme.FontBold;

        // Dùng khi chưa có/không đọc được CSDL để vẫn hiển thị đủ danh mục mặc định.
        private static readonly (int Id, string Name)[] DefaultCategories =
        {
            (1, "Chuột máy tính"),
            (2, "Bàn phím"),
            (3, "Tai nghe"),
            (4, "Màn hình"),
            (5, "Lót chuột"),
            (8, "Balo & Túi chống sốc"),
            (9, "Webcam & Microphone"),
            (10, "Ghế & Bàn Gaming"),
            (11, "CPU - Bộ vi xử lý"),
            (12, "Mainboard - Bo mạch chủ"),
            (13, "RAM - Bộ nhớ trong"),
            (14, "VGA - Card màn hình"),
            (15, "SSD - Ổ cứng thể rắn"),
            (16, "Nguồn máy tính"),
            (17, "Vỏ case"),
            (18, "Tản nhiệt"),
            (19, "Loa & Âm thanh"),
        };

        private void SetupCategoryChips()
        {
            flpCategory.AutoScroll = false;
            flpCategory.WrapContents = true;
            RebuildCategoryChips(DefaultCategories);

            _ = LoadCategoriesAsync();
        }

        private async Task LoadCategoriesAsync()
        {
            try
            {
                if (Program.ServiceProvider == null) return;

                using var scope = Program.ServiceProvider.CreateScope();
                var categoryService = scope.ServiceProvider.GetService<ICategoryService>();
                if (categoryService == null) return;

                var categories = await categoryService.GetAllAsync();
                if (categories == null || categories.Count == 0) return;

                var items = categories.Select(c => (c.Id, c.Name)).ToArray();
                if (IsDisposed) return;

                void ApplyCategories()
                {
                    if (IsDisposed) return;

                    // Danh mục có thể đã bị xóa trong lúc tải: quay về "Tất cả".
                    if (_selectedCategoryId != 0 && items.All(i => i.Id != _selectedCategoryId))
                        _selectedCategoryId = 0;

                    _categoryNames.Clear();
                    foreach (var (id, name) in items) _categoryNames[id] = name;
                    RebuildCategoryChips(items);
                    ApplyFilterKeepPosition();
                }

                if (IsHandleCreated)
                    BeginInvoke(new Action(ApplyCategories));
                else
                {
                    EventHandler? onHandleCreated = null;
                    onHandleCreated = (_, _) =>
                    {
                        HandleCreated -= onHandleCreated;
                        if (!IsDisposed)
                            BeginInvoke(new Action(ApplyCategories));
                    };
                    HandleCreated += onHandleCreated;
                }
            }
            catch
            {
                // Giữ danh mục mặc định nếu không tải được từ CSDL.
            }
        }

        private void RebuildCategoryChips(IEnumerable<(int Id, string Name)> categories)
        {
            flpCategory.SuspendLayout();

            foreach (Control c in flpCategory.Controls.Cast<Control>().ToList())
            {
                flpCategory.Controls.Remove(c);
                c.Dispose();
            }
            _chips.Clear();

            AddCategoryChip(0, "Tất cả");
            foreach (var (id, name) in categories)
                AddCategoryChip(id, name);

            flpCategory.ResumeLayout(true);
            HighlightChips();
        }

        private void AddCategoryChip(int categoryId, string text)
        {
            int width = Math.Max(80, TextRenderer.MeasureText(text, ChipFont).Width + 28);
            var btn = new Button
            {
                Text = text,
                UseMnemonic = false, // tên danh mục có '&' (Loa & Âm thanh, Webcam & Microphone)
                Name = $"btnCat_{categoryId}",
                Font = ChipFont,
                Size = new Size(width, 38),
                Margin = new Padding(this.S(0), this.S(0), this.S(8), this.S(8)),
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            UiKit.StyleFlatButton(btn, text, primary: false, ChipFont);
            UiKit.Round(btn, 8);
            btn.Click += (_, _) => SelectCategory(categoryId);

            flpCategory.Controls.Add(btn);
            _chips.Add((btn, categoryId));
        }

        private void SelectCategory(int categoryId)
        {
            _selectedCategoryId = categoryId;
            _facets.Clear();        // mỗi danh mục có bộ thông số riêng
            _selectedBrand = "";    // đổi danh mục thì chọn lại hãng
            RebuildFacets();
            HighlightChips();
            ApplyFilter();
        }

        private void HighlightChips()
        {
            foreach (var (btn, categoryId) in _chips)
            {
                bool on = categoryId == _selectedCategoryId;
                btn.BackColor = on ? Primary : Color.White;
                btn.ForeColor = on ? Color.White : TextDark;
            }
        }

        // ---------- Tìm kiếm ----------
        private void SetupSearch()
        {
            _searchTimer.Tick += (s, e) =>
            {
                _searchTimer.Stop();
                if (IsDisposed) return;
                ApplyFilter();
            };
            txtSearch.TextChanged += (s, e) => { _searchTimer.Stop(); _searchTimer.Start(); };
            txtSearch.KeyDown += TxtSearch_KeyDown;
        }

        private void TxtSearch_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true; // tránh tiếng "ding"

            string text = txtSearch.Text.Trim();
            if (text.Length == 0) return;

            // Máy quét mã vạch gõ mã rồi gửi Enter: khớp mã thì thêm thẳng vào giỏ
            var hit = _allProducts.FirstOrDefault(p => p.Barcode == text);
            if (hit != null)
            {
                AddToCart(hit.Id, hit.Name, hit.Price, hit.Stock, ImagePathOf(hit.ImageFile));
                txtSearch.Clear();
            }
            else
            {
                _searchTimer.Stop();
                ApplyFilter();
            }
        }

        // Dùng khi dữ liệu CSDL về muộn: giữ nguyên danh mục/bộ lọc/trang/vị trí cuộn
        // để người dùng không thấy lưới bị "reset" dù họ không thao tác gì.
        private void ApplyFilterKeepPosition()
        {
            int scrollY = pnlGrid != null ? pnlGrid.AutoScrollPosition.Y : 0;
            ApplyFilter(resetPage: false);
            BeginInvoke(new Action(() =>
            {
                if (!IsDisposed && pnlGrid != null)
                    pnlGrid.AutoScrollPosition = new Point(0, scrollY);
            }));
        }

        // ---------- Lọc và vẽ lưới sản phẩm ----------
        private void ApplyFilter(bool resetPage = true)
        {
            string keyword = Normalize(txtSearch.Text.Trim());
            if (resetPage) _currentPage = 0; // mỗi lần lọc/tìm kiếm bắt đầu từ trang đầu

            // Bộ lọc hãng/thông số chỉ có hiệu lực khi đang ở một danh mục cụ thể.
            bool useFacets = _selectedCategoryId != 0;

            var result = _allProducts.Where(p =>
                (_selectedCategoryId == 0 || p.CategoryId == _selectedCategoryId) &&
                (!useFacets || _selectedBrand.Length == 0 ||
                 string.Equals(p.BrandName, _selectedBrand, StringComparison.OrdinalIgnoreCase)) &&
                (keyword.Length == 0 ||
                 Normalize(p.Name).Contains(keyword) ||
                 p.Barcode.Contains(keyword)) &&
                (!useFacets || _facets.All(f => string.IsNullOrEmpty(f.Value) ||
                    (p.Specs != null &&
                     p.Specs.TryGetValue(f.Key, out var v) &&
                     string.Equals(v, f.Value, StringComparison.OrdinalIgnoreCase))))).ToList();

            RenderProducts(result);
        }

        private void RenderProducts(List<ProductItem> products)
        {
            pnlGrid.SuspendLayout();

            // Về đầu danh sách trước khi xóa thẻ cũ
            pnlGrid.AutoScrollPosition = new Point(this.S(0), this.S(0));

            foreach (Control c in pnlGrid.Controls.Cast<Control>().ToList())
            {
                pnlGrid.Controls.Remove(c);
                c.Dispose();
            }

            if (products.Count == 0)
            {
                string emptyText = txtSearch.Text.Trim().Length == 0 && _selectedCategoryId != 0
                    ? "Danh mục này hiện chưa có sản phẩm."
                    : "Không tìm thấy sản phẩm.";
                pnlGrid.Controls.Add(new Label
                {
                    Text = emptyText,
                    AutoSize = true,
                    Font = new Font("Segoe UI", 11F),
                    ForeColor = Color.FromArgb(160, 164, 174),
                    Location = new Point(8, GridPad)
                });
            }
            int totalPages = Math.Max(1, (int)Math.Ceiling(products.Count / (double)CardsPerPage));
            if (_currentPage >= totalPages) _currentPage = totalPages - 1;

            var pageItems = products
                .Skip(_currentPage * CardsPerPage)
                .Take(CardsPerPage)
                .ToList();

            foreach (var p in pageItems)
            {
                var card = new ucProductCard();
                string? img = ImagePathOf(p.ImageFile);
                card.SetData(p.Id, p.Name, p.Price, p.Stock, img);
                card.ProductClicked += (s, id) => AddToCart(p.Id, p.Name, p.Price, p.Stock, img);
                card.DetailRequested += (_, id) => OpenProductDetail(p, img);
                card.CompareToggled += (_, on) => ToggleCompare(p, on);
                card.CompareSelected = _compareItems.Any(x => x.Id == p.Id);
                pnlGrid.Controls.Add(card);
            }

            if (totalPages > 1)
            {
                var pager = new Panel
                {
                    Name = "pnlPagination",
                    Size = new Size(360, 42),
                    BackColor = Color.Transparent
                };

                var btnPrev = new Button
                {
                    Text = "← Trước",
                    Size = new Size(90, 36),
                    Location = new Point(0, 3),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    ForeColor = TextDark,
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    Enabled = _currentPage > 0
                };
                btnPrev.FlatAppearance.BorderColor = Color.FromArgb(210, 214, 224);
                btnPrev.Click += (_, _) =>
                {
                    if (_currentPage > 0)
                    {
                        _currentPage--;
                        ApplyFilter(resetPage: false);
                    }
                };

                var lblPage = new Label
                {
                    Text = $"Trang {_currentPage + 1} / {totalPages}",
                    Size = new Size(160, 36),
                    Location = new Point(100, 3),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    ForeColor = TextDark
                };

                var btnNext = new Button
                {
                    Text = "Sau →",
                    Size = new Size(90, 36),
                    Location = new Point(270, 3),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    ForeColor = TextDark,
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    Enabled = _currentPage < totalPages - 1
                };
                btnNext.FlatAppearance.BorderColor = Color.FromArgb(210, 214, 224);
                btnNext.Click += (_, _) =>
                {
                    if (_currentPage < totalPages - 1)
                    {
                        _currentPage++;
                        ApplyFilter(resetPage: false);
                    }
                };

                pager.Controls.AddRange([btnPrev, lblPage, btnNext]);
                pnlGrid.Controls.Add(pager);
            }

            pnlGrid.ResumeLayout(false);
            LayoutCards();
        }

        // Tự xếp thẻ theo lưới và đặt đúng chiều cao vùng cuộn
        private void LayoutCards()
        {
            if (pnlGrid == null) return;

            // Trừ sẵn chỗ thanh cuộn dọc để bố cục không nhảy khi nó hiện/ẩn
            int available = pnlGrid.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
            if (available <= 0) return;

            var cards = pnlGrid.Controls.OfType<ucProductCard>().ToList();
            // Chừa chỗ cho dòng thông báo (không có kết quả / bị giới hạn số thẻ).
            int topPad = GridPad + (pnlGrid.Controls.OfType<Label>().Any() ? 30 : 0);

            // Tính số cột linh hoạt theo bề rộng thực tế của panel (tối thiểu 2 cột, tối đa 5 cột)
            int targetCardWidth = 230;
            int cols = Math.Max(2, Math.Min(5, (available + CardGap) / (targetCardWidth + CardGap)));
            int cardWidth = (available - (cols - 1) * CardGap) / cols;
            int cardHeight = Math.Max(220, (int)(cardWidth * 1.18));

            pnlGrid.SuspendLayout();

            // Đặt về đầu rồi mới xếp, để tọa độ không bị lệch theo vị trí cuộn
            pnlGrid.AutoScrollPosition = new Point(this.S(0), this.S(0));

            for (int i = 0; i < cards.Count; i++)
            {
                int row = i / cols;
                int col = i % cols;
                cards[i].Size = new Size(cardWidth, cardHeight);
                cards[i].Location = new Point(col * (cardWidth + CardGap), topPad + row * (cardHeight + CardGap));
            }

            int rows = cards.Count == 0 ? 0 : (cards.Count + cols - 1) / cols;
            int contentHeight = topPad + rows * (cardHeight + CardGap);

            var pager = pnlGrid.Controls.OfType<Panel>().FirstOrDefault(p => p.Name == "pnlPagination");
            if (pager != null)
            {
                pager.Location = new Point(
                    Math.Max(GridPad, (available - pager.Width) / 2),
                    contentHeight + CardGap);
                pager.Anchor = AnchorStyles.None;
                contentHeight += CardGap + pager.Height;
            }

            contentHeight += GridPad;
            pnlGrid.AutoScrollMinSize = new Size(0, contentHeight);

            pnlGrid.ResumeLayout(true);
        }

        private void SetupCompareBar()
        {
            pnlCompareBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = this.S(48),
                BackColor = UiKit.InputBg,
                Padding = new Padding(this.S(8), this.S(5), this.S(8), this.S(5)),
                Visible = false
            };

            lblCompareInfo = new Label
            {
                Dock = DockStyle.Fill,
                Font = AppTheme.FontSmall,
                ForeColor = AppTheme.TextDark,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            var clear = new Button { Size = new Size(this.S(80), this.S(32)), Dock = DockStyle.Right };
            UiKit.StyleFlatButton(clear, "Bỏ chọn", primary: false, AppTheme.FontSmall);
            clear.Click += (_, _) =>
            {
                _compareItems.Clear();
                foreach (var card in pnlGrid.Controls.OfType<ucProductCard>()) card.CompareSelected = false;
                RefreshCompareBar();
            };

            btnOpenCompare = new Button { Size = new Size(this.S(120), this.S(32)), Dock = DockStyle.Right };
            UiKit.StyleFlatButton(btnOpenCompare, "So sánh", primary: true, AppTheme.FontSmall);
            btnOpenCompare.Click += (_, _) => OpenCompareForm();

            pnlCompareBar.Controls.Add(lblCompareInfo);
            pnlCompareBar.Controls.Add(clear);
            pnlCompareBar.Controls.Add(btnOpenCompare);

            pnlLeft.Controls.Add(pnlCompareBar);
            pnlLeft.Controls.SetChildIndex(pnlCompareBar, 1); //Fill của pnlGrid vẫn chiếm phần còn lại
        }

        private ProductCompareDTO ToCompareDto(ProductItem p) => new(
            p.Id, p.Name, p.Barcode, p.Price, p.Stock, p.ImageFile, p.CategoryId,
            _categoryNames.TryGetValue(p.CategoryId, out var name) ? name : "",
            p.BrandName,
            p.Specs ?? new Dictionary<string, string>());

        private void RefreshCompareBar()
        {
            pnlCompareBar.Visible = _compareItems.Count > 0;
            lblCompareInfo.Text = _compareItems.Count == 0
                ? ""
                : string.Join("  |  ", _compareItems.Select(x => x.Name));
            btnOpenCompare.Text = $"So sánh ({_compareItems.Count})";
        }

        private void ToggleCompare(ProductItem p, bool selected)
        {
            if (selected)
            {
                var other = _compareItems.FirstOrDefault();
                if (other != null && other.CategoryId != p.CategoryId)
                {
                    MessageBox.Show("Chỉ so sánh các sản phẩm cùng danh mục.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    foreach (var card in pnlGrid.Controls.OfType<ucProductCard>().Where(c => c.ProductId == p.Id))
                        card.CompareSelected = false;
                    return;
                }
                if (_compareItems.Count >= 3 && !_compareItems.Any(x => x.Id == p.Id))
                {
                    MessageBox.Show("Chỉ có thể so sánh tối đa 3 sản phẩm.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    foreach (var card in pnlGrid.Controls.OfType<ucProductCard>().Where(c => c.ProductId == p.Id))
                        card.CompareSelected = false;
                    return;
                }
                if (!_compareItems.Any(x => x.Id == p.Id)) _compareItems.Add(ToCompareDto(p));
            }
            else
            {
                _compareItems.RemoveAll(x => x.Id == p.Id);
            }
            RefreshCompareBar();
        }

        private void OpenProductDetail(ProductItem p, string? imagePath)
        {
            string categoryName = _categoryNames.TryGetValue(p.CategoryId, out var name)
                ? name
                : "Chưa phân loại";

            using var dlg = new ProductDetailForm(
                p.Id,
                p.Name,
                p.Price,
                p.Stock,
                p.Barcode,
                categoryName,
                p.BrandName,
                imagePath,
                p.Specs);

            // Bấm "Thêm vào giỏ" trong hộp thoại = như bấm vào thẻ sản phẩm (AddToCart tự kiểm tra tồn kho)
            if (dlg.ShowDialog(this) == DialogResult.OK)
                AddToCart(p.Id, p.Name, p.Price, p.Stock, imagePath);
        }

        private void OpenCompareForm()
        {
            try
            {
                if (Program.ServiceProvider == null) return;
                using var scope = Program.ServiceProvider.CreateScope();
                var productService = scope.ServiceProvider.GetRequiredService<IProductService>();
                using var dlg = new CompareProductsForm(productService, _compareItems);
                dlg.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không mở được màn hình so sánh: {ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ---------- Giỏ hàng ----------
        /// <summary>Thêm hàng loạt sản phẩm vào giỏ POS (dùng từ Trình Build PC).</summary>
        public void AddItemsToCart(IEnumerable<CartItemDTO> items)
        {
            int added = 0;
            var skipped = new List<string>();

            foreach (var src in items)
            {
                if (src.Stock <= 0)
                {
                    skipped.Add(src.Name);
                    continue;
                }

                var existing = _cart.FirstOrDefault(x => x.ProductId == src.ProductId);
                int addQty = Math.Max(1, src.Quantity);
                if (existing == null)
                {
                    int qty = Math.Min(addQty, src.Stock);
                    _cart.Add(new CartItemDTO
                    {
                        ProductId = src.ProductId,
                        Name = src.Name,
                        UnitPrice = src.UnitPrice,
                        Quantity = qty,
                        Stock = src.Stock,
                        ImagePath = src.ImagePath
                    });
                    added++;
                }
                else if (existing.Quantity < existing.Stock)
                {
                    existing.Quantity = Math.Min(existing.Stock, existing.Quantity + addQty);
                    added++;
                }
                else
                {
                    skipped.Add($"{src.Name} (đạt tối đa tồn kho)");
                }
            }

            RefreshCart();

            if (skipped.Count > 0)
            {
                MessageBox.Show(
                    $"Đã thêm {added} sản phẩm vào giỏ POS.\nMột số món bỏ qua:\n• " + string.Join("\n• ", skipped),
                    "Thêm từ Build PC",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        private void AddToCart(int id, string name, decimal price, int stock, string? imagePath = null)
        {
            var item = _cart.FirstOrDefault(x => x.ProductId == id);
            int newQty = (item?.Quantity ?? 0) + 1;

            if (newQty > stock)
            {
                MessageBox.Show($"\"{name}\" chỉ còn {stock} sản phẩm trong kho.",
                    "Hết hàng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (item == null)
                _cart.Add(new CartItemDTO { ProductId = id, Name = name, UnitPrice = price, Quantity = 1, Stock = stock, ImagePath = imagePath });
            else
                item.Quantity = newQty;

            RefreshCart();
        }

        private void ChangeQuantity(int productId, int delta)
        {
            var item = _cart.FirstOrDefault(x => x.ProductId == productId);
            if (item == null) return;

            int newQty = item.Quantity + delta;
            if (newQty <= 0) { _cart.Remove(item); }
            else if (newQty > item.Stock)
            {
                MessageBox.Show($"Kho chỉ còn {item.Stock} sản phẩm.", "Hết hàng",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            else item.Quantity = newQty;

            RefreshCart();
        }

        private void RemoveFromCart(int productId)
        {
            _cart.RemoveAll(x => x.ProductId == productId);
            RefreshCart();
        }
        private decimal CalcTotal()
        {
            decimal subtotal = _cart.Sum(x => x.LineTotal);
            decimal ship = _shipping.IsShipping ? _shipping.Fee : 0;
            return Math.Max(0, subtotal - _discount + _tax + ship);
        }
        // Vẽ lại danh sách giỏ hàng và tính lại tổng tiền
        private void RefreshCart()
        {
            flpCart.SuspendLayout();

            foreach (Control c in flpCart.Controls.Cast<Control>().ToList())
            {
                flpCart.Controls.Remove(c);
                c.Dispose();
            }

            foreach (var item in _cart)
            {
                var ctl = new ucCartItem { Margin = new Padding(this.S(0), this.S(0), this.S(0), this.S(8)) };
                ctl.SetData(item.ProductId, item.Name, item.UnitPrice, item.Quantity, item.ImagePath);
                ctl.PlusClicked += (s, id) => ChangeQuantity(id, +1);
                ctl.MinusClicked += (s, id) => ChangeQuantity(id, -1);
                ctl.RemoveClicked += (s, id) => RemoveFromCart(id);
                flpCart.Controls.Add(ctl);
            }
            ResizeCartItems();
            flpCart.ResumeLayout();

            decimal subtotal = _cart.Sum(x => x.LineTotal);
            // Tự động tính lại tiền giảm theo subtotal mới nếu giảm theo %
            if (_isDiscountPercent && _discountPercent > 0)
            {
                _discount = Math.Round(subtotal * (_discountPercent / 100m), 0);
            }
            else
            {
                _discount = Math.Min(_discount, subtotal);
            }

            decimal total = CalcTotal();
            lblSubtotal.Text = Money(subtotal);
            if (_discount > 0)
            {
                lblDiscount.Text = _isDiscountPercent
                    ? $"-{Money(_discount)} ({_discountPercent:0.#}%) ✎"
                    : $"-{Money(_discount)} ✎";
                lblDiscount.ForeColor = AppTheme.Danger;
            }
            else
            {
                lblDiscount.Text = "0đ ✎";
                lblDiscount.ForeColor = AppTheme.Primary;
            }

            lblTax.Text = Money(_tax);
            lblTotal.Text = Money(total);
        }


        // ---------- Xử lý giảm giá ----------
        private void SetupDiscountInteractions()
        {
            lblDiscountText.Cursor = Cursors.Hand;
            lblDiscount.Cursor = Cursors.Hand;

            var tip = new ToolTip();
            tip.SetToolTip(lblDiscountText, "Nhấp vào để nhập hoặc thay đổi mức giảm giá (% hoặc VNĐ)");
            tip.SetToolTip(lblDiscount, "Nhấp vào để nhập hoặc thay đổi mức giảm giá (% hoặc VNĐ)");

            lblDiscountText.Click += (s, e) => OpenDiscountDialog();
            lblDiscount.Click += (s, e) => OpenDiscountDialog();
        }

        private void OpenDiscountDialog()
        {
            if (_cart.Count == 0)
            {
                MessageBox.Show("Vui lòng thêm sản phẩm vào giỏ hàng trước khi áp dụng giảm giá.",
                    "Giảm giá", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            decimal subtotal = _cart.Sum(x => x.LineTotal);
            using var dlg = new DiscountDialog(subtotal, _discount, _discountPercent, _isDiscountPercent, _discountReason);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _isDiscountPercent = dlg.IsPercent;
                _discountPercent = dlg.DiscountPercent;
                _discount = dlg.DiscountAmount;
                _discountReason = dlg.Reason;
                RefreshCart();
            }
        }

        // ---------- Xử lý khách hàng tại quầy POS ----------
        private void SetupCustomerInteractions()
        {
            pnlCustomerHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = UiKit.InputFocusBg,
                Padding = new Padding(this.S(12), this.S(6), this.S(12), this.S(6)),
                Cursor = Cursors.Hand
            };
            pnlCustomerHeader.Paint += (s, e) =>
            {
                using var p = new Pen(AppTheme.Border, 1);
                e.Graphics.DrawRectangle(p, 0, 0, pnlCustomerHeader.Width - 1, pnlCustomerHeader.Height - 1);
            };

            var picUser = new Label
            {
                Text = "👤",
                Font = new Font("Segoe UI", 14F),
                Dock = DockStyle.Left,
                Width = 30,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var pnlText = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(this.S(4), this.S(2), this.S(4), this.S(2))
            };

            lblCustomerName = new Label
            {
                Text = "Khách lẻ",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = AppTheme.TextDark,
                Dock = DockStyle.Top,
                Height = 20,
                AutoEllipsis = true
            };

            lblCustomerInfo = new Label
            {
                Text = "Nhấp để tìm kiếm hoặc thêm khách tích điểm",
                Font = new Font("Segoe UI", 8F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Bottom,
                Height = 18,
                AutoEllipsis = true
            };

            pnlText.Controls.Add(lblCustomerName);
            pnlText.Controls.Add(lblCustomerInfo);

            btnSelectCustomer = new Button
            {
                Text = "Chọn",
                Font = new Font("Segoe UI Semibold", 8.5F),
                ForeColor = AppTheme.Primary,
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 92,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = false,
                Margin = new Padding(this.S(4), this.S(4), this.S(0), this.S(4))
            };
            btnSelectCustomer.FlatAppearance.BorderColor = AppTheme.Border;
            btnSelectCustomer.Click += (s, e) =>
            {
                if (_selectedCustomer != null)
                {
                    _selectedCustomer = null;
                    UpdateCustomerCard();
                }
                else
                {
                    OpenCustomerLookupDialog();
                }
            };

            pnlCustomerHeader.Controls.Add(pnlText);
            pnlCustomerHeader.Controls.Add(btnSelectCustomer);
            pnlCustomerHeader.Controls.Add(picUser);

            pnlCustomerHeader.Click += (s, e) => OpenCustomerLookupDialog();
            pnlText.Click += (s, e) => OpenCustomerLookupDialog();
            lblCustomerName.Click += (s, e) => OpenCustomerLookupDialog();
            lblCustomerInfo.Click += (s, e) => OpenCustomerLookupDialog();

            pnlRight.Controls.Add(pnlCustomerHeader);
            lblTitle.SendToBack();
            pnlCustomerHeader.SendToBack(); // thứ tự dock: lblTitle (trên cùng), pnlCustomerHeader (thứ 2), flpCart (fill), pnlSummary (dưới)
        }

        private void UpdateCustomerCard()
        {
            if (_selectedCustomer != null)
            {
                lblCustomerName.Text = _selectedCustomer.Name;
                lblCustomerInfo.Text = $"{_selectedCustomer.Phone} • {_selectedCustomer.RewardPoints} điểm ({_selectedCustomer.TierName})";
                lblCustomerName.ForeColor = AppTheme.Primary;
                btnSelectCustomer.Text = "Bỏ chọn";
                btnSelectCustomer.ForeColor = AppTheme.Danger;
            }
            else
            {
                lblCustomerName.Text = "Khách lẻ";
                lblCustomerInfo.Text = "Nhấp để tìm kiếm hoặc thêm khách tích điểm";
                lblCustomerName.ForeColor = AppTheme.TextDark;
                btnSelectCustomer.Text = "Chọn";
                btnSelectCustomer.ForeColor = AppTheme.Primary;
            }
        }

        private void OpenCustomerLookupDialog()
        {
            if (Program.ServiceProvider == null) return;
            using var scope = Program.ServiceProvider.CreateScope();
            var customerService = scope.ServiceProvider.GetRequiredService<ICustomerService>();
            using var dlg = new CustomerLookupDialog(customerService);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                if (dlg.IsWalkInCustomer)
                {
                    _selectedCustomer = null;
                }
                else
                {
                    _selectedCustomer = dlg.SelectedCustomer;
                }
                UpdateCustomerCard();
            }
        }

        private void ResizeCartItems()
        {
            int w = flpCart.ClientSize.Width - flpCart.Padding.Horizontal;
            if (w <= 0) return;
            foreach (Control c in flpCart.Controls)
                c.Width = w;
        }

        /// <summary>In hóa đơn sau khi bán. Lỗi máy in không được làm hỏng nghiệp vụ đã lưu.</summary>
        private async Task TryPrintInvoiceAsync(string invoiceNo)
        {
            try
            {
                if (Program.ServiceProvider == null) return;
                using var scope = Program.ServiceProvider.CreateScope();
                var invoiceService = scope.ServiceProvider.GetRequiredService<IInvoiceService>();
                var detail = await invoiceService.GetDetailByNoAsync(invoiceNo);
                new InvoicePrintService().Print(detail);
            }
            catch
            {
                // Hóa đơn và điểm đã lưu xong; chỉ bỏ qua lỗi in.
            }
        }

        private async void BtnPay_Click(object? sender, EventArgs e)
        {
            if (_cart.Count == 0)
            {
                MessageBox.Show("Giỏ hàng đang trống.", "Thanh toán",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            decimal total = CalcTotal();

            // Khách có tài khoản mới được dùng điểm. Trần điểm = số dư và tiền hàng sau chiết khấu.
            bool canUsePoints = _selectedCustomer != null &&
                                LoyaltyRules.IsLoyaltyCustomer(_selectedCustomer.Id, _selectedCustomer.Phone);
            int availablePoints = canUsePoints ? _selectedCustomer!.RewardPoints : 0;
            decimal goodsAfterDiscount = Math.Max(0, _cart.Sum(x => x.LineTotal) - _discount);
            decimal maxPointsDiscount = LoyaltyRules.RedeemAmount(
                LoyaltyRules.MaxUsablePoints(availablePoints, goodsAfterDiscount));

            using var frm = new PaymentForm(total, _cart, _discount, _tax, _shipping,
                availablePoints, maxPointsDiscount);
            if (frm.ShowDialog(this) != DialogResult.OK) return;

            // Người dùng chọn địa chỉ/phí ship và số điểm muốn dùng ngay trên form thanh toán.
            _shipping = frm.Shipping;
            total = frm.TotalAmount;      // đã trừ tiền tương ứng với điểm dùng
            int pointsToUse = frm.PointsToUse;
            decimal pointsDiscount = frm.PointsDiscountAmount;
            RefreshCart();

            string invoiceNo = "";
            int earnedPoints = 0;
            int redeemedPoints = 0;
            int pointsBalance = 0;
            string customerDisplayName = _selectedCustomer?.Name ?? "Khách lẻ";

            try
            {
                if (Program.ServiceProvider != null)
                {
                    using var scope = Program.ServiceProvider.CreateScope();
                    var invoiceService = scope.ServiceProvider.GetRequiredService<IInvoiceService>();

                    decimal subtotal = _cart.Sum(x => x.LineTotal);

                    // Phân bổ giảm giá xuống từng dòng theo tỷ lệ LineTotal / SubTotal
                    var invoiceItems = new List<CreateSaleInvoiceItemDto>();
                    decimal remainingDiscount = _discount;

                    for (int itemIdx = 0; itemIdx < _cart.Count; itemIdx++)
                    {
                        var item = _cart[itemIdx];
                        decimal itemSubtotal = item.LineTotal;
                        decimal alloc = 0;

                        if (subtotal > 0 && _discount > 0)
                        {
                            if (itemIdx == _cart.Count - 1)
                            {
                                alloc = Math.Max(0, remainingDiscount);
                            }
                            else
                            {
                                alloc = Math.Round(_discount * (itemSubtotal / subtotal), 0);
                                alloc = Math.Min(alloc, remainingDiscount);
                                remainingDiscount -= alloc;
                            }
                        }

                        decimal lineTotal = Math.Max(0, itemSubtotal - alloc);

                        invoiceItems.Add(new CreateSaleInvoiceItemDto(
                            ProductId: item.ProductId,
                            ProductName: item.Name,
                            Qty: item.Quantity,
                            UnitPrice: item.UnitPrice,
                            DiscountAlloc: alloc,
                            LineTotal: lineTotal
                        ));
                    }

                    int customerId = _selectedCustomer?.Id ?? WalkInCustomerId;

                    var dto = new CreateSaleInvoiceDto(
                        CustomerId: customerId,
                        SubTotal: subtotal,
                        DiscountAmount: _discount,
                        TotalAmount: total,
                        PaymentMethod: frm.SelectedMethod,
                        Items: invoiceItems,
                        IsShipping: _shipping.IsShipping,
                        ShippingFee: _shipping.IsShipping ? _shipping.Fee : 0,
                        ShippingAddress: _shipping.IsShipping ? _shipping.Address : null,
                        Note: string.IsNullOrWhiteSpace(_shipping.Note) ? null : _shipping.Note,
                        PointsToUse: pointsToUse,
                        PointsDiscountAmount: pointsDiscount
                    );

                    // Hóa đơn, tồn kho và điểm được lưu trong CÙNG transaction.
                    var result = await invoiceService.CreateSaleInvoiceAsync(dto);
                    invoiceNo = result.InvoiceNo;
                    earnedPoints = result.EarnedPoints;
                    redeemedPoints = result.RedeemedPoints;
                    pointsBalance = result.BalanceAfter;
                    StockEvents.RaiseChanged();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi lưu hóa đơn: {ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (canUsePoints && _selectedCustomer != null)
                _selectedCustomer.RewardPoints = pointsBalance;

            var pointNotes = new List<string>();
            if (earnedPoints > 0) pointNotes.Add($"tích +{earnedPoints} điểm");
            if (redeemedPoints > 0) pointNotes.Add($"đã dùng {redeemedPoints} điểm (trừ {Money(pointsDiscount)})");
            string pointsNotice = pointNotes.Count > 0
                ? $"\n⭐ Điểm thưởng: {string.Join(", ", pointNotes)}. Số dư hiện có: {pointsBalance:N0} ⭐"
                : "";

            string shippingNotice = _shipping.IsShipping
                ? $"\nGiao hàng: {_shipping.Address}\nPhí ship: {Money(_shipping.Fee)}" +
                  (string.IsNullOrWhiteSpace(_shipping.Note) ? "" : $"\nGhi chú: {_shipping.Note}")
                : "";

            MessageBox.Show(
                $"Thanh toán thành công!\n\n" +
                $"Mã hóa đơn: {invoiceNo}\n" +
                $"Khách hàng: {customerDisplayName}\n" +
                $"Tổng tiền: {Money(total)}\n" +
                $"Tiền thừa: {Money(frm.Change)}" +
                shippingNotice + pointsNotice + "\n\n" +
                "Hóa đơn đã được lưu vào hệ thống và trừ tồn kho thành công.",
                "Thanh toán hoàn tất", MessageBoxButtons.OK, MessageBoxIcon.Information);

            if (frm.PrintInvoice && !string.IsNullOrWhiteSpace(invoiceNo) && Program.ServiceProvider != null)
            {
                var scopeFactory = Program.ServiceProvider.GetRequiredService<IServiceScopeFactory>();
                using var frmPrint = new GUI.Forms.InvoiceAndReturn.PrintInvoiceForm(scopeFactory, invoiceNo, earnedPoints);
                frmPrint.ShowDialog(this);
            }

            // Xóa giỏ hàng và làm mới tồn kho
            _cart.Clear();
            _discount = 0;
            _discountPercent = 0;
            _isDiscountPercent = false;
            _discountReason = "";
            _selectedCustomer = null;
            _shipping = new ShippingInfo(false, 0, "", "");
            _compareItems.Clear();
            RefreshCompareBar();
            UpdateCustomerCard();
            RefreshCart();
            LoadProducts(); // Tải lại số lượng tồn kho mới nhất lên lưới POS
        }

        // Các hàm dưới do Designer tạo, giữ lại để khỏi lỗi build.
        private void panel1_Paint(object sender, PaintEventArgs e) { }
        private void btnSearch_Click(object sender, EventArgs e) { ApplyFilter(); }
        private void pnlSummary_Paint(object sender, PaintEventArgs e) { }
        private void pnlTotal_Paint(object sender, PaintEventArgs e) { }
        private void label1_Click(object sender, EventArgs e) { }
    }
}
