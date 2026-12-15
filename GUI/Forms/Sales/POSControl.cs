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
using BLL.Services.Interfaces;
using GUI.Forms.Customers;
using GUI.UserControls;
using Microsoft.Extensions.DependencyInjection;

namespace GUI.Forms.Sales
{
    public partial class POSControl : UserControl
    {
        private const int MinCardWidth = 260;
        // CSDL mới có >1000 sản phẩm: chỉ vẽ một phần trước, bấm "Hiện thêm" để tải tiếp.
        private const int CardsPerPage = 120;
        private const int CardGap = 16;
        private const int GridPad = 16; // lề trên và dưới của lưới
        private static readonly CultureInfo Vi = new("vi-VN");
        private static readonly Color Primary = AppTheme.Primary;
        private static readonly Color TextDark = AppTheme.TextDark;

        // ĐỔI 1: thêm ImageFile (tên file ảnh trong Images\Products)
        private record ProductItem(int Id, string Name, decimal Price, int Stock, int CategoryId, string Barcode, string? ImageFile);

        private readonly List<ProductItem> _allProducts = new();
        private readonly List<CartItemDTO> _cart = new();
        private readonly List<(Button Btn, int CategoryId)> _chips = new();
        private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 300 };
        private Panel pnlGrid = null!;       // thay cho flpProducts, xếp thẻ bằng tọa độ
        private int _selectedCategoryId = 0; // 0 = Tất cả
        private int _visibleCardCount = CardsPerPage;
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

            SetupGridPanel();
            LoadProducts();
            SetupCategoryChips();
            SetupSearch();
            SetupDiscountInteractions();
            SetupCustomerInteractions();

            flpCart.Resize += (s, e) => ResizeCartItems();
            btnPay.Click += BtnPay_Click;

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

            pnlGrid.Resize += (s, e) => LayoutCards();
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

                var dbProducts = await productService.GetAllAsync();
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
                            p.StockQuantity,
                            p.CategoryId,
                            p.Barcode ?? "",
                            p.ImageUrl
                        ));
                    }
                    ApplyFilter();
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

                    RebuildCategoryChips(items);
                    ApplyFilter();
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
                Name = $"btnCat_{categoryId}",
                Font = ChipFont,
                Size = new Size(width, 38),
                Margin = new Padding(0, 0, 8, 8),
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

        // ---------- Lọc và vẽ lưới sản phẩm ----------
        private void ApplyFilter(bool resetPage = true)
        {
            string keyword = Normalize(txtSearch.Text.Trim());
            if (resetPage) _visibleCardCount = CardsPerPage; // mỗi lần lọc/tìm kiếm bắt đầu từ trang đầu

            var result = _allProducts.Where(p =>
                (_selectedCategoryId == 0 || p.CategoryId == _selectedCategoryId) &&
                (keyword.Length == 0 ||
                 Normalize(p.Name).Contains(keyword) ||
                 p.Barcode.Contains(keyword))).ToList();

            RenderProducts(result);
        }

        private void RenderProducts(List<ProductItem> products)
        {
            pnlGrid.SuspendLayout();

            // Về đầu danh sách trước khi xóa thẻ cũ
            pnlGrid.AutoScrollPosition = new Point(0, 0);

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
            foreach (var p in products.Take(_visibleCardCount))
            {
                var card = new ucProductCard();
                string? img = ImagePathOf(p.ImageFile);   // ĐỔI 4: truyền đường dẫn ảnh thay vì null
                card.SetData(p.Id, p.Name, p.Price, p.Stock, img);
                card.ProductClicked += (s, id) => AddToCart(p.Id, p.Name, p.Price, p.Stock, img);
                pnlGrid.Controls.Add(card);
            }

            if (products.Count > _visibleCardCount)
            {
                var more = new Button
                {
                    Name = "btnShowMore",
                    Text = $"Hiện thêm ({products.Count - _visibleCardCount} sản phẩm)",
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    ForeColor = TextDark,
                    Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                more.FlatAppearance.BorderColor = Color.FromArgb(210, 214, 224);
                more.Click += (_, _) =>
                {
                    _visibleCardCount += CardsPerPage;
                    ApplyFilter(resetPage: false);
                };
                pnlGrid.Controls.Add(more);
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
            pnlGrid.AutoScrollPosition = new Point(0, 0);

            for (int i = 0; i < cards.Count; i++)
            {
                int row = i / cols;
                int col = i % cols;
                cards[i].Size = new Size(cardWidth, cardHeight);
                cards[i].Location = new Point(col * (cardWidth + CardGap), topPad + row * (cardHeight + CardGap));
            }

            int rows = cards.Count == 0 ? 0 : (cards.Count + cols - 1) / cols;
            int contentHeight = topPad + rows * (cardHeight + CardGap);

            var more = pnlGrid.Controls.OfType<Button>().FirstOrDefault(b => b.Name == "btnShowMore");
            if (more != null)
            {
                more.Size = new Size(cardWidth, 38);
                more.Location = new Point(0, contentHeight + CardGap);
                contentHeight += CardGap + 38;
            }

            contentHeight += GridPad;
            pnlGrid.AutoScrollMinSize = new Size(0, contentHeight);

            pnlGrid.ResumeLayout(true);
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
            return Math.Max(0, subtotal - _discount + _tax);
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
                var ctl = new ucCartItem { Margin = new Padding(0, 0, 0, 8) };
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

            decimal total = Math.Max(0, subtotal - _discount + _tax);
            lblSubtotal.Text = Money(subtotal);
            if (_discount > 0)
            {
                lblDiscount.Text = _isDiscountPercent
                    ? $"-{Money(_discount)} ({_discountPercent:0.#}%) ✎"
                    : $"-{Money(_discount)} ✎";
                lblDiscount.ForeColor = Color.FromArgb(220, 38, 38);
            }
            else
            {
                lblDiscount.Text = "0đ ✎";
                lblDiscount.ForeColor = Color.FromArgb(0, 112, 243);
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
                BackColor = Color.FromArgb(240, 249, 255),
                Padding = new Padding(12, 6, 12, 6),
                Cursor = Cursors.Hand
            };
            pnlCustomerHeader.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(186, 230, 253), 1);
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
                Padding = new Padding(4, 2, 4, 2)
            };

            lblCustomerName = new Label
            {
                Text = "Khách lẻ",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = Color.FromArgb(15, 23, 42),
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
                Text = "🔍 Chọn",
                Font = new Font("Segoe UI Semibold", 8.5F),
                ForeColor = Color.FromArgb(0, 112, 243),
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 75,
                Margin = new Padding(4, 4, 0, 4)
            };
            btnSelectCustomer.FlatAppearance.BorderColor = Color.FromArgb(186, 230, 253);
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
                lblCustomerInfo.Text = $"{_selectedCustomer.Phone} • {_selectedCustomer.RewardPoints}⭐ ({_selectedCustomer.TierName})";
                lblCustomerName.ForeColor = Color.FromArgb(0, 112, 243);
                btnSelectCustomer.Text = "✕ Bỏ";
                btnSelectCustomer.ForeColor = Color.FromArgb(220, 38, 38);
            }
            else
            {
                lblCustomerName.Text = "Khách lẻ";
                lblCustomerInfo.Text = "Nhấp để tìm kiếm hoặc thêm khách tích điểm";
                lblCustomerName.ForeColor = Color.FromArgb(15, 23, 42);
                btnSelectCustomer.Text = "🔍 Chọn";
                btnSelectCustomer.ForeColor = Color.FromArgb(0, 112, 243);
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

        private async void BtnPay_Click(object? sender, EventArgs e)
        {
            if (_cart.Count == 0)
            {
                MessageBox.Show("Giỏ hàng đang trống.", "Thanh toán",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            decimal total = CalcTotal();

            using var frm = new PaymentForm(total, _cart, _discount, _tax);
            if (frm.ShowDialog(this) != DialogResult.OK) return;

            string invoiceNo = "";
            int earnedPoints = 0;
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

                    int customerId = _selectedCustomer?.Id ?? 4; // 4 là Khách lẻ trong CSDL

                    var dto = new CreateSaleInvoiceDto(
                        CustomerId: customerId,
                        SubTotal: subtotal,
                        DiscountAmount: _discount,
                        TotalAmount: total,
                        PaymentMethod: frm.SelectedMethod,
                        Items: invoiceItems
                    );

                    invoiceNo = await invoiceService.CreateSaleInvoiceAsync(dto);

                    // Tự động tích điểm thưởng cho khách hàng nếu là khách định danh
                    if (_selectedCustomer != null && _selectedCustomer.Id != 4 && _selectedCustomer.Phone != "0000000000")
                    {
                        var customerService = scope.ServiceProvider.GetRequiredService<ICustomerService>();
                        earnedPoints = await customerService.EarnRewardPointsAsync(_selectedCustomer.Id, total);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi lưu hóa đơn: {ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string pointsNotice = earnedPoints > 0
                ? $"\n⭐ Tích điểm: {_selectedCustomer!.Name} được cộng +{earnedPoints} điểm thưởng (Tổng điểm: {_selectedCustomer.RewardPoints + earnedPoints} ⭐)!"
                : "";

            MessageBox.Show(
                $"Thanh toán thành công!\n\n" +
                $"Mã hóa đơn: {invoiceNo}\n" +
                $"Khách hàng: {customerDisplayName}\n" +
                $"Tổng tiền: {Money(total)}\n" +
                $"Tiền thừa: {Money(frm.Change)}" +
                pointsNotice + "\n\n" +
                "Hóa đơn đã được lưu vào hệ thống và trừ tồn kho thành công.",
                "Thanh toán hoàn tất", MessageBoxButtons.OK, MessageBoxIcon.Information);

            // Xóa giỏ hàng và làm mới tồn kho
            _cart.Clear();
            _discount = 0;
            _discountPercent = 0;
            _isDiscountPercent = false;
            _discountReason = "";
            _selectedCustomer = null;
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
