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
        private const decimal PointRedeemValueVnd = 1_000m; // 1 điểm thưởng = 1.000đ giảm giá
        private decimal _discount = 0;       // Tiền giảm giá thủ công (% hoặc VNĐ)
        private decimal _discountPercent = 0; // % giảm giá nếu áp dụng theo %
        private bool _isDiscountPercent = false; // Đang giảm theo % hay VNĐ
        private string _discountReason = ""; // Ghi chú / lý do giảm giá
        private int _redeemedPoints = 0;     // Số điểm thưởng khách đổi giảm giá
        private decimal _tax = 0;            // Thuế VAT (mặc định 0%)

        // Quản lý khách hàng chọn tại POS
        private CustomerDto? _selectedCustomer;
        private Panel pnlCustomerHeader = null!;
        private Label lblCustomerName = null!;
        private Label lblCustomerInfo = null!;
        private Button btnSelectCustomer = null!;
        private Button btnRedeemPoints = null!;
        private bool _productLoadFailed;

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

        // ---------- Dữ liệu sản phẩm (100% từ SQL Server qua IProductService) ----------
        private void LoadProducts()
        {
            _productLoadFailed = false;
            _ = LoadProductsFromDbAsync();
        }

        private async Task LoadProductsFromDbAsync()
        {
            try
            {
                if (Program.ServiceProvider == null)
                {
                    _productLoadFailed = true;
                    SafeUi(() => ApplyFilter());
                    return;
                }

                using var scope = Program.ServiceProvider.CreateScope();
                var productService = scope.ServiceProvider.GetService<IProductService>();
                if (productService == null)
                {
                    _productLoadFailed = true;
                    SafeUi(() => ApplyFilter());
                    return;
                }

                var dbProducts = await productService.GetAllAsync();
                _productLoadFailed = false;

                SafeUi(() =>
                {
                    _allProducts.Clear();
                    if (dbProducts != null)
                    {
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
                    }
                    ApplyFilter();
                });
            }
            catch
            {
                _productLoadFailed = true;
                SafeUi(() =>
                {
                    _allProducts.Clear();
                    ApplyFilter();
                });
            }
        }

        private void SafeUi(Action action)
        {
            if (IsDisposed) return;
            if (IsHandleCreated)
            {
                BeginInvoke(action);
                return;
            }
            EventHandler? onHandleCreated = null;
            onHandleCreated = (_, _) =>
            {
                HandleCreated -= onHandleCreated;
                if (!IsDisposed) BeginInvoke(action);
            };
            HandleCreated += onHandleCreated;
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
                string emptyText;
                Color emptyColor = Color.FromArgb(160, 164, 174);
                if (_productLoadFailed)
                {
                    emptyText = "Không thể tải danh sách sản phẩm từ cơ sở dữ liệu.";
                    emptyColor = Color.FromArgb(220, 38, 38);
                }
                else if (_allProducts.Count == 0)
                {
                    emptyText = "Chưa có sản phẩm nào trong cơ sở dữ liệu.";
                }
                else if (txtSearch.Text.Trim().Length == 0 && _selectedCategoryId != 0)
                {
                    emptyText = "Danh mục này hiện chưa có sản phẩm.";
                }
                else
                {
                    emptyText = "Không tìm thấy sản phẩm.";
                }

                pnlGrid.Controls.Add(new Label
                {
                    Text = emptyText,
                    AutoSize = true,
                    Font = new Font("Segoe UI", 11F),
                    ForeColor = emptyColor,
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
        private bool IsNamedCustomer => _selectedCustomer != null && _selectedCustomer.Phone != "0000000000";

        private decimal CalcPointDiscount(decimal subtotal, decimal manualDiscount)
        {
            if (!IsNamedCustomer || _redeemedPoints <= 0) return 0m;
            return Math.Min(_redeemedPoints * PointRedeemValueVnd, Math.Max(0, subtotal - manualDiscount));
        }

        private decimal CalcTotal()
        {
            decimal subtotal = _cart.Sum(x => x.LineTotal);
            decimal manualDiscount = Math.Min(_discount, subtotal);
            decimal pointDiscount = CalcPointDiscount(subtotal, manualDiscount);
            return Math.Max(0, subtotal - manualDiscount - pointDiscount + _tax);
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
            if (_cart.Count == 0)
            {
                _redeemedPoints = 0;
            }

            // Tự động tính lại tiền giảm theo subtotal mới nếu giảm theo %
            if (_isDiscountPercent && _discountPercent > 0)
            {
                _discount = Math.Round(subtotal * (_discountPercent / 100m), 0);
            }
            else
            {
                _discount = Math.Min(_discount, subtotal);
            }

            // Giới hạn điểm đổi theo số điểm hiện có và tổng tiền sau giảm giá thủ công
            if (!IsNamedCustomer || _selectedCustomer == null || _selectedCustomer.RewardPoints <= 0)
            {
                _redeemedPoints = 0;
            }
            else
            {
                int maxByTotal = (int)Math.Floor(Math.Max(0, subtotal - _discount) / PointRedeemValueVnd);
                int maxAllowed = Math.Min(_selectedCustomer.RewardPoints, maxByTotal);
                if (_redeemedPoints > maxAllowed) _redeemedPoints = Math.Max(0, maxAllowed);
            }

            decimal pointDiscount = CalcPointDiscount(subtotal, _discount);
            decimal totalDiscount = Math.Min(subtotal, _discount + pointDiscount);
            decimal total = Math.Max(0, subtotal - totalDiscount + _tax);

            lblSubtotal.Text = Money(subtotal);
            if (totalDiscount > 0)
            {
                if (_discount > 0 && pointDiscount > 0)
                    lblDiscount.Text = $"-{Money(totalDiscount)} (Đổi {_redeemedPoints}⭐) ✎";
                else if (pointDiscount > 0)
                    lblDiscount.Text = $"-{Money(pointDiscount)} (Đổi {_redeemedPoints}⭐) ✎";
                else if (_isDiscountPercent)
                    lblDiscount.Text = $"-{Money(_discount)} ({_discountPercent:0.#}%) ✎";
                else
                    lblDiscount.Text = $"-{Money(_discount)} ✎";
                lblDiscount.ForeColor = Color.FromArgb(220, 38, 38);
            }
            else
            {
                lblDiscount.Text = "0đ ✎";
                lblDiscount.ForeColor = Color.FromArgb(0, 112, 243);
            }

            lblTax.Text = Money(_tax);
            lblTotal.Text = Money(total);
            UpdateRedeemButton();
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
                Width = 72,
                Margin = new Padding(4, 4, 0, 4)
            };
            btnSelectCustomer.FlatAppearance.BorderColor = Color.FromArgb(186, 230, 253);
            btnSelectCustomer.Click += (s, e) =>
            {
                if (_selectedCustomer != null)
                {
                    _selectedCustomer = null;
                    _redeemedPoints = 0;
                    UpdateCustomerCard();
                    RefreshCart();
                }
                else
                {
                    OpenCustomerLookupDialog();
                }
            };

            btnRedeemPoints = new Button
            {
                Text = "⭐ Đổi điểm",
                Font = new Font("Segoe UI Semibold", 8.2F),
                ForeColor = Color.FromArgb(180, 83, 9),
                BackColor = Color.FromArgb(254, 243, 199),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 88,
                Visible = false,
                Margin = new Padding(4, 4, 4, 4)
            };
            btnRedeemPoints.FlatAppearance.BorderColor = Color.FromArgb(252, 211, 77);
            btnRedeemPoints.Click += (s, e) => OpenRedeemPointsDialog();

            var pnlBtnGap = new Panel
            {
                Dock = DockStyle.Right,
                Width = 4,
                BackColor = Color.Transparent
            };

            pnlCustomerHeader.Controls.Add(pnlText);
            pnlCustomerHeader.Controls.Add(btnRedeemPoints);
            pnlCustomerHeader.Controls.Add(pnlBtnGap);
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

        private void UpdateRedeemButton()
        {
            if (btnRedeemPoints == null) return;
            bool canShow = IsNamedCustomer && _selectedCustomer != null && _selectedCustomer.RewardPoints > 0;
            btnRedeemPoints.Visible = canShow;
            if (!canShow) return;

            if (_redeemedPoints > 0)
            {
                btnRedeemPoints.Text = $"⭐ -{_redeemedPoints}";
                btnRedeemPoints.BackColor = Color.FromArgb(253, 230, 138);
                btnRedeemPoints.ForeColor = Color.FromArgb(146, 64, 14);
            }
            else
            {
                btnRedeemPoints.Text = "⭐ Đổi điểm";
                btnRedeemPoints.BackColor = Color.FromArgb(254, 243, 199);
                btnRedeemPoints.ForeColor = Color.FromArgb(180, 83, 9);
            }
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
            UpdateRedeemButton();
        }

        private void OpenRedeemPointsDialog()
        {
            if (!IsNamedCustomer || _selectedCustomer == null) return;
            if (_cart.Count == 0)
            {
                MessageBox.Show("Vui lòng thêm sản phẩm vào giỏ hàng trước khi đổi điểm thưởng.",
                    "Đổi điểm thưởng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            decimal subtotal = _cart.Sum(x => x.LineTotal);
            decimal availableAmount = Math.Max(0, subtotal - _discount);
            int maxByTotal = (int)Math.Floor(availableAmount / PointRedeemValueVnd);
            int maxRedeem = Math.Min(_selectedCustomer.RewardPoints, maxByTotal);

            if (maxRedeem <= 0)
            {
                string msg = _selectedCustomer.RewardPoints <= 0
                    ? "Khách hàng hiện chưa có điểm thưởng để đổi."
                    : $"Giá trị đơn hàng sau giảm giá ({Money(availableAmount)}) chưa đủ để đổi điểm (tối thiểu {Money(PointRedeemValueVnd)}).";
                MessageBox.Show(msg, "Đổi điểm thưởng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new Form
            {
                Text = "Đổi điểm thưởng giảm giá",
                Size = new Size(380, 260),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5F)
            };

            var lblInfo = new Label
            {
                Text = $"Khách hàng: {_selectedCustomer.Name}\nĐiểm hiện có: {_selectedCustomer.RewardPoints:N0}⭐  •  Tỷ lệ: 1 điểm = {Money(PointRedeemValueVnd)}\nTối đa có thể đổi cho đơn này: {maxRedeem:N0}⭐",
                Location = new Point(20, 16),
                Size = new Size(330, 56),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            var lblInput = new Label
            {
                Text = "Số điểm muốn đổi:",
                Location = new Point(20, 82),
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 9.5F)
            };

            var numPoints = new NumericUpDown
            {
                Location = new Point(165, 79),
                Width = 100,
                Minimum = 0,
                Maximum = maxRedeem,
                Value = Math.Min(_redeemedPoints, maxRedeem),
                ThousandsSeparator = true,
                TextAlign = HorizontalAlignment.Right
            };

            var lblPreview = new Label
            {
                Location = new Point(20, 118),
                Size = new Size(330, 26),
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 163, 74)
            };

            void UpdatePreview() =>
                lblPreview.Text = $"Giảm giá từ điểm: -{Money(numPoints.Value * PointRedeemValueVnd)}";
            numPoints.ValueChanged += (_, _) => UpdatePreview();
            UpdatePreview();

            var btnZero = new Button { Text = "0 điểm", Location = new Point(20, 148), Size = new Size(72, 28), FlatStyle = FlatStyle.Flat };
            var btnHalf = new Button { Text = "50%", Location = new Point(98, 148), Size = new Size(64, 28), FlatStyle = FlatStyle.Flat };
            var btnMax = new Button { Text = "Tối đa", Location = new Point(168, 148), Size = new Size(76, 28), FlatStyle = FlatStyle.Flat };
            btnZero.Click += (_, _) => numPoints.Value = 0;
            btnHalf.Click += (_, _) => numPoints.Value = maxRedeem / 2;
            btnMax.Click += (_, _) => numPoints.Value = maxRedeem;

            var btnOk = new Button
            {
                Text = "Áp dụng",
                DialogResult = DialogResult.OK,
                Location = new Point(178, 185),
                Size = new Size(90, 32),
                BackColor = Color.FromArgb(0, 112, 243),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9.5F)
            };
            btnOk.FlatAppearance.BorderSize = 0;

            var btnCancel = new Button
            {
                Text = "Hủy",
                DialogResult = DialogResult.Cancel,
                Location = new Point(276, 185),
                Size = new Size(74, 32),
                FlatStyle = FlatStyle.Flat
            };

            dlg.Controls.AddRange(new Control[] { lblInfo, lblInput, numPoints, lblPreview, btnZero, btnHalf, btnMax, btnOk, btnCancel });
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _redeemedPoints = (int)numPoints.Value;
                RefreshCart();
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
                var nextCustomer = dlg.IsWalkInCustomer ? null : dlg.SelectedCustomer;
                if (nextCustomer?.Id != _selectedCustomer?.Id)
                {
                    _redeemedPoints = 0;
                }
                _selectedCustomer = nextCustomer;
                UpdateCustomerCard();
                RefreshCart();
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

            decimal subtotal = _cart.Sum(x => x.LineTotal);
            decimal manualDiscount = Math.Min(_discount, subtotal);
            decimal pointDiscount = CalcPointDiscount(subtotal, manualDiscount);
            decimal totalDiscount = Math.Min(subtotal, manualDiscount + pointDiscount);
            int redeemedUsed = pointDiscount > 0 ? _redeemedPoints : 0;
            decimal total = CalcTotal();

            using var frm = new PaymentForm(total, _cart, totalDiscount, _tax);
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
                    var customerService = scope.ServiceProvider.GetRequiredService<ICustomerService>();

                    // Phân bổ tổng giảm giá (thủ công + đổi điểm) xuống từng dòng theo tỷ lệ LineTotal / SubTotal
                    var invoiceItems = new List<CreateSaleInvoiceItemDto>();
                    decimal remainingDiscount = totalDiscount;

                    for (int itemIdx = 0; itemIdx < _cart.Count; itemIdx++)
                    {
                        var item = _cart[itemIdx];
                        decimal itemSubtotal = item.LineTotal;
                        decimal alloc = 0;

                        if (subtotal > 0 && totalDiscount > 0)
                        {
                            if (itemIdx == _cart.Count - 1)
                            {
                                alloc = Math.Max(0, remainingDiscount);
                            }
                            else
                            {
                                alloc = Math.Round(totalDiscount * (itemSubtotal / subtotal), 0);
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

                    // Tra cứu động khách lẻ theo SĐT 0000000000 thay vì hardcode Id = 4
                    int customerId;
                    if (_selectedCustomer != null)
                    {
                        customerId = _selectedCustomer.Id;
                    }
                    else
                    {
                        var walkIns = await customerService.SearchCustomersAsync("0000000000");
                        var walkIn = walkIns.FirstOrDefault(c => c.Phone == "0000000000");
                        customerId = walkIn?.Id ?? 4;
                    }

                    var dto = new CreateSaleInvoiceDto(
                        CustomerId: customerId,
                        SubTotal: subtotal,
                        DiscountAmount: totalDiscount,
                        TotalAmount: total,
                        PaymentMethod: frm.SelectedMethod,
                        Items: invoiceItems
                    );

                    invoiceNo = await invoiceService.CreateSaleInvoiceAsync(dto);

                    // Thông báo cập nhật cảnh báo tồn kho trên MainForm ngay sau khi bán hàng
                    StockEvents.RaiseChanged();

                    // Xử lý trừ điểm đổi thưởng (nếu có) và cộng điểm tích lũy cho khách định danh
                    if (IsNamedCustomer && _selectedCustomer != null)
                    {
                        if (redeemedUsed > 0)
                        {
                            await customerService.AdjustPointsAsync(
                                _selectedCustomer.Id,
                                -redeemedUsed,
                                $"Đổi điểm giảm giá hóa đơn {invoiceNo}");
                        }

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

            string pointsNotice = "";
            if (IsNamedCustomer && _selectedCustomer != null && (redeemedUsed > 0 || earnedPoints > 0))
            {
                int finalPoints = _selectedCustomer.RewardPoints - redeemedUsed + earnedPoints;
                if (redeemedUsed > 0)
                    pointsNotice += $"\n🎁 Đổi điểm: -{redeemedUsed:N0} điểm (-{Money(pointDiscount)})";
                if (earnedPoints > 0)
                    pointsNotice += $"\n⭐ Tích điểm: {_selectedCustomer.Name} được cộng +{earnedPoints:N0} điểm thưởng";
                pointsNotice += $"\n   Tổng điểm hiện tại: {finalPoints:N0} ⭐";
            }

            MessageBox.Show(
                $"Thanh toán thành công!\n\n" +
                $"Mã hóa đơn: {invoiceNo}\n" +
                $"Khách hàng: {customerDisplayName}\n" +
                $"Tổng tiền: {Money(total)}\n" +
                $"Tiền thừa: {Money(frm.Change)}" +
                pointsNotice + "\n\n" +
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
            _redeemedPoints = 0;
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
