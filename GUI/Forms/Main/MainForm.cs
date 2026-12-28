using BLL.Services.Interfaces;
using GUI.Forms.InvoiceAndReturn;
using GUI.Forms.Products;
using GUI.Forms.Sales;
using GUI.Forms.Warehouse;
using Microsoft.Extensions.DependencyInjection;

namespace GUI.Forms.Main
{
    public partial class MainForm : Form
    {
        // Một "trang" trong hệ thống: thuộc nhóm menu nào, tên hiển thị, cách tạo nội dung
        private sealed record Page(string Group, string Text, Func<Control> Create);

        private static readonly Color SidebarBg = AppTheme.SidebarBg;
        private static readonly Color SidebarHover = AppTheme.SidebarHover;
        private static readonly Color Primary = AppTheme.Primary;
        private static readonly Font NavActiveFont = new("Segoe UI Semibold", 9.75F, FontStyle.Bold);
        private static readonly Font NavFont = new("Segoe UI", 9.75F);

        private readonly IServiceProvider? _sp;
        private readonly List<Page> _pages = new();
        private readonly Dictionary<Page, Button> _navButtons = new();
        private readonly Dictionary<string, (Button Header, Panel Panel)> _groupPanels = new();
        // Giữ lại POSControl giữa các lần điều hướng để không mất giỏ hàng
        // (cần thiết khi chuyển từ Build PC sang POS).
        private readonly HashSet<Control> _cachedViews = new();
        private POSControl? _posView;
        private Page? _posPage;
        private Page? _current;
        public bool LoggedOut { get; private set; }

        // Mục "Cảnh báo tồn kho" có huy hiệu hiển thị số sản phẩm đang bị cảnh báo
        private const string AlertPageText = "Cảnh báo tồn kho";
        private Page? _alertPage;

        // Constructor cho Visual Studio Designer (không có logic)
        public MainForm()
        {
            InitializeComponent();
        }

        // Constructor dùng khi chạy thật (DI tự chọn constructor này)
        public MainForm(IServiceProvider sp) : this()
        {
            _sp = sp;
            WindowState = FormWindowState.Maximized;

            // ===== Danh sách màn hình (sửa/thêm ở đây) =====
            _pages.AddRange(new[]
            {
                new Page("Bán hàng", "Bán hàng (POS)",       GetOrCreatePosView),
                new Page("Bán hàng", "Tư vấn Build PC",      CreateBuildPcPage),
                new Page("Bán hàng", "Quản lý đơn hàng",     () => AsChild(_sp!.GetRequiredService<frmDanhSachHoaDon>())),
                new Page("Bán hàng", "Khách hàng & Tích điểm", () => AsChild(_sp!.GetRequiredService<GUI.Forms.Customers.CustomerManagementForm>())),
                new Page("Bán hàng", "Yêu cầu đổi trả",      () => AsChild(_sp!.GetRequiredService<frmYeuCauDoiTra>())),
                new Page("Kho",      "Sản phẩm",             () => AsChild(_sp!.GetRequiredService<ProductForm>())),
                new Page("Kho",      "Danh mục",             () => AsChild(_sp!.GetRequiredService<CategoryForm>())),
                new Page("Kho",      "Thương hiệu",          () => AsChild(_sp!.GetRequiredService<BrandForm>())),
                new Page("Kho",      "Nhà cung cấp",         () => AsChild(_sp!.GetRequiredService<SupplierForm>())),
                new Page("Kho",      "Phiếu nhập kho",       () => AsChild(_sp!.GetRequiredService<ReceiptForm>())),
                new Page("Kho",      "Phiếu xuất kho",       () => AsChild(_sp!.GetRequiredService<IssueForm>())),
                new Page("Kho",      "Kiểm kê kho",          () => AsChild(_sp!.GetRequiredService<StockTakeForm>())),
                new Page("Kho",      AlertPageText,          () => AsChild(_sp!.GetRequiredService<StockAlertForm>())),
                new Page("Kho",      "Nhận hàng hoàn",       () => AsChild(_sp!.GetRequiredService<frmNhanHang>())),
                new Page("Nhân sự",  "Nhân viên",            () => AsChild(_sp!.GetRequiredService<GUI.Forms.HumanResource.EmployeeManagementForm>())),
                new Page("Nhân sự",  "Chấm công",            () => AsChild(_sp!.GetRequiredService<GUI.Forms.HumanResource.AttendanceManagementForm>())),
                new Page("Nhân sự",  "Bảng lương",           () => AsChild(_sp!.GetRequiredService<GUI.Forms.HumanResource.PayrollManagementForm>())),
                new Page("Báo cáo",  "Dashboard thống kê",   () => AsChild(_sp!.GetRequiredService<GUI.Forms.Dashboard.DashboardForm>())),
                new Page("Báo cáo",  "Báo cáo & Xuất file",  () => AsChild(_sp!.GetRequiredService<GUI.Forms.Reports.ReportManagementForm>())),
                new Page("Báo cáo",  "Báo cáo đổi trả",      () => AsChild(_sp!.GetRequiredService<frmBaoCaoDoiTra>())),
            });

            _pages.RemoveAll(p => !CanAccessPage(p));

            _alertPage = _pages.FirstOrDefault(p => p.Text == AlertPageText);
            _posPage = _pages.FirstOrDefault(p => p.Text == "Bán hàng (POS)");

            BuildMenu();
            BuildSidebar();
            Load += (_, _) =>
            {
                UpdateUserHeader();
                if (_pages.Count > 0)
                    NavigateTo(_pages[0]); // mặc định mở trang đầu tiên được phép
            };

            // Huy hiệu cảnh báo: cập nhật lúc mở app và mỗi khi tồn kho thay đổi (nhập/xuất/kiểm kê...)
            Load += async (_, _) => await RefreshAlertBadgeAsync();
            StockEvents.Changed += OnStockChanged;
            FormClosed += (_, _) => StockEvents.Changed -= OnStockChanged;
            Disposed += (_, _) =>
            {
                foreach (var view in _cachedViews) view.Dispose();
                _cachedViews.Clear();
            };
        }

        private void UpdateUserHeader()
        {
            string name = AppSession.CurrentFullName ?? "Quản trị viên";
            string role = AppSession.CurrentRole ?? "Admin";

            lblUserInfo.AutoEllipsis = true;
            lblUserInfo.TextAlign = ContentAlignment.MiddleRight;
            lblUserInfo.MaximumSize = new Size(420, 40);
            lblUserInfo.MinimumSize = new Size(270, 40);
            lblUserInfo.Text = $"👤 {name}  •  {role}";

            // Nếu chuỗi dài (đặc biệt với vai trò nhân viên bán hàng), chuyển vai trò sang tên ngắn
            // để không bị xuống dòng từng từ trong header.
            if (TextRenderer.MeasureText(lblUserInfo.Text, lblUserInfo.Font).Width > 390)
            {
                string shortRole = role switch
                {
                    RoleNames.Sales => "NV bán hàng",
                    RoleNames.Warehouse => "NV kho",
                    RoleNames.Manager => "Quản lý",
                    RoleNames.Admin => "Admin",
                    _ => role
                };
                lblUserInfo.Text = $"👤 {name}  •  {shortRole}";
            }
        }

        /// <summary>
        /// Quy tắc ẩn menu/sidebar theo 4 vai trò của hệ thống.
        /// Đây chỉ là ẩn giao diện; service/BLL vẫn giữ kiểm tra quyền nghiệp vụ riêng.
        /// </summary>
        private static bool CanAccessPage(Page page)
        {
            string role = AppSession.CurrentRole ?? RoleNames.Admin;

            return role switch
            {
                RoleNames.Admin => true,

                RoleNames.Manager => page.Group switch
                {
                    "Bán hàng" => true,
                    "Kho" => true,
                    "Nhân sự" => false,
                    "Báo cáo" => true,
                    _ => false
                },

                RoleNames.Sales => page.Text switch
                {
                    "Bán hàng (POS)" => true,
                    "Tư vấn Build PC" => true,
                    "Quản lý đơn hàng" => true,
                    "Khách hàng & Tích điểm" => true,
                    "Yêu cầu đổi trả" => true,
                    _ => false
                },

                RoleNames.Warehouse => page.Text switch
                {
                    "Sản phẩm" => true,
                    "Danh mục" => true,
                    "Thương hiệu" => true,
                    "Nhà cung cấp" => true,
                    "Phiếu nhập kho" => true,
                    "Phiếu xuất kho" => true,
                    "Kiểm kê kho" => true,
                    "Cảnh báo tồn kho" => true,
                    "Nhận hàng hoàn" => true,
                    _ => false
                },

                _ => false
            };
        }

        // ------------------------------------------------ Dựng phần động
        // Menu "Hệ thống" đã có trong Designer; các nhóm còn lại sinh từ _pages
        private void BuildMenu()
        {
            foreach (var group in _pages.GroupBy(p => p.Group))
            {
                var parent = new ToolStripMenuItem(group.Key.Replace("&", "&&"));
                foreach (var p in group)
                {
                    var item = new ToolStripMenuItem(p.Text.Replace("&", "&&"), null, (_, _) => NavigateTo(p));
                    parent.DropDownItems.Add(item);
                }
                menuStrip.Items.Add(parent);
            }
        }

        private static string GetGroupIcon(string group) => group switch
        {
            "Bán hàng" => "🛒 Bán hàng",
            "Kho"      => "📦 Quản lý kho",
            "Nhân sự"  => "👥 Nhân sự & Lương",
            "Báo cáo"  => "📊 Báo cáo & Thống kê",
            _          => $"📁 {group}"
        };

        // Nút điều hướng bên trái dạng Accordion (thu gọn / mở rộng)
        private void BuildSidebar()
        {
            pnlNav.SuspendLayout();
            pnlNav.AutoScroll = false;
            pnlNav.HorizontalScroll.Maximum = 0;
            pnlNav.HorizontalScroll.Enabled = false;
            pnlNav.HorizontalScroll.Visible = false;
            pnlNav.AutoScroll = true;
            pnlNav.Controls.Clear();
            _navButtons.Clear();
            _groupPanels.Clear();

            // Duyệt ngược các nhóm để khi Dock = Top thứ tự hiển thị từ trên xuống dưới
            foreach (var group in _pages.GroupBy(p => p.Group).Reverse())
            {
                string groupKey = group.Key;
                var childPanel = new Panel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    BackColor = SidebarBg
                };

                // Thêm các nút con vào panel con (duyệt ngược để Dock Top theo đúng thứ tự)
                foreach (var p in group.Reverse())
                {
                    var btn = new Button
                    {
                        Text = $"•  {p.Text}",
                        UseMnemonic = false,
                        AutoEllipsis = true,
                        Dock = DockStyle.Top,
                        Height = 38,
                        FlatStyle = FlatStyle.Flat,
                        TextAlign = ContentAlignment.MiddleLeft,
                        Padding = new Padding(22, 0, 0, 0),
                        Font = AppTheme.FontSmall,
                        ForeColor = AppTheme.SidebarText,
                        BackColor = SidebarBg,
                        Cursor = Cursors.Hand
                    };
                    btn.FlatAppearance.BorderSize = 0;
                    btn.FlatAppearance.MouseOverBackColor = SidebarHover;
                    btn.Click += (_, _) => NavigateTo(p);

                    _navButtons[p] = btn;
                    childPanel.Controls.Add(btn);
                }

                // Nút tiêu đề nhóm (Accordion Header)
                var headerBtn = new Button
                {
                    Text = $"{GetGroupIcon(groupKey)}   ▼",
                    UseMnemonic = false,
                    AutoEllipsis = true,
                    Dock = DockStyle.Top,
                    Height = 42,
                    FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(12, 0, 10, 0),
                    Font = NavActiveFont,
                    ForeColor = AppTheme.SidebarHeaderText,
                    BackColor = AppTheme.SidebarSubtle,
                    Cursor = Cursors.Hand
                };
                headerBtn.FlatAppearance.BorderSize = 0;
                headerBtn.FlatAppearance.MouseOverBackColor = AppTheme.SidebarHover;

                headerBtn.Click += (_, _) =>
                {
                    childPanel.Visible = !childPanel.Visible;
                    headerBtn.Text = $"{GetGroupIcon(groupKey)}   {(childPanel.Visible ? "▼" : "▶")}";
                };

                _groupPanels[groupKey] = (headerBtn, childPanel);

                // Thêm panel con trước, header sau (header nằm trên panel con)
                pnlNav.Controls.Add(childPanel);
                pnlNav.Controls.Add(headerBtn);
            }

            pnlNav.ResumeLayout(true);
        }

        // ------------------------------------------------- Điều hướng
        private void NavigateTo(Page page)
        {
            if (!CanAccessPage(page))
            {
                MessageBox.Show("Tài khoản của bạn không có quyền truy cập chức năng này.",
                    "Phân quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_current == page) return;

            var old = pnlContent.Controls.Cast<Control>().FirstOrDefault();
            pnlContent.Controls.Clear();
            // View được cache (POS) phải giữ lại để bảo toàn giỏ hàng.
            if (old != null && !_cachedViews.Contains(old)) old.Dispose();

            var view = page.Create();
            view.Dock = DockStyle.Fill;
            pnlContent.Controls.Add(view);
            if (view is Form f) f.Show(); // Form nhúng phải gọi Show()

            _current = page;
            lblTitle.Text = page.Text;
            HighlightNav(page);
        }

        // ------------------------------------------------- Huy hiệu cảnh báo tồn kho
        private void OnStockChanged() => _ = RefreshAlertBadgeAsync();

        private async Task RefreshAlertBadgeAsync()
        {
            if (_sp is null || _alertPage is null) return;
            try
            {
                using var scope = _sp.CreateScope();
                var alerts = await scope.ServiceProvider.GetRequiredService<IStockAlertService>().GetAlertsAsync();
                if (IsDisposed) return;

                var btn = _navButtons[_alertPage];
                btn.Text = alerts.Count > 0 ? $"{AlertPageText} ({alerts.Count})" : AlertPageText;
                btn.ForeColor = alerts.Count > 0 ? AppTheme.Warning : Color.White;
            }
            catch
            {
                // Huy hiệu chỉ là phần phụ: lỗi kết nối CSDL không được làm hỏng màn hình chính
            }
        }

        private void HighlightNav(Page active)
        {
            // Tự động mở nhóm chứa trang này nếu đang đóng
            if (_groupPanels.TryGetValue(active.Group, out var grp) && !grp.Panel.Visible)
            {
                grp.Panel.Visible = true;
                grp.Header.Text = $"{GetGroupIcon(active.Group)}   ▼";
            }

            foreach (var (page, btn) in _navButtons)
            {
                bool isCurrent = page == active;
                btn.BackColor = isCurrent ? Primary : SidebarBg;
                btn.ForeColor = isCurrent ? Color.White : AppTheme.SidebarText;
                btn.Font = isCurrent ? NavActiveFont : NavFont;
            }
        }

        // Biến một Form có sẵn thành "trang" nhúng được vào panel
        private static Control AsChild(Form form)
        {
            form.TopLevel = false;
            form.FormBorderStyle = FormBorderStyle.None;
            return form;
        }

        private Control GetOrCreatePosView()
        {
            if (_posView == null)
            {
                _posView = new POSControl();
                _cachedViews.Add(_posView);
            }
            return _posView;
        }

        private Control CreateBuildPcPage()
        {
            var frm = _sp!.GetRequiredService<BuildPcForm>();
            frm.SendToPosRequested += items =>
            {
                // Không tạo lại POSControl: giỏ hàng đang có được giữ nguyên,
                // các món từ Build PC sẽ được cộng dồn vào giỏ hiện tại.
                if (_posPage != null)
                {
                    NavigateTo(_posPage);
                    if (_posView != null)
                        _posView.AddItemsToCart(items);
                }
            };
            return AsChild(frm);
        }

        private static Control Placeholder(string name) => new Label
        {
            Text = $"{name}\n(đang phát triển)",
            TextAlign = ContentAlignment.MiddleCenter,
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextMuted
        };

        // ------------------------------------------------- Sự kiện
        private void mnuLogout_Click(object? sender, EventArgs e) => Logout();
        private void mnuExit_Click(object? sender, EventArgs e) => Application.Exit();
        private void btnLogout_Click(object? sender, EventArgs e)
        {
            var ask = MessageBox.Show("Bạn có chắc muốn đăng xuất?", "Đăng xuất",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ask != DialogResult.Yes) return;

            AppSession.SignOut();
            LoggedOut = true;   // Program.cs thấy cờ này thì quay lại màn đăng nhập
            Close();
        }

        private void Logout()
        {
            var ask = MessageBox.Show("Bạn có chắc muốn đăng xuất?", "Đăng xuất",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ask != DialogResult.Yes) return;

            // Giống nút Đăng xuất: xóa phiên và quay lại màn đăng nhập thay vì thoát hẳn ứng dụng
            AppSession.SignOut();
            LoggedOut = true;
            Close();
        }
    }
}
