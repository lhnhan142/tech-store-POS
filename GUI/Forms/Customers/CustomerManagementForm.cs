using BLL.DTOs.Customer;
using BLL.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GUI.Forms.Customers
{
    /// <summary>
    /// Màn hình Quản lý khách hàng và Tích điểm thưởng.
    /// Thiết kế UI/UX chuyên nghiệp, chuẩn phong cách hệ thống POS hiện đại.
    /// Đảm bảo tỷ lệ chuẩn, không lệch chữ, không bị cắt xén nội dung.
    /// </summary>
    [DesignerCategory("Code")]
    public partial class CustomerManagementForm : Form
    {
        private static readonly CultureInfo Vi = new("vi-VN");
        private static readonly Color Primary = Color.FromArgb(0, 112, 243);
        private static readonly Color PrimaryHover = Color.FromArgb(0, 89, 194);
        private static readonly Color PrimaryLight = Color.FromArgb(240, 249, 255);
        private static readonly Color SurfaceBg = Color.White;
        private static readonly Color FormBg = Color.FromArgb(245, 247, 250);
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color SuccessGreen = Color.FromArgb(16, 185, 129);
        private static readonly Color DangerRed = Color.FromArgb(220, 38, 38);

        private readonly ICustomerService _customerService;
        private List<CustomerDto> _customers = new();
        private CustomerDto? _selectedCustomer;

        // KPI Stat Labels
        private Label lblTotalCustomersVal = null!;
        private Label lblVipCustomersVal = null!;
        private Label lblTotalPointsVal = null!;

        // Toolbar
        private TextBox txtSearch = null!;
        private Button btnClearSearch = null!;
        private ComboBox cboTierFilter = null!;
        private Button btnAddCustomer = null!;
        private Button btnRefresh = null!;

        // Main Grid
        private DataGridView dgvCustomers = null!;
        private Label lblCountInfo = null!;

        // Right Detail Card
        private Panel pnlRightDetail = null!;
        private Label lblAvatarCircle = null!;
        private Label lblDetailName = null!;
        private Label lblDetailPhone = null!;
        private Label lblDetailTierBadge = null!;
        private Label lblDetailPointsVal = null!;
        private Label lblDetailSpentVal = null!;
        private Button btnEdit = null!;
        private Button btnDelete = null!;
        private DataGridView dgvHistory = null!;
        private Label lblHistoryEmpty = null!;

        public CustomerManagementForm(ICustomerService customerService)
        {
            _customerService = customerService;

            InitializeCustomComponent();
            LoadDataAsync();
        }

        private static string Money(decimal amount) => amount.ToString("N0", Vi) + "đ";

        private void InitializeCustomComponent()
        {
            Text = "Quản lý khách hàng & Tích điểm - Tech Store POS";
            Size = new Size(1220, 760);
            MinimumSize = new Size(1000, 650);
            BackColor = FormBg;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

            // 1. Header
            var pnlHeader = BuildHeader();

            // 2. Stat Cards (KPIs)
            var pnlStatCards = BuildStatCards();

            // 3. Toolbar
            var pnlToolbar = BuildToolbar();

            // 4. Split Content (Left Grid + Right Profile)
            var pnlMainContent = BuildMainContent();

            var pnlTopContainer = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            pnlTopContainer.Controls.Add(pnlToolbar);
            pnlTopContainer.Controls.Add(pnlStatCards);
            pnlTopContainer.Controls.Add(pnlHeader);

            Controls.Add(pnlMainContent);
            Controls.Add(pnlTopContainer);
        }

        private Panel BuildHeader()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 78,
                Padding = new Padding(24, 12, 24, 12),
                BackColor = Color.FromArgb(14, 85, 158)
            };
            pnl.Paint += (s, e) =>
            {
                using var brush = new LinearGradientBrush(
                    pnl.ClientRectangle,
                    Color.FromArgb(14, 85, 158),
                    Primary,
                    LinearGradientMode.Horizontal);
                e.Graphics.FillRectangle(brush, pnl.ClientRectangle);
            };

            var lblTitle = new Label
            {
                Text = "👥 QUẢN LÝ KHÁCH HÀNG & TÍCH ĐIỂM THƯỞNG",
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(24, 12),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            var lblSubtitle = new Label
            {
                Text = "Hệ thống quản lý hồ sơ khách hàng, phân hạng thành viên và tra cứu lịch sử mua sắm",
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = Color.FromArgb(224, 242, 254),
                AutoSize = true,
                Location = new Point(26, 42),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            pnl.Controls.Add(lblTitle);
            pnl.Controls.Add(lblSubtitle);
            return pnl;
        }

        private Panel BuildStatCards()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 94,
                Padding = new Padding(24, 12, 24, 6),
                BackColor = FormBg
            };

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));

            // Card 1: Tổng khách hàng
            var (card1, val1) = CreateKpiCard("👥 TỔNG KHÁCH HÀNG", "0 khách", Color.FromArgb(2, 132, 199));
            lblTotalCustomersVal = val1;

            // Card 2: Khách VIP
            var (card2, val2) = CreateKpiCard("⭐ KHÁCH HÀNG VIP (VÀNG & KIM CƯƠNG)", "0 khách", Color.FromArgb(217, 119, 6));
            lblVipCustomersVal = val2;

            // Card 3: Tổng điểm tích lũy
            var (card3, val3) = CreateKpiCard("🎁 TỔNG ĐIỂM THƯỞNG HỆ THỐNG", "0 điểm", Color.FromArgb(5, 150, 105));
            lblTotalPointsVal = val3;

            table.Controls.Add(card1, 0, 0);
            table.Controls.Add(card2, 1, 0);
            table.Controls.Add(card3, 2, 0);

            pnl.Controls.Add(table);
            return pnl;
        }

        private static (Panel Card, Label ValueLabel) CreateKpiCard(string title, string initialVal, Color accent)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceBg,
                Margin = new Padding(4, 0, 4, 0),
                Padding = new Padding(16, 10, 16, 10)
            };
            card.Paint += (s, e) =>
            {
                using var pBorder = new Pen(BorderColor, 1);
                e.Graphics.DrawRectangle(pBorder, 0, 0, card.Width - 1, card.Height - 1);
                using var brush = new SolidBrush(accent);
                e.Graphics.FillRectangle(brush, 0, 0, 4, card.Height);
            };

            var lblT = new Label
            {
                Text = title,
                Font = new Font("Segoe UI Semibold", 8F),
                ForeColor = TextMuted,
                Dock = DockStyle.Top,
                Height = 20,
                UseMnemonic = false
            };

            var lblV = new Label
            {
                Text = initialVal,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = TextDark,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            card.Controls.Add(lblV);
            card.Controls.Add(lblT);
            return (card, lblV);
        }

        private Panel BuildToolbar()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 58,
                Padding = new Padding(24, 8, 24, 8),
                BackColor = FormBg
            };

            // Ô tìm kiếm
            var pnlSearch = new Panel
            {
                Dock = DockStyle.Left,
                Width = 300,
                BackColor = SurfaceBg,
                Padding = new Padding(12, 6, 8, 6)
            };
            pnlSearch.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1.2f);
                e.Graphics.DrawRectangle(p, 0, 0, pnlSearch.Width - 1, pnlSearch.Height - 1);
            };

            btnClearSearch = new Button
            {
                Text = "✕",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = TextMuted,
                BackColor = Color.Transparent,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 26,
                Visible = false
            };
            btnClearSearch.FlatAppearance.BorderSize = 0;
            btnClearSearch.Click += (s, e) =>
            {
                txtSearch.Text = "";
                txtSearch.Focus();
            };

            txtSearch = new TextBox
            {
                Font = new Font("Segoe UI", 10.5F),
                BorderStyle = BorderStyle.None,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                PlaceholderText = "🔎 Tìm kiếm theo tên hoặc số điện thoại..."
            };
            txtSearch.TextChanged += (s, e) =>
            {
                btnClearSearch.Visible = !string.IsNullOrEmpty(txtSearch.Text);
                FilterList();
            };

            pnlSearch.Controls.Add(txtSearch);
            pnlSearch.Controls.Add(btnClearSearch);

            // Bộ lọc Hạng thành viên
            var lblFilter = new Label
            {
                Text = "Hạng:",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(12, 10, 6, 0)
            };

            cboTierFilter = new ComboBox
            {
                Dock = DockStyle.Left,
                Width = 145,
                Font = new Font("Segoe UI", 9.5F),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 4, 0, 4)
            };
            cboTierFilter.Items.AddRange(new object[]
            {
                "Tất cả hạng",
                "Đồng (< 100)",
                "Bạc (100 - 499)",
                "Vàng (500 - 999)",
                "Kim Cương (≥ 1000)"
            });
            cboTierFilter.SelectedIndex = 0;
            cboTierFilter.SelectedIndexChanged += (s, e) => FilterList();

            // Nút Thêm mới và Làm mới
            btnAddCustomer = new Button
            {
                Text = "➕ Thêm khách hàng",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = Color.White,
                BackColor = Primary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 160,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnAddCustomer.FlatAppearance.BorderSize = 0;
            btnAddCustomer.Click += async (s, e) => await OpenCreateDialogAsync();

            btnRefresh = new Button
            {
                Text = "🔄 Làm mới",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 110,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnRefresh.FlatAppearance.BorderColor = BorderColor;
            btnRefresh.Click += (s, e) => LoadDataAsync();

            pnl.Controls.Add(btnRefresh);
            pnl.Controls.Add(btnAddCustomer);
            pnl.Controls.Add(cboTierFilter);
            pnl.Controls.Add(lblFilter);
            pnl.Controls.Add(pnlSearch);

            return pnl;
        }

        private Panel BuildMainContent()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 0, 24, 16),
                BackColor = FormBg
            };

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F)); // Bảng danh sách
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F)); // Hồ sơ chi tiết

            // 1. Bên Trái: Danh sách DataGridView
            var pnlLeft = BuildGridPanel();

            // 2. Bên Phải: Hồ sơ chi tiết
            pnlRightDetail = BuildDetailPanel();

            table.Controls.Add(pnlLeft, 0, 0);
            table.Controls.Add(pnlRightDetail, 1, 0);

            pnl.Controls.Add(table);
            return pnl;
        }

        private Panel BuildGridPanel()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceBg,
                Margin = new Padding(0, 0, 10, 0),
                Padding = new Padding(12, 10, 12, 10)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            dgvCustomers = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = SurfaceBg,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                RowTemplate = { Height = 40 },
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 38
            };

            dgvCustomers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(243, 245, 249);
            dgvCustomers.ColumnHeadersDefaultCellStyle.ForeColor = TextDark;
            dgvCustomers.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5F);
            dgvCustomers.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgvCustomers.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False; // Ngăn rớt dòng
            dgvCustomers.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 0, 0);

            dgvCustomers.DefaultCellStyle.ForeColor = TextDark;
            dgvCustomers.DefaultCellStyle.SelectionBackColor = PrimaryLight;
            dgvCustomers.DefaultCellStyle.SelectionForeColor = Primary;
            dgvCustomers.DefaultCellStyle.Font = new Font("Segoe UI", 9.5F);
            dgvCustomers.DefaultCellStyle.Padding = new Padding(8, 0, 0, 0);

            dgvCustomers.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn { Name = "ColId", HeaderText = "#", Width = 45, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } },
                new DataGridViewTextBoxColumn { Name = "ColName", HeaderText = "Tên khách hàng", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 160 },
                new DataGridViewTextBoxColumn { Name = "ColPhone", HeaderText = "Số điện thoại", Width = 120 },
                new DataGridViewTextBoxColumn { Name = "ColTier", HeaderText = "Hạng", Width = 100 },
                new DataGridViewTextBoxColumn { Name = "ColPoints", HeaderText = "Điểm thưởng", Width = 105, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                new DataGridViewTextBoxColumn { Name = "ColSpent", HeaderText = "Tổng chi tiêu", Width = 135, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } }
            });

            dgvCustomers.SelectionChanged += async (s, e) => await OnCustomerSelectionChangedAsync();

            lblCountInfo = new Label
            {
                Text = "Đang tải...",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = TextMuted,
                Dock = DockStyle.Bottom,
                Height = 22,
                TextAlign = ContentAlignment.MiddleLeft
            };

            pnl.Controls.Add(dgvCustomers);
            pnl.Controls.Add(lblCountInfo);
            return pnl;
        }

        private Panel BuildDetailPanel()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceBg,
                Margin = new Padding(4, 0, 0, 0),
                Padding = new Padding(18, 16, 18, 14)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            // Avatar tròn
            lblAvatarCircle = new Label
            {
                Size = new Size(52, 52),
                Location = new Point(18, 14),
                BackColor = PrimaryLight,
                ForeColor = Primary,
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "👤"
            };
            lblAvatarCircle.Paint += (s, e) =>
            {
                using var path = new GraphicsPath();
                path.AddEllipse(0, 0, lblAvatarCircle.Width - 1, lblAvatarCircle.Height - 1);
                lblAvatarCircle.Region = new Region(path);
            };

            lblDetailName = new Label
            {
                Text = "Chưa chọn khách hàng",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = TextDark,
                Location = new Point(78, 14),
                Size = new Size(pnl.Width - 92, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true
            };

            lblDetailPhone = new Label
            {
                Text = "-",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = TextMuted,
                Location = new Point(78, 40),
                Size = new Size(110, 20)
            };

            lblDetailTierBadge = new Label
            {
                Text = "Đồng",
                Font = new Font("Segoe UI Semibold", 8.5F),
                ForeColor = Color.FromArgb(180, 83, 9),
                BackColor = Color.FromArgb(254, 243, 199),
                Location = new Point(195, 38),
                Size = new Size(95, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false // Ẩn mặc định khi chưa chọn khách
            };

            // Thẻ điểm thưởng & chi tiêu
            var pnlMetrics = new Panel
            {
                Location = new Point(18, 76),
                Size = new Size(pnl.Width - 36, 76),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = PrimaryLight
            };
            pnlMetrics.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(186, 230, 253), 1.2f);
                e.Graphics.DrawRectangle(p, 0, 0, pnlMetrics.Width - 1, pnlMetrics.Height - 1);
            };

            var tblMetrics = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            tblMetrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tblMetrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            var pnlM1 = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 10, 8) };
            var lblM1T = new Label { Text = "⭐ Điểm tích lũy", Font = new Font("Segoe UI", 8.5F), ForeColor = TextMuted, Dock = DockStyle.Top, Height = 20 };
            lblDetailPointsVal = new Label { Text = "0 điểm", Font = new Font("Segoe UI", 14F, FontStyle.Bold), ForeColor = Color.FromArgb(2, 132, 199), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            pnlM1.Controls.Add(lblDetailPointsVal);
            pnlM1.Controls.Add(lblM1T);

            var pnlM2 = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 10, 8) };
            var lblM2T = new Label { Text = "💰 Tổng chi tiêu", Font = new Font("Segoe UI", 8.5F), ForeColor = TextMuted, Dock = DockStyle.Top, Height = 20 };
            lblDetailSpentVal = new Label { Text = "0đ", Font = new Font("Segoe UI", 13F, FontStyle.Bold), ForeColor = SuccessGreen, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            pnlM2.Controls.Add(lblDetailSpentVal);
            pnlM2.Controls.Add(lblM2T);

            tblMetrics.Controls.Add(pnlM1, 0, 0);
            tblMetrics.Controls.Add(pnlM2, 1, 0);
            pnlMetrics.Controls.Add(tblMetrics);

            // Nút Thao tác (Chỉnh sửa / Xóa)
            var pnlActionBtns = new Panel
            {
                Location = new Point(18, 162),
                Size = new Size(pnl.Width - 36, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            btnEdit = new Button
            {
                Text = "✏️ Chỉnh sửa",
                Font = new Font("Segoe UI Semibold", 9F),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Left,
                Width = 130
            };
            btnEdit.FlatAppearance.BorderColor = BorderColor;
            btnEdit.Click += async (s, e) => await OpenEditDialogAsync();

            btnDelete = new Button
            {
                Text = "🗑️ Xóa khách",
                Font = new Font("Segoe UI Semibold", 9F),
                ForeColor = DangerRed,
                BackColor = Color.FromArgb(254, 242, 242),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 115
            };
            btnDelete.FlatAppearance.BorderColor = Color.FromArgb(254, 202, 202);
            btnDelete.Click += async (s, e) => await DeleteSelectedCustomerAsync();

            pnlActionBtns.Controls.Add(btnDelete);
            pnlActionBtns.Controls.Add(btnEdit);

            // Phần Lịch sử mua hàng
            var lblHistoryTitle = new Label
            {
                Text = "📋 LỊCH SỬ MUA HÀNG GẦN NHẤT",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = TextDark,
                Location = new Point(18, 208),
                Size = new Size(260, 22)
            };

            var pnlHistoryContainer = new Panel
            {
                Location = new Point(18, 234),
                Size = new Size(pnl.Width - 36, pnl.Height - 248),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = SurfaceBg
            };
            pnlHistoryContainer.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawRectangle(p, 0, 0, pnlHistoryContainer.Width - 1, pnlHistoryContainer.Height - 1);
            };

            dgvHistory = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = SurfaceBg,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                RowTemplate = { Height = 36 },
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 34
            };
            dgvHistory.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvHistory.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
            dgvHistory.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 8.5F);

            dgvHistory.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn { Name = "ColHNo", HeaderText = "Mã HĐ", Width = 95 },
                new DataGridViewTextBoxColumn { Name = "ColHDate", HeaderText = "Ngày mua", Width = 90 },
                new DataGridViewTextBoxColumn { Name = "ColHTotal", HeaderText = "Tổng tiền", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                new DataGridViewTextBoxColumn { Name = "ColHPoints", HeaderText = "Điểm", Width = 65, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } }
            });

            lblHistoryEmpty = new Label
            {
                Text = "Khách hàng chưa có lịch sử đơn hàng.",
                Font = new Font("Segoe UI", 9F, FontStyle.Italic),
                ForeColor = TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };

            pnlHistoryContainer.Controls.Add(lblHistoryEmpty);
            pnlHistoryContainer.Controls.Add(dgvHistory);

            pnl.Controls.Add(pnlHistoryContainer);
            pnl.Controls.Add(lblHistoryTitle);
            pnl.Controls.Add(pnlActionBtns);
            pnl.Controls.Add(pnlMetrics);
            pnl.Controls.Add(lblDetailTierBadge);
            pnl.Controls.Add(lblDetailPhone);
            pnl.Controls.Add(lblDetailName);
            pnl.Controls.Add(lblAvatarCircle);

            return pnl;
        }

        private async void LoadDataAsync()
        {
            try
            {
                var list = await _customerService.GetAllCustomersAsync();
                _customers = list.Where(c => c.Phone != "0000000000").ToList();

                var (total, vip, points) = await _customerService.GetStatsAsync();
                lblTotalCustomersVal.Text = $"{total} khách";
                lblVipCustomersVal.Text = $"{vip} khách";
                lblTotalPointsVal.Text = $"{points:N0} điểm";

                FilterList();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi tải dữ liệu khách hàng: " + ex.Message,
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void FilterList()
        {
            string kw = txtSearch.Text.Trim().ToLower();
            int tierIdx = cboTierFilter.SelectedIndex;

            var filtered = _customers.Where(c =>
            {
                bool matchKw = string.IsNullOrWhiteSpace(kw) ||
                               c.Name.ToLower().Contains(kw) ||
                               c.Phone.Contains(kw);

                bool matchTier = tierIdx switch
                {
                    1 => c.RewardPoints < 100,
                    2 => c.RewardPoints >= 100 && c.RewardPoints < 500,
                    3 => c.RewardPoints >= 500 && c.RewardPoints < 1000,
                    4 => c.RewardPoints >= 1000,
                    _ => true
                };

                return matchKw && matchTier;
            }).ToList();

            dgvCustomers.Rows.Clear();
            foreach (var c in filtered)
            {
                int rowIdx = dgvCustomers.Rows.Add(
                    c.Id,
                    c.Name,
                    c.Phone,
                    c.TierName,
                    $"{c.RewardPoints:N0} đ",
                    Money(c.TotalSpent)
                );
                dgvCustomers.Rows[rowIdx].Tag = c;
            }

            lblCountInfo.Text = $"Hiển thị {filtered.Count} / {_customers.Count} khách hàng";

            if (dgvCustomers.Rows.Count > 0)
            {
                dgvCustomers.Rows[0].Selected = true;
            }
            else
            {
                ClearDetailPanel();
            }
        }

        private async Task OnCustomerSelectionChangedAsync()
        {
            if (dgvCustomers.SelectedRows.Count == 0 ||
                dgvCustomers.SelectedRows[0].Tag is not CustomerDto customer)
            {
                ClearDetailPanel();
                return;
            }

            _selectedCustomer = customer;

            // Cập nhật hồ sơ bên phải
            string initialChar = !string.IsNullOrWhiteSpace(customer.Name) ? customer.Name.Trim()[0].ToString().ToUpper() : "👤";
            lblAvatarCircle.Text = initialChar;
            lblDetailName.Text = customer.Name;
            lblDetailPhone.Text = customer.Phone;
            lblDetailTierBadge.Visible = true;
            lblDetailTierBadge.Text = customer.TierName;
            lblDetailTierBadge.ForeColor = customer.TierColor;
            lblDetailPointsVal.Text = $"{customer.RewardPoints:N0} điểm";
            lblDetailSpentVal.Text = Money(customer.TotalSpent);

            // Tải lịch sử mua hàng
            try
            {
                var history = await _customerService.GetPurchaseHistoryAsync(customer.Id);
                var historyList = history.ToList();

                dgvHistory.Rows.Clear();
                if (historyList.Count == 0)
                {
                    lblHistoryEmpty.Visible = true;
                    dgvHistory.Visible = false;
                }
                else
                {
                    lblHistoryEmpty.Visible = false;
                    dgvHistory.Visible = true;
                    foreach (var h in historyList)
                    {
                        dgvHistory.Rows.Add(
                            h.InvoiceNo,
                            h.CreatedAt.ToString("dd/MM/yyyy"),
                            Money(h.TotalAmount),
                            $"+{h.PointsEarned}đ"
                        );
                    }
                }
            }
            catch
            {
                lblHistoryEmpty.Visible = true;
                dgvHistory.Visible = false;
            }
        }

        private void ClearDetailPanel()
        {
            _selectedCustomer = null;
            lblAvatarCircle.Text = "👤";
            lblDetailName.Text = "Chưa chọn khách hàng";
            lblDetailPhone.Text = "-";
            lblDetailTierBadge.Visible = false;
            lblDetailPointsVal.Text = "0 điểm";
            lblDetailSpentVal.Text = "0đ";
            dgvHistory.Rows.Clear();
            lblHistoryEmpty.Visible = true;
            dgvHistory.Visible = false;
        }

        private async Task OpenCreateDialogAsync()
        {
            using var dlg = new CustomerEditDialog(_customerService);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SavedCustomer != null)
            {
                LoadDataAsync();
            }
        }

        private async Task OpenEditDialogAsync()
        {
            if (_selectedCustomer == null)
            {
                MessageBox.Show("Vui lòng chọn khách hàng cần chỉnh sửa.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new CustomerEditDialog(_customerService, _selectedCustomer);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SavedCustomer != null)
            {
                LoadDataAsync();
            }
        }

        private async Task DeleteSelectedCustomerAsync()
        {
            if (_selectedCustomer == null) return;

            var confirm = MessageBox.Show(
                $"Bạn có chắc chắn muốn xóa khách hàng '{_selectedCustomer.Name}' (SĐT: {_selectedCustomer.Phone})?\nThao tác này không thể hoàn tác.",
                "Xác nhận xóa khách hàng",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            try
            {
                bool deleted = await _customerService.DeleteCustomerAsync(_selectedCustomer.Id);
                if (deleted)
                {
                    MessageBox.Show("Đã xóa khách hàng thành công.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Không thể xóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
