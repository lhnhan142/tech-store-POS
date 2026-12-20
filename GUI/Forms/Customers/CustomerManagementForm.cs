using BLL.DTOs.Customer;
using BLL.Helpers;
using BLL.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GUI.Forms.Customers
{
    /// <summary>
    /// Màn hình Quản lý khách hàng & Tích điểm thưởng.
    /// Bố cục chuẩn POS: Header xanh dương gradient, 4 thẻ KPI thẳng hàng,
    /// bảng danh sách bên trái (70%) không thanh cuộn ngang kèm menu thao tác,
    /// và hồ sơ khách hàng bên phải (30%) với các nút hành động đồng bộ.
    /// </summary>
    [DesignerCategory("Code")]
    public partial class CustomerManagementForm : Form
    {
        private static readonly CultureInfo Vi = new("vi-VN");
        private static readonly Color Primary = Color.FromArgb(0, 112, 243);
        private static readonly Color PrimaryDeep = Color.FromArgb(16, 78, 175);
        private static readonly Color PrimaryBright = Color.FromArgb(29, 122, 243);
        private static readonly Color PrimarySoft = Color.FromArgb(239, 246, 255);
        private static readonly Color AltRowBg = Color.FromArgb(248, 250, 252);
        private static readonly Color MetricBoxBg = Color.FromArgb(240, 246, 255);
        private static readonly Color SurfaceBg = Color.White;
        private static readonly Color FormBg = Color.FromArgb(241, 245, 249);
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color InputBorder = Color.FromArgb(203, 213, 225);
        private static readonly Color DividerColor = Color.FromArgb(241, 245, 249);
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextSub = Color.FromArgb(71, 85, 105);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color SuccessGreen = Color.FromArgb(22, 163, 74);
        private static readonly Color SuccessGreenHover = Color.FromArgb(21, 128, 61);
        private static readonly Color DangerRed = Color.FromArgb(220, 38, 38);
        private static readonly Color DangerRedHover = Color.FromArgb(185, 28, 28);

        private readonly ICustomerService _customerService;
        private readonly ToolTip _toolTip = new();

        private List<CustomerDto> _allCustomers = new();
        private List<CustomerDto> _filteredCustomers = new();
        private CustomerDto? _selectedCustomer;
        private int _currentPage = 1;
        private int _pageSize = 10;
        private bool _suppressSelectionChanged;

        // Hovered row for inline action menu button (⋯)
        private int _hoverActionRow = -1;
        private ContextMenuStrip _rowActionMenu = null!;
        private CustomerDto? _menuTargetCustomer;

        // KPI Stat Labels
        private Label lblKpiTotalVal = null!;
        private Label lblKpiTotalDelta = null!;
        private Label lblKpiNewVal = null!;
        private Label lblKpiNewDelta = null!;
        private Label lblKpiVipVal = null!;
        private Label lblKpiPointsVal = null!;

        // Toolbar Controls
        private TextBox txtSearch = null!;
        private Button btnClearSearch = null!;
        private FlatComboBox cboTierFilter = null!;
        private FlatComboBox cboSort = null!;
        private RoundedButton btnAddCustomer = null!;

        // Left Grid & Pagination
        private DataGridView dgvCustomers = null!;
        private Label lblCountInfo = null!;
        private FlowLayoutPanel flpPagination = null!;
        private FlatComboBox cboPageSize = null!;

        // Right Profile Card
        private RoundedCardPanel pnlProfileCard = null!;
        private RoundedPillLabel lblStatusPill = null!;
        private Panel pnlAvatar = null!;
        private Label lblDetailName = null!;
        private Label lblDetailCodePhone = null!;
        private RoundedPillLabel lblDetailTierPill = null!;
        private Label lblDetailPointsVal = null!;
        private Label lblDetailSpentVal = null!;
        private Label lblInfoJoinedVal = null!;
        private Label lblInfoTierVal = null!;
        private Label lblInfoOrdersVal = null!;
        private Label lblInfoLastPurchaseVal = null!;
        private Label lblProgressTitle = null!;
        private Label lblProgressPercent = null!;
        private SmoothProgressBar pbTierProgress = null!;
        private Label lblProgressSub = null!;

        // History TabControl in Right Card
        private ModernTabControl tabHistory = null!;
        private DataGridView dgvPurchaseHistory = null!;
        private Label lblPurchaseEmpty = null!;
        private DataGridView dgvPointHistory = null!;
        private Label lblPointEmpty = null!;

        // Bottom Point Action Buttons
        private RoundedButton btnAddPoints = null!;
        private RoundedButton btnDeductPoints = null!;
        private RoundedButton btnFullHistory = null!;

        public CustomerManagementForm(ICustomerService customerService)
        {
            _customerService = customerService;

            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            InitializeCustomComponent();
            InitializeRowActionMenu();

            Load += async (_, _) =>
            {
                if (TopLevel)
                {
                    WindowState = FormWindowState.Maximized;
                }
                await LoadDataAsync();
            };
        }

        private int S(int px)
        {
            int dpi = DeviceDpi;
            if (dpi <= 96)
            {
                using var g = Graphics.FromHwnd(IntPtr.Zero);
                dpi = (int)Math.Round(g.DpiX);
            }
            return (int)Math.Round(px * dpi / 96.0);
        }

        private static string Money(decimal amount) => amount.ToString("N0", Vi) + "đ";

        private static string FormatCompactMoney(decimal amount)
        {
            if (amount >= 1_000_000m)
            {
                decimal millions = amount / 1_000_000m;
                return millions.ToString("0.#", Vi) + " triệu";
            }
            return Money(amount);
        }

        private void InitializeRowActionMenu()
        {
            _rowActionMenu = new ContextMenuStrip
            {
                Font = new Font("Segoe UI", 9.5F),
                ShowImageMargin = false,
                BackColor = Color.White
            };

            var mnuEdit = new ToolStripMenuItem("✎   Chỉnh sửa thông tin")
            {
                ForeColor = TextDark,
                Padding = new Padding(S(8), S(5), S(12), S(5))
            };
            mnuEdit.Click += async (_, _) =>
            {
                if (_menuTargetCustomer != null)
                    await OpenEditDialogAsync(_menuTargetCustomer);
            };

            var mnuDelete = new ToolStripMenuItem("🗑   Xóa khách hàng")
            {
                ForeColor = DangerRed,
                Padding = new Padding(S(8), S(5), S(12), S(5))
            };
            mnuDelete.Click += async (_, _) =>
            {
                if (_menuTargetCustomer != null)
                    await DeleteCustomerAsync(_menuTargetCustomer);
            };

            _rowActionMenu.Items.Add(mnuEdit);
            _rowActionMenu.Items.Add(new ToolStripSeparator());
            _rowActionMenu.Items.Add(mnuDelete);
        }

        private void InitializeCustomComponent()
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = "Khách hàng & Tích điểm - Tech Store POS";
            Size = new Size(S(1366), S(768));
            BackColor = FormBg;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            Padding = new Padding(S(16), S(10), S(16), S(10));

            var pnlBanner = BuildHeaderBanner();
            var pnlKpis = BuildKpiRow();
            var pnlSplit = BuildSplitMainContent();

            Controls.Add(pnlSplit);
            Controls.Add(CreateSpacer(S(8)));
            Controls.Add(pnlKpis);
            Controls.Add(CreateSpacer(S(8)));
            Controls.Add(pnlBanner);
        }

        private static Panel CreateSpacer(int height) => new()
        {
            Dock = DockStyle.Top,
            Height = height,
            BackColor = FormBg
        };

        // =========================================================================
        // 1. HEADER BANNER (~78px)
        // =========================================================================
        private Control BuildHeaderBanner()
        {
            var banner = new GradientRoundedPanel
            {
                Dock = DockStyle.Top,
                Height = S(70),
                Radius = S(14),
                ColorStart = PrimaryDeep,
                ColorEnd = PrimaryBright,
                Padding = new Padding(S(20), S(10), S(18), S(10))
            };

            banner.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                using (var circleBrush = new SolidBrush(Color.FromArgb(18, 255, 255, 255)))
                {
                    g.FillEllipse(circleBrush, banner.Width - S(245), -S(26), S(138), S(138));
                    g.FillEllipse(circleBrush, banner.Width - S(148), S(10), S(102), S(102));
                }
                DrawCartWatermark(g, banner.Width - S(215), S(15), S(48), Color.FromArgb(30, 255, 255, 255));

                int iconSize = S(38);
                int iconY = (banner.Height - iconSize) / 2;
                DrawPeopleIcon(g, new Rectangle(S(20), iconY, iconSize, iconSize), Color.White);

                int textX = S(70);
                int rightReserve = S(168);
                int textW = Math.Max(S(200), banner.Width - textX - rightReserve);

                using var fTitle = new Font("Segoe UI", 15F, FontStyle.Bold);
                using var fSub = new Font("Segoe UI", 9.5F, FontStyle.Regular);
                using var bWhite = new SolidBrush(Color.White);
                using var bSub = new SolidBrush(Color.FromArgb(219, 234, 254));
                using var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

                g.DrawString("Khách hàng & Tích điểm", fTitle, bWhite, new RectangleF(textX, S(10), textW, S(28)), fmt);
                g.DrawString("Quản lý khách hàng thân thiết, tích điểm và chăm sóc khách hàng hiệu quả", fSub, bSub, new RectangleF(textX, S(40), textW, S(20)), fmt);
            };

            var btnRefreshPill = new RoundedButton
            {
                Text = "↻  Làm mới",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = PrimaryDeep,
                FillColor = Color.White,
                HoverColor = Color.FromArgb(239, 246, 255),
                Radius = S(18),
                Size = new Size(S(128), S(38)),
                Dock = DockStyle.Right
            };
            btnRefreshPill.Click += async (_, _) => await LoadDataAsync();

            var pnlBtnHost = new Panel
            {
                Dock = DockStyle.Right,
                Width = S(132),
                BackColor = Color.Transparent,
                Padding = new Padding(0, S(8), 0, S(8))
            };
            pnlBtnHost.Controls.Add(btnRefreshPill);
            banner.Controls.Add(pnlBtnHost);

            return banner;
        }

        // =========================================================================
        // 2. KPI CARDS ROW (4 EQUAL CARDS ALIGNED TO EDGES)
        // =========================================================================
        private Control BuildKpiRow()
        {
            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = S(80),
                ColumnCount = 7,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = FormBg
            };
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(12)));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(12)));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(12)));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

            var (c1, v1, d1) = CreateKpiCard(
                "Tổng khách hàng", "Khách hàng",
                Color.FromArgb(219, 234, 254), Color.FromArgb(29, 111, 232),
                DrawPeopleIcon);
            lblKpiTotalVal = v1;
            lblKpiTotalDelta = d1;

            var (c2, v2, d2) = CreateKpiCard(
                "Khách hàng mới", "Trong tháng",
                Color.FromArgb(220, 252, 231), Color.FromArgb(22, 163, 74),
                DrawUserPlusIcon);
            lblKpiNewVal = v2;
            lblKpiNewDelta = d2;

            var (c3, v3, _) = CreateKpiCard(
                "Khách hàng VIP", "Thành viên",
                Color.FromArgb(254, 243, 199), Color.FromArgb(217, 119, 6),
                DrawCrownIcon);
            lblKpiVipVal = v3;

            var (c4, v4, _) = CreateKpiCard(
                "Tổng điểm thưởng", "Điểm đang lưu hành",
                Color.FromArgb(243, 232, 255), Color.FromArgb(147, 51, 234),
                DrawStarIcon);
            lblKpiPointsVal = v4;

            table.Controls.Add(c1, 0, 0);
            table.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg, Margin = Padding.Empty }, 1, 0);
            table.Controls.Add(c2, 2, 0);
            table.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg, Margin = Padding.Empty }, 3, 0);
            table.Controls.Add(c3, 4, 0);
            table.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg, Margin = Padding.Empty }, 5, 0);
            table.Controls.Add(c4, 6, 0);
            return table;
        }

        private (RoundedCardPanel Card, Label ValueLabel, Label DeltaLabel) CreateKpiCard(
            string title,
            string subCaption,
            Color iconBg,
            Color iconFg,
            Action<Graphics, Rectangle, Color> drawIcon)
        {
            var card = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(12),
                FillColor = SurfaceBg,
                BorderColor = BorderColor,
                Margin = Padding.Empty,
                Padding = new Padding(S(14), S(9), S(12), S(10))
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = SurfaceBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(58)));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var pnlIcon = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceBg,
                Margin = Padding.Empty
            };
            pnlIcon.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int boxSize = S(46);
                int bx = 0;
                int by = (pnlIcon.Height - boxSize) / 2;
                using var path = CreateRoundedRect(new Rectangle(bx, by, boxSize, boxSize), S(11));
                using var bgBrush = new SolidBrush(iconBg);
                g.FillPath(bgBrush, path);
                int pad = S(10);
                drawIcon(g, new Rectangle(bx + pad, by + pad, boxSize - pad * 2, boxSize - pad * 2), iconFg);
            };

            var textTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = SurfaceBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            textTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            textTable.RowStyles.Add(new RowStyle(SizeType.Percent, 28F));
            textTable.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
            textTable.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));

            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = TextSub,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Margin = Padding.Empty,
                UseMnemonic = false
            };

            var pnlValRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = SurfaceBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            var lblVal = new Label
            {
                Text = "0",
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                AutoSize = true,
                Margin = new Padding(0, 0, S(6), 0),
                UseMnemonic = false
            };

            var lblDelta = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = SuccessGreen,
                BackColor = SurfaceBg,
                AutoSize = true,
                Margin = new Padding(0, S(6), 0, 0),
                Visible = false,
                UseMnemonic = false
            };

            pnlValRow.Controls.Add(lblVal);
            pnlValRow.Controls.Add(lblDelta);

            var lblSub = new Label
            {
                Text = subCaption,
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                ForeColor = TextMuted,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Margin = Padding.Empty,
                UseMnemonic = false
            };

            textTable.Controls.Add(lblTitle, 0, 0);
            textTable.Controls.Add(pnlValRow, 0, 1);
            textTable.Controls.Add(lblSub, 0, 2);

            layout.Controls.Add(pnlIcon, 0, 0);
            layout.Controls.Add(textTable, 1, 0);
            card.Controls.Add(layout);

            return (card, lblVal, lblDelta);
        }

        // =========================================================================
        // 3. MAIN SPLIT CONTENT (70% LEFT / 16px GAP / 30% RIGHT)
        // =========================================================================
        private Control BuildSplitMainContent()
        {
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = FormBg
            };
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(16)));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            var leftCard = BuildLeftTableCard();
            pnlProfileCard = BuildRightProfileCard();

            split.Controls.Add(leftCard, 0, 0);
            split.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg, Margin = Padding.Empty }, 1, 0);
            split.Controls.Add(pnlProfileCard, 2, 0);
            return split;
        }

        private RoundedCardPanel BuildLeftTableCard()
        {
            var card = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(14),
                FillColor = SurfaceBg,
                BorderColor = BorderColor,
                Margin = Padding.Empty,
                Padding = new Padding(S(16), S(14), S(16), S(12))
            };

            // 3.1 Toolbar
            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(48),
                BackColor = SurfaceBg,
                Padding = new Padding(0, 0, 0, S(10))
            };

            btnAddCustomer = new RoundedButton
            {
                Text = "",
                FillColor = Primary,
                HoverColor = Color.FromArgb(0, 89, 194),
                Radius = S(9),
                Size = new Size(S(38), S(38)),
                Dock = DockStyle.Right
            };
            btnAddCustomer.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(Color.White, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                float cx = btnAddCustomer.Width / 2f, cy = btnAddCustomer.Height / 2f;
                float arm = S(6);
                g.DrawLine(pen, cx - arm, cy, cx + arm, cy);
                g.DrawLine(pen, cx, cy - arm, cx, cy + arm);
            };
            btnAddCustomer.Click += async (_, _) => await OpenCreateDialogAsync();
            _toolTip.SetToolTip(btnAddCustomer, "Thêm khách hàng mới");

            cboSort = new FlatComboBox
            {
                Font = new Font("Segoe UI", 9F),
                BackColor = Color.White,
                ForeColor = TextDark
            };
            cboSort.Items.AddRange(new object[]
            {
                "Sắp xếp: Điểm giảm dần",
                "Sắp xếp: Điểm tăng dần",
                "Sắp xếp: Chi tiêu giảm dần",
                "Sắp xếp: Tên A - Z",
                "Sắp xếp: Mới nhất"
            });
            cboSort.SelectedIndex = 0;
            cboSort.SelectedIndexChanged += (_, _) => { _currentPage = 1; ApplyFilterAndPaginate(); };
            var pnlSortWrap = WrapDropdown(cboSort, S(198), S(38));
            pnlSortWrap.Dock = DockStyle.Right;

            cboTierFilter = new FlatComboBox
            {
                Font = new Font("Segoe UI", 9F),
                BackColor = Color.White,
                ForeColor = TextDark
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
            cboTierFilter.SelectedIndexChanged += (_, _) => { _currentPage = 1; ApplyFilterAndPaginate(); };
            var pnlTierWrap = WrapDropdown(cboTierFilter, S(136), S(38));
            pnlTierWrap.Dock = DockStyle.Right;

            var pnlSearchWrap = new RoundedBorderPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(9),
                FillColor = Color.White,
                BorderColor = InputBorder,
                Padding = new Padding(S(34), S(8), S(8), S(8))
            };
            pnlSearchWrap.Paint += (s, e) =>
            {
                int sz = S(15);
                DrawSearchIcon(e.Graphics, new Rectangle(S(11), (pnlSearchWrap.Height - sz) / 2, sz, sz), TextMuted);
            };

            btnClearSearch = new Button
            {
                Text = "✕",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = TextMuted,
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = S(22),
                Visible = false
            };
            btnClearSearch.FlatAppearance.BorderSize = 0;
            btnClearSearch.Click += (_, _) => { txtSearch.Text = ""; txtSearch.Focus(); };

            txtSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5F),
                BackColor = Color.White,
                ForeColor = TextDark,
                PlaceholderText = "Tìm kiếm theo tên, SĐT..."
            };
            txtSearch.TextChanged += (_, _) =>
            {
                btnClearSearch.Visible = !string.IsNullOrEmpty(txtSearch.Text);
                _currentPage = 1;
                ApplyFilterAndPaginate();
            };
            pnlSearchWrap.Controls.Add(txtSearch);
            pnlSearchWrap.Controls.Add(btnClearSearch);

            pnlToolbar.Controls.Add(pnlSearchWrap);
            pnlToolbar.Controls.Add(CreateHorizontalGap(S(8)));
            pnlToolbar.Controls.Add(pnlTierWrap);
            pnlToolbar.Controls.Add(CreateHorizontalGap(S(8)));
            pnlToolbar.Controls.Add(pnlSortWrap);
            pnlToolbar.Controls.Add(CreateHorizontalGap(S(8)));
            pnlToolbar.Controls.Add(btnAddCustomer);

            // 3.2 DataGridView (fixed data widths + Fill on Tên khách hàng -> NEVER truncates codes/phones/tiers!)
            dgvCustomers = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = SurfaceBg,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.None,
                GridColor = BorderColor,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = S(48) },
                EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = S(46),
                ScrollBars = ScrollBars.Vertical
            };
            EnableDoubleBuffer(dgvCustomers);

            dgvCustomers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvCustomers.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            dgvCustomers.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            dgvCustomers.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(241, 245, 249);
            dgvCustomers.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.FromArgb(30, 41, 59);
            dgvCustomers.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgvCustomers.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            dgvCustomers.ColumnHeadersDefaultCellStyle.Padding = new Padding(S(6), 0, S(5), 0);

            dgvCustomers.DefaultCellStyle.ForeColor = TextDark;
            dgvCustomers.DefaultCellStyle.BackColor = Color.White;
            dgvCustomers.DefaultCellStyle.SelectionBackColor = PrimarySoft;
            dgvCustomers.DefaultCellStyle.SelectionForeColor = TextDark;
            dgvCustomers.DefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            dgvCustomers.DefaultCellStyle.Padding = new Padding(S(6), 0, S(5), 0);
            dgvCustomers.AlternatingRowsDefaultCellStyle.BackColor = AltRowBg;

            dgvCustomers.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn
                {
                    Name = "ColCode", HeaderText = "Mã KH",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(62)
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColName", HeaderText = "Tên khách hàng",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    MinimumWidth = S(115)
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColPhone", HeaderText = "SĐT",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(88)
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColTier", HeaderText = "Hạng",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(98)
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColPoints", HeaderText = "Điểm",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(58),
                    HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                    DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold) }
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColSpent", HeaderText = "Tổng chi tiêu",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(94),
                    HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                    DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColLastPurchase", HeaderText = "Gần nhất",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(82),
                    HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } },
                    DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, ForeColor = TextSub }
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColActions", HeaderText = "",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(38),
                    HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter, Padding = Padding.Empty } },
                    DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Padding = Padding.Empty }
                }
            });

            dgvCustomers.SizeChanged += (_, _) => AdjustCustomerGridColumns();
            dgvCustomers.HandleCreated += (_, _) => AdjustCustomerGridColumns();

            dgvCustomers.CellPainting += DgvCustomers_CellPainting;
            dgvCustomers.CellMouseMove += DgvCustomers_CellMouseMove;
            dgvCustomers.CellMouseLeave += (_, _) =>
            {
                if (_hoverActionRow != -1)
                {
                    _hoverActionRow = -1;
                    dgvCustomers.Cursor = Cursors.Default;
                    var col = dgvCustomers.Columns["ColActions"];
                    if (col != null) dgvCustomers.InvalidateColumn(col.Index);
                }
            };
            dgvCustomers.CellMouseClick += DgvCustomers_CellMouseClick;
            dgvCustomers.CellDoubleClick += async (s, e) =>
            {
                if (e.RowIndex >= 0 && dgvCustomers.Rows[e.RowIndex].Tag is CustomerDto customer)
                {
                    await OpenEditDialogAsync(customer);
                }
            };
            dgvCustomers.SelectionChanged += async (_, _) =>
            {
                if (!_suppressSelectionChanged)
                    await OnCustomerSelectionChangedAsync();
            };

            // 3.3 Pagination Footer (Pinned Bottom)
            var pnlPagination = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = S(46),
                BackColor = Color.White,
                Padding = new Padding(S(2), S(10), S(2), 0)
            };
            pnlPagination.Paint += (s, e) =>
            {
                using var p = new Pen(DividerColor, 1);
                e.Graphics.DrawLine(p, 0, 0, pnlPagination.Width, 0);
            };

            lblCountInfo = new Label
            {
                Text = "Hiển thị 0 / 0 khách hàng",
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = TextSub,
                BackColor = Color.White,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, S(6), 0, 0)
            };

            cboPageSize = new FlatComboBox
            {
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                BackColor = Color.White,
                ForeColor = TextDark
            };
            cboPageSize.Items.AddRange(new object[] { "10/trang", "20/trang", "50/trang" });
            cboPageSize.SelectedIndex = 0;
            cboPageSize.SelectedIndexChanged += (_, _) =>
            {
                _pageSize = cboPageSize.SelectedIndex switch { 1 => 20, 2 => 50, _ => 10 };
                _currentPage = 1;
                ApplyFilterAndPaginate();
            };
            var pnlPageSizeWrap = WrapDropdown(cboPageSize, S(94), S(30));
            pnlPageSizeWrap.Dock = DockStyle.Right;

            flpPagination = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(1), S(8), 0)
            };

            pnlPagination.Controls.Add(lblCountInfo);
            pnlPagination.Controls.Add(flpPagination);
            pnlPagination.Controls.Add(pnlPageSizeWrap);

            card.Controls.Add(dgvCustomers);
            card.Controls.Add(pnlPagination);
            card.Controls.Add(pnlToolbar);
            return card;
        }

        private static Panel CreateHorizontalGap(int width) => new()
        {
            Dock = DockStyle.Right,
            Width = width,
            BackColor = SurfaceBg
        };

        private RoundedBorderPanel WrapDropdown(ComboBox cb, int width, int height)
        {
            var wrap = new RoundedBorderPanel
            {
                Width = width,
                Height = height,
                Radius = S(9),
                FillColor = Color.White,
                BorderColor = InputBorder,
                Padding = new Padding(S(8), 0, S(4), 0)
            };
            cb.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            void Center() => cb.SetBounds(S(8), Math.Max(0, (wrap.Height - cb.Height) / 2), Math.Max(10, wrap.Width - S(12)), cb.Height);
            wrap.Controls.Add(cb);
            wrap.Resize += (_, _) => Center();
            wrap.HandleCreated += (_, _) => Center();
            return wrap;
        }

        // =========================================================================
        // 4. RIGHT PROFILE CARD ("Hồ sơ khách hàng", 30%)
        // =========================================================================
        private RoundedCardPanel BuildRightProfileCard()
        {
            var card = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(14),
                FillColor = SurfaceBg,
                BorderColor = BorderColor,
                Margin = Padding.Empty,
                Padding = new Padding(S(14), S(10), S(14), S(10))
            };

            // 4.1 Card Header (Pinned Top)
            var pnlCardHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(28),
                BackColor = SurfaceBg
            };
            var pnlCardHeaderIcon = new Panel
            {
                Dock = DockStyle.Left,
                Width = S(24),
                BackColor = SurfaceBg
            };
            pnlCardHeaderIcon.Paint += (s, e) =>
            {
                int sz = S(18);
                DrawUserIcon(e.Graphics, new Rectangle(0, (pnlCardHeaderIcon.Height - sz) / 2, sz, sz), Primary);
            };

            var lblHeaderTitle = new Label
            {
                Text = "Hồ sơ khách hàng",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            lblStatusPill = new RoundedPillLabel
            {
                Text = "● Đang hoạt động",
                Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
                ForeColor = SuccessGreen,
                FillColor = Color.FromArgb(220, 252, 231),
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding(S(8), S(4), S(8), S(4)),
                Visible = false
            };

            pnlCardHeader.Controls.Add(lblHeaderTitle);
            pnlCardHeader.Controls.Add(pnlCardHeaderIcon);
            pnlCardHeader.Controls.Add(lblStatusPill);

            // 4.2 Action Buttons Footer (Pinned Bottom - EQUAL S(36) HEIGHTS, NEVER CLIPPED)
            var pnlBottomActions = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = S(84),
                BackColor = SurfaceBg,
                Padding = new Padding(0, S(6), 0, 0)
            };

            var tblPointBtns = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = S(36),
                ColumnCount = 3,
                RowCount = 1,
                BackColor = SurfaceBg,
                Margin = Padding.Empty
            };
            tblPointBtns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tblPointBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tblPointBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(8)));
            tblPointBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            btnAddPoints = new RoundedButton
            {
                Text = "+  Cộng điểm",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.White,
                FillColor = SuccessGreen,
                HoverColor = SuccessGreenHover,
                Radius = S(9),
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };
            btnAddPoints.Click += async (_, _) => await OpenPointAdjustmentDialogAsync(true);

            btnDeductPoints = new RoundedButton
            {
                Text = "−  Trừ điểm",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.White,
                FillColor = DangerRed,
                HoverColor = DangerRedHover,
                Radius = S(9),
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };
            btnDeductPoints.Click += async (_, _) => await OpenPointAdjustmentDialogAsync(false);

            tblPointBtns.Controls.Add(btnAddPoints, 0, 0);
            tblPointBtns.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = SurfaceBg, Margin = Padding.Empty }, 1, 0);
            tblPointBtns.Controls.Add(btnDeductPoints, 2, 0);

            btnFullHistory = new RoundedButton
            {
                Text = "Xem toàn bộ lịch sử",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = TextSub,
                FillColor = Color.White,
                HoverColor = Color.FromArgb(248, 250, 252),
                BorderColor = InputBorder,
                Radius = S(9),
                Dock = DockStyle.Bottom,
                Height = S(36),
                ShowHistoryIcon = true
            };
            btnFullHistory.Click += (_, _) => OpenFullHistoryDialog();

            pnlBottomActions.Controls.Add(btnFullHistory);
            pnlBottomActions.Controls.Add(tblPointBtns);

            // 4.3 Scrollable Middle Body (Vertical scroll only when height is constrained)
            var pnlMiddleBody = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceBg,
                AutoScroll = true,
                Padding = new Padding(0, S(2), 0, S(2))
            };

            // Identity Section (Larger Avatar + Prominent Name)
            var pnlIdentity = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = S(70),
                ColumnCount = 2,
                RowCount = 1,
                BackColor = SurfaceBg,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(2), 0, S(2))
            };
            pnlIdentity.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(70)));
            pnlIdentity.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pnlIdentity.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            pnlAvatar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceBg,
                Margin = Padding.Empty
            };
            pnlAvatar.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int avSize = S(60);
                int ay = (pnlAvatar.Height - avSize) / 2;
                using var bg = new SolidBrush(Color.FromArgb(219, 234, 254));
                g.FillEllipse(bg, 0, ay, avSize, avSize);
                int pad = S(12);
                DrawUserSilhouette(g, new Rectangle(pad, ay + pad, avSize - pad * 2, avSize - pad * 2), Color.FromArgb(29, 111, 232));
            };

            var idTextTbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = SurfaceBg,
                Margin = Padding.Empty,
                Padding = new Padding(S(4), S(2), 0, S(2))
            };
            idTextTbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            idTextTbl.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));
            idTextTbl.RowStyles.Add(new RowStyle(SizeType.Percent, 28F));
            idTextTbl.RowStyles.Add(new RowStyle(SizeType.Percent, 32F));

            lblDetailName = new Label
            {
                Text = "Chưa chọn khách hàng",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.BottomLeft,
                AutoEllipsis = true,
                Margin = Padding.Empty,
                UseMnemonic = false
            };

            lblDetailCodePhone = new Label
            {
                Text = "Nhấp chọn khách hàng từ bảng bên trái",
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = TextMuted,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Margin = Padding.Empty,
                UseMnemonic = false
            };

            var pnlTierHolder = new Panel { Dock = DockStyle.Fill, BackColor = SurfaceBg, Margin = Padding.Empty };
            lblDetailTierPill = new RoundedPillLabel
            {
                Text = "Thành viên Vàng",
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(180, 83, 9),
                FillColor = Color.FromArgb(254, 243, 199),
                Location = new Point(0, S(2)),
                AutoSize = true,
                Padding = new Padding(S(10), S(3), S(10), S(3)),
                Visible = false
            };
            pnlTierHolder.Controls.Add(lblDetailTierPill);

            idTextTbl.Controls.Add(lblDetailName, 0, 0);
            idTextTbl.Controls.Add(lblDetailCodePhone, 0, 1);
            idTextTbl.Controls.Add(pnlTierHolder, 0, 2);

            pnlIdentity.Controls.Add(pnlAvatar, 0, 0);
            pnlIdentity.Controls.Add(idTextTbl, 1, 0);

            // Two EQUAL Metric Mini-Cards (50% | S(10) gap | 50%)
            var tblMetrics = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = S(68),
                ColumnCount = 3,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(3), 0, S(3)),
                BackColor = SurfaceBg
            };
            tblMetrics.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tblMetrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tblMetrics.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(10)));
            tblMetrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            var (mCard1, mVal1) = CreateProfileMetricBox("Điểm hiện có", "Điểm thưởng", DrawMiniStarIcon);
            lblDetailPointsVal = mVal1;

            var (mCard2, mVal2) = CreateProfileMetricBox("Tổng chi tiêu", "Từ trước đến nay", DrawMiniWalletIcon);
            lblDetailSpentVal = mVal2;

            tblMetrics.Controls.Add(mCard1, 0, 0);
            tblMetrics.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = SurfaceBg, Margin = Padding.Empty }, 1, 0);
            tblMetrics.Controls.Add(mCard2, 2, 0);

            // Member Info Rows (Generous balanced spacing)
            var pnlInfo = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(98),
                BackColor = SurfaceBg,
                Padding = new Padding(0, S(3), 0, S(2))
            };

            var pnlInfoHeader = new Panel { Dock = DockStyle.Top, Height = S(20), BackColor = SurfaceBg };
            var pnlInfoIcon = new Panel { Dock = DockStyle.Left, Width = S(18), BackColor = SurfaceBg };
            pnlInfoIcon.Paint += (s, e) =>
            {
                int sz = S(13);
                DrawInfoCircleIcon(e.Graphics, new Rectangle(0, (pnlInfoIcon.Height - sz) / 2, sz, sz), Primary);
            };
            var lblInfoHeader = new Label
            {
                Text = "Thông tin thành viên",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            pnlInfoHeader.Controls.Add(lblInfoHeader);
            pnlInfoHeader.Controls.Add(pnlInfoIcon);

            var tblInfoRows = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                BackColor = SurfaceBg,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(4), 0, 0)
            };
            tblInfoRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
            tblInfoRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            for (int r = 0; r < 4; r++)
                tblInfoRows.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));

            lblInfoJoinedVal = AddInfoRow(tblInfoRows, 0, "Ngày tham gia:", "—", DrawMiniCalendarIcon);
            lblInfoTierVal = AddInfoRow(tblInfoRows, 1, "Hạng thành viên:", "—", DrawMiniCrownIcon);
            lblInfoOrdersVal = AddInfoRow(tblInfoRows, 2, "Số đơn hàng:", "0", DrawMiniReceiptIcon);
            lblInfoLastPurchaseVal = AddInfoRow(tblInfoRows, 3, "Lần mua gần nhất:", "—", DrawMiniClockIcon);

            pnlInfo.Controls.Add(tblInfoRows);
            pnlInfo.Controls.Add(pnlInfoHeader);

            // Tier Progress Bar + Next Tier + Missing Amount
            var pnlProgress = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(46),
                BackColor = SurfaceBg,
                Padding = new Padding(0, S(2), 0, S(2))
            };

            var pnlProgressLabels = new Panel { Dock = DockStyle.Top, Height = S(18), BackColor = SurfaceBg };
            lblProgressTitle = new Label
            {
                Text = "Tiến trình lên hạng",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = TextSub,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            lblProgressPercent = new Label
            {
                Text = "0%",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = PrimaryDeep,
                BackColor = SurfaceBg,
                Dock = DockStyle.Right,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };
            pnlProgressLabels.Controls.Add(lblProgressTitle);
            pnlProgressLabels.Controls.Add(lblProgressPercent);

            pbTierProgress = new SmoothProgressBar
            {
                Dock = DockStyle.Top,
                Height = S(10),
                Percent = 0
            };

            lblProgressSub = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                ForeColor = TextMuted,
                BackColor = SurfaceBg,
                Dock = DockStyle.Bottom,
                Height = S(16),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            pnlProgress.Controls.Add(lblProgressSub);
            pnlProgress.Controls.Add(pbTierProgress);
            pnlProgress.Controls.Add(pnlProgressLabels);

            // 4.4 History TabControl (Lịch sử mua hàng | Lịch sử điểm)
            var pnlHistorySection = new Panel
            {
                Dock = DockStyle.Fill,
                MinimumSize = new Size(0, S(96)),
                BackColor = SurfaceBg,
                Padding = new Padding(0, S(2), 0, S(2))
            };

            tabHistory = new ModernTabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            tabHistory.ItemSize = new Size(S(140), S(32));

            var tpPurchase = new TabPage("Lịch sử mua hàng") { BackColor = Color.White, Padding = new Padding(0, S(4), 0, 0) };
            var tpPoints = new TabPage("Lịch sử điểm") { BackColor = Color.White, Padding = new Padding(0, S(4), 0, 0) };

            (dgvPurchaseHistory, lblPurchaseEmpty) = CreateProfileHistoryGrid("Khách hàng chưa có lịch sử mua hàng.");
            (dgvPointHistory, lblPointEmpty) = CreateProfileHistoryGrid("Chưa có biến động điểm thưởng.");

            tpPurchase.Controls.Add(lblPurchaseEmpty);
            tpPurchase.Controls.Add(dgvPurchaseHistory);

            tpPoints.Controls.Add(lblPointEmpty);
            tpPoints.Controls.Add(dgvPointHistory);

            tabHistory.TabPages.Add(tpPurchase);
            tabHistory.TabPages.Add(tpPoints);

            pnlHistorySection.Controls.Add(tabHistory);
            pnlHistorySection.Resize += (_, _) => tabHistory.UpdateTabWidth();

            pnlMiddleBody.Controls.Add(pnlHistorySection);
            pnlMiddleBody.Controls.Add(pnlProgress);
            pnlMiddleBody.Controls.Add(pnlInfo);
            pnlMiddleBody.Controls.Add(tblMetrics);
            pnlMiddleBody.Controls.Add(pnlIdentity);

            card.Controls.Add(pnlMiddleBody);
            card.Controls.Add(pnlBottomActions);
            card.Controls.Add(pnlCardHeader);

            return card;
        }

        private (DataGridView Grid, Label EmptyLabel) CreateProfileHistoryGrid(string emptyText)
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = DividerColor,
                RowHeadersVisible = false,
                ColumnHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                RowTemplate = { Height = S(30) },
                ScrollBars = ScrollBars.Vertical
            };
            EnableDoubleBuffer(grid);
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 8.5F);
            grid.DefaultCellStyle.ForeColor = TextDark;
            grid.DefaultCellStyle.SelectionBackColor = PrimarySoft;
            grid.DefaultCellStyle.SelectionForeColor = TextDark;

            grid.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn { Name = "ColHTitle", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
                new DataGridViewTextBoxColumn { Name = "ColHDate", Width = S(78), DefaultCellStyle = { ForeColor = TextMuted, Alignment = DataGridViewContentAlignment.MiddleCenter } },
                new DataGridViewTextBoxColumn { Name = "ColHDelta", Width = S(76), DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) } }
            });
            grid.CellFormatting += (s, e) =>
            {
                if (grid.Columns[e.ColumnIndex].Name == "ColHDelta" && e.Value is string val)
                {
                    e.CellStyle!.ForeColor = val.StartsWith("-") ? DangerRed : SuccessGreen;
                }
            };

            var lblEmpty = new Label
            {
                Text = emptyText,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
                ForeColor = TextMuted,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };

            return (grid, lblEmpty);
        }

        private (RoundedBorderPanel Box, Label ValueLabel) CreateProfileMetricBox(
            string title,
            string caption,
            Action<Graphics, Rectangle, Color> drawIcon)
        {
            var box = new RoundedBorderPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(10),
                FillColor = MetricBoxBg,
                BorderColor = Color.FromArgb(219, 234, 254),
                Margin = Padding.Empty,
                Padding = new Padding(S(8), S(5), S(6), S(5))
            };

            var inner = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = MetricBoxBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            inner.RowStyles.Add(new RowStyle(SizeType.Percent, 28F));
            inner.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
            inner.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));

            var pnlTop = new Panel { Dock = DockStyle.Fill, BackColor = MetricBoxBg, Margin = Padding.Empty };
            var pnlTopIcon = new Panel { Dock = DockStyle.Left, Width = S(16), BackColor = MetricBoxBg };
            pnlTopIcon.Paint += (s, e) =>
            {
                int sz = S(11);
                drawIcon(e.Graphics, new Rectangle(0, (pnlTopIcon.Height - sz) / 2, sz, sz), TextDark);
            };

            var lblT = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
                ForeColor = TextSub,
                BackColor = MetricBoxBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            pnlTop.Controls.Add(lblT);
            pnlTop.Controls.Add(pnlTopIcon);

            var lblVal = new Label
            {
                Text = "0",
                Font = new Font("Segoe UI", 14.5F, FontStyle.Bold),
                ForeColor = PrimaryBright,
                BackColor = MetricBoxBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Margin = Padding.Empty,
                UseMnemonic = false
            };

            var lblCap = new Label
            {
                Text = caption,
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                ForeColor = TextMuted,
                BackColor = MetricBoxBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Margin = Padding.Empty,
                UseMnemonic = false
            };

            inner.Controls.Add(pnlTop, 0, 0);
            inner.Controls.Add(lblVal, 0, 1);
            inner.Controls.Add(lblCap, 0, 2);
            box.Controls.Add(inner);

            return (box, lblVal);
        }

        private Label AddInfoRow(
            TableLayoutPanel tbl,
            int row,
            string label,
            string initialValue,
            Action<Graphics, Rectangle, Color> drawIcon)
        {
            var pnlKey = new Panel { Dock = DockStyle.Fill, BackColor = SurfaceBg, Margin = Padding.Empty };
            var pnlKeyIcon = new Panel { Dock = DockStyle.Left, Width = S(17), BackColor = SurfaceBg };
            pnlKeyIcon.Paint += (s, e) =>
            {
                int sz = S(12);
                drawIcon(e.Graphics, new Rectangle(0, (pnlKeyIcon.Height - sz) / 2, sz, sz), TextMuted);
            };
            var lblK = new Label
            {
                Text = label,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = TextMuted,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            pnlKey.Controls.Add(lblK);
            pnlKey.Controls.Add(pnlKeyIcon);

            var lblV = new Label
            {
                Text = initialValue,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                Margin = Padding.Empty,
                UseMnemonic = false
            };

            tbl.Controls.Add(pnlKey, 0, row);
            tbl.Controls.Add(lblV, 1, row);
            return lblV;
        }

        // =========================================================================
        // 5. DATA LOADING, FILTERING, SORTING & PAGINATION
        // =========================================================================
        private async Task LoadDataAsync(int? selectCustomerId = null)
        {
            try
            {
                int? targetId = selectCustomerId ?? _selectedCustomer?.Id;

                var list = await _customerService.GetAllCustomersAsync();
                _allCustomers = list.Where(c => c.Phone != LoyaltyRules.WalkInPhone).ToList();

                var stats = await _customerService.GetDetailedStatsAsync();
                lblKpiTotalVal.Text = stats.TotalCustomers.ToString("N0", Vi);
                if (stats.TotalGrowthPercent.HasValue && stats.TotalGrowthPercent.Value > 0)
                {
                    lblKpiTotalDelta.Text = $"↑ +{stats.TotalGrowthPercent.Value:0.#}%";
                    lblKpiTotalDelta.Visible = true;
                }
                else
                {
                    lblKpiTotalDelta.Visible = false;
                }

                lblKpiNewVal.Text = stats.NewCustomersThisMonth.ToString("N0", Vi);
                if (stats.NewCustomerGrowthPercent.HasValue && stats.NewCustomerGrowthPercent.Value > 0)
                {
                    lblKpiNewDelta.Text = $"↑ +{stats.NewCustomerGrowthPercent.Value:0.#}%";
                    lblKpiNewDelta.Visible = true;
                }
                else
                {
                    lblKpiNewDelta.Visible = false;
                }

                lblKpiVipVal.Text = stats.VipCount.ToString("N0", Vi);
                lblKpiPointsVal.Text = stats.TotalPoints.ToString("N0", Vi);

                ApplyFilterAndPaginate(targetId);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi tải dữ liệu khách hàng: " + ex.Message,
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyFilterAndPaginate(int? preferredCustomerId = null)
        {
            string kw = txtSearch.Text.Trim().ToLowerInvariant();
            string kwNoAccent = UiKit.RemoveDiacritics(kw);
            int tierIdx = cboTierFilter.SelectedIndex;

            IEnumerable<CustomerDto> query = _allCustomers.Where(c =>
            {
                bool matchKw = string.IsNullOrWhiteSpace(kw) ||
                               c.Name.ToLowerInvariant().Contains(kw) ||
                               UiKit.RemoveDiacritics(c.Name).Contains(kwNoAccent) ||
                               c.Phone.Contains(kw) ||
                               c.CustomerCode.ToLowerInvariant().Contains(kw);

                int silver = LoyaltyRules.Settings.SilverThreshold;
                int gold = LoyaltyRules.Settings.GoldThreshold;
                int diamond = LoyaltyRules.Settings.DiamondThreshold;
                bool matchTier = tierIdx switch
                {
                    1 => c.RewardPoints < silver,
                    2 => c.RewardPoints >= silver && c.RewardPoints < gold,
                    3 => c.RewardPoints >= gold && c.RewardPoints < diamond,
                    4 => c.RewardPoints >= diamond,
                    _ => true
                };

                return matchKw && matchTier;
            });

            query = cboSort.SelectedIndex switch
            {
                1 => query.OrderBy(c => c.RewardPoints).ThenBy(c => c.Id),
                2 => query.OrderByDescending(c => c.TotalSpent).ThenByDescending(c => c.RewardPoints),
                3 => query.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase),
                4 => query.OrderByDescending(c => c.CreatedAt ?? DateTime.MinValue).ThenByDescending(c => c.Id),
                _ => query.OrderByDescending(c => c.RewardPoints).ThenByDescending(c => c.TotalSpent)
            };

            _filteredCustomers = query.ToList();

            int totalCount = _filteredCustomers.Count;
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)_pageSize));

            if (preferredCustomerId.HasValue)
            {
                int idx = _filteredCustomers.FindIndex(c => c.Id == preferredCustomerId.Value);
                if (idx >= 0)
                    _currentPage = (idx / _pageSize) + 1;
            }
            if (_currentPage > totalPages) _currentPage = totalPages;
            if (_currentPage < 1) _currentPage = 1;

            int skip = (_currentPage - 1) * _pageSize;
            var pageItems = _filteredCustomers.Skip(skip).Take(_pageSize).ToList();

            _suppressSelectionChanged = true;
            dgvCustomers.Rows.Clear();
            foreach (var c in pageItems)
            {
                int rowIdx = dgvCustomers.Rows.Add(
                    c.CustomerCode,
                    c.Name,
                    c.Phone,
                    c.TierName,
                    c.RewardPoints.ToString("N0", Vi),
                    Money(c.TotalSpent),
                    c.LastPurchaseDate.HasValue ? c.LastPurchaseDate.Value.ToString("dd/MM/yyyy") : "—",
                    ""
                );
                dgvCustomers.Rows[rowIdx].Tag = c;
            }

            if (totalCount == 0)
            {
                lblCountInfo.Text = "Hiển thị 0 / 0 khách hàng";
            }
            else
            {
                int from = skip + 1;
                int to = skip + pageItems.Count;
                lblCountInfo.Text = $"Hiển thị {from} - {to} / {totalCount:N0} khách hàng";
            }

            RenderPaginationButtons(totalPages);

            int rowToSelect = -1;
            if (preferredCustomerId.HasValue)
            {
                for (int i = 0; i < dgvCustomers.Rows.Count; i++)
                {
                    if (dgvCustomers.Rows[i].Tag is CustomerDto dto && dto.Id == preferredCustomerId.Value)
                    {
                        rowToSelect = i;
                        break;
                    }
                }
            }
            if (rowToSelect < 0 && dgvCustomers.Rows.Count > 0)
                rowToSelect = 0;

            dgvCustomers.ClearSelection();
            if (rowToSelect >= 0)
                dgvCustomers.Rows[rowToSelect].Selected = true;

            AdjustCustomerGridColumns();

            _suppressSelectionChanged = false;
            _ = OnCustomerSelectionChangedAsync();
        }

        private void RenderPaginationButtons(int totalPages)
        {
            flpPagination.SuspendLayout();
            flpPagination.Controls.Clear();

            flpPagination.Controls.Add(CreatePageButton("‹", _currentPage > 1, () =>
            {
                _currentPage--;
                ApplyFilterAndPaginate();
            }));

            int startPage = Math.Max(1, _currentPage - 2);
            int endPage = Math.Min(totalPages, startPage + 4);
            if (endPage - startPage < 4)
                startPage = Math.Max(1, endPage - 4);

            for (int p = startPage; p <= endPage; p++)
            {
                int target = p;
                bool active = p == _currentPage;
                flpPagination.Controls.Add(CreatePageButton(p.ToString(), true, () =>
                {
                    _currentPage = target;
                    ApplyFilterAndPaginate();
                }, active));
            }

            flpPagination.Controls.Add(CreatePageButton("›", _currentPage < totalPages, () =>
            {
                _currentPage++;
                ApplyFilterAndPaginate();
            }));

            flpPagination.ResumeLayout();
        }

        private Control CreatePageButton(string text, bool enabled, Action onClick, bool isActive = false)
        {
            var btn = new RoundedButton
            {
                Text = text,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = isActive ? Color.White : (enabled ? TextSub : Color.FromArgb(148, 163, 184)),
                FillColor = isActive ? Primary : Color.White,
                HoverColor = isActive ? Primary : Color.FromArgb(241, 245, 249),
                BorderColor = isActive ? Primary : BorderColor,
                Radius = S(7),
                Size = new Size(S(28), S(28)),
                Margin = new Padding(S(2), 0, S(2), 0),
                Enabled = enabled
            };
            if (enabled && !isActive)
                btn.Click += (_, _) => onClick();
            return btn;
        }

        // =========================================================================
        // 6. UNIFORM DATAGRIDVIEW PAINTING & ACTION MENU BUTTON (⋯)
        // =========================================================================
        private void AdjustCustomerGridColumns()
        {
            if (dgvCustomers == null || dgvCustomers.Columns.Count == 0 || !dgvCustomers.IsHandleCreated) return;
            int clientW = dgvCustomers.ClientSize.Width;
            if (clientW <= 0) return;

            bool hasVScroll = dgvCustomers.Controls.OfType<VScrollBar>().FirstOrDefault()?.Visible ?? false;
            int avail = clientW - (hasVScroll ? SystemInformation.VerticalScrollBarWidth : 0) - 2;
            if (avail <= 200) return;

            Font dataFont = dgvCustomers.DefaultCellStyle.Font ?? Font;
            Font ptsFont = dgvCustomers.Columns["ColPoints"]?.DefaultCellStyle.Font ?? dataFont;
            Font hdrFont = dgvCustomers.ColumnHeadersDefaultCellStyle.Font ?? Font;

            int MeasureW(string sample, Font f, int pad) =>
                TextRenderer.MeasureText(sample, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine).Width + pad;

            int padStd = S(12);
            int minCode = Math.Max(MeasureW("KH0005", dataFont, padStd), MeasureW("Mã KH", hdrFont, padStd));
            int minPhone = MeasureW("0912345677", dataFont, padStd);
            int minTier = S(16) + S(6) + MeasureW("Kim Cương", dataFont, padStd);
            int minPoints = Math.Max(MeasureW("12.500", ptsFont, padStd), MeasureW("Điểm", hdrFont, padStd));
            int minSpent = Math.Max(MeasureW("99.999.000đ", dataFont, padStd), MeasureW("Tổng chi tiêu", hdrFont, padStd));
            int minLast = Math.Max(MeasureW("28/10/2026", dataFont, padStd), MeasureW("Gần nhất", hdrFont, padStd));
            int minAct = S(36);

            int fixedMinSum = minCode + minPhone + minTier + minPoints + minSpent + minLast + minAct;
            int minNameFloor = S(96);
            int minNameIdeal = MeasureW("Nguyễn Văn A", dataFont, padStd);

            // Never shrink fixed data columns while ColName still has >= S(96) room!
            int[] mins = { minCode, minPhone, minTier, minPoints, minSpent, minLast, minAct };
            int targetFixedMax = Math.Max(S(240), avail - minNameFloor);
            if (fixedMinSum > targetFixedMax && fixedMinSum > 0)
            {
                double scale = targetFixedMax / (double)fixedMinSum;
                for (int i = 0; i < mins.Length; i++)
                    mins[i] = Math.Max(S(30), (int)Math.Floor(mins[i] * scale));
            }
            else if (avail > fixedMinSum + minNameIdeal + S(120))
            {
                // Generous breathing room on wide screens (1920+)
                int extra = Math.Min(S(72), (avail - fixedMinSum - minNameIdeal) / 4);
                int perCol = extra / 6;
                for (int i = 0; i < 6; i++) mins[i] += perCol;
            }

            dgvCustomers.SuspendLayout();
            try
            {
                dgvCustomers.Columns["ColCode"]!.Width = mins[0];
                dgvCustomers.Columns["ColPhone"]!.Width = mins[1];
                dgvCustomers.Columns["ColTier"]!.Width = mins[2];
                dgvCustomers.Columns["ColPoints"]!.Width = mins[3];
                dgvCustomers.Columns["ColSpent"]!.Width = mins[4];
                dgvCustomers.Columns["ColLastPurchase"]!.Width = mins[5];
                dgvCustomers.Columns["ColActions"]!.Width = mins[6];

                var colName = dgvCustomers.Columns["ColName"]!;
                colName.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                colName.MinimumWidth = Math.Max(S(80), Math.Min(minNameFloor, avail - mins.Sum()));
            }
            finally
            {
                dgvCustomers.ResumeLayout();
            }
        }

        private void DgvCustomers_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.ColumnIndex < 0) return;

            var g = e.Graphics!;
            g.SmoothingMode = SmoothingMode.Default;

            if (e.RowIndex == -1)
            {
                Color headerBg = Color.FromArgb(241, 245, 249);
                using (var bgBrush = new SolidBrush(headerBg))
                    g.FillRectangle(bgBrush, e.CellBounds);

                string headerText = e.FormattedValue?.ToString() ?? string.Empty;
                var hStyle = e.CellStyle ?? dgvCustomers.ColumnHeadersDefaultCellStyle;
                var hPad = hStyle.Padding;
                var hRect = new Rectangle(
                    e.CellBounds.Left + hPad.Left,
                    e.CellBounds.Top + hPad.Top,
                    Math.Max(1, e.CellBounds.Width - hPad.Horizontal),
                    Math.Max(1, e.CellBounds.Height - hPad.Vertical));

                TextFormatFlags hFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                hFlags |= hStyle.Alignment switch
                {
                    DataGridViewContentAlignment.MiddleRight => TextFormatFlags.Right,
                    DataGridViewContentAlignment.MiddleCenter => TextFormatFlags.HorizontalCenter,
                    _ => TextFormatFlags.Left
                };

                TextRenderer.DrawText(g, headerText, hStyle.Font ?? Font, hRect, hStyle.ForeColor, hFlags);

                using (var borderPen = new Pen(BorderColor, 1))
                {
                    g.DrawLine(borderPen, e.CellBounds.Left, e.CellBounds.Top, e.CellBounds.Right - 1, e.CellBounds.Top);
                    g.DrawLine(borderPen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);
                    if (e.ColumnIndex == 0)
                        g.DrawLine(borderPen, e.CellBounds.Left, e.CellBounds.Top, e.CellBounds.Left, e.CellBounds.Bottom - 1);
                    g.DrawLine(borderPen, e.CellBounds.Right - 1, e.CellBounds.Top, e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);
                }

                g.SmoothingMode = SmoothingMode.Default;
                e.Handled = true;
                return;
            }

            if (e.RowIndex < 0) return;

            bool isSelected = (e.State & DataGridViewElementStates.Selected) != 0;
            Color rowBg = isSelected
                ? PrimarySoft
                : (e.RowIndex % 2 == 1 ? AltRowBg : Color.White);

            using (var bgBrush = new SolidBrush(rowBg))
                g.FillRectangle(bgBrush, e.CellBounds);

            string colName = dgvCustomers.Columns[e.ColumnIndex].Name;
            if (colName == "ColTier" && dgvCustomers.Rows[e.RowIndex].Tag is CustomerDto customer)
            {
                var (badgeBg, badgeFg) = GetTierColors(customer.RewardPoints);
                int iconSize = S(16);
                int x = e.CellBounds.Left + S(6);
                int y = e.CellBounds.Top + (e.CellBounds.Height - iconSize) / 2;

                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bgBrush = new SolidBrush(badgeBg))
                    g.FillEllipse(bgBrush, x, y, iconSize, iconSize);
                int pad = S(3);
                DrawTierGlyph(g, new Rectangle(x + pad, y + pad, iconSize - pad * 2, iconSize - pad * 2), badgeFg, customer.RewardPoints);
                g.SmoothingMode = SmoothingMode.Default;

                TextRenderer.DrawText(
                    g,
                    customer.TierName,
                    e.CellStyle!.Font ?? Font,
                    new Rectangle(x + iconSize + S(6), e.CellBounds.Top, Math.Max(1, e.CellBounds.Width - iconSize - S(12)), e.CellBounds.Height),
                    TextDark,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else if (colName == "ColActions")
            {
                Rectangle pillRect = GetActionMenuButtonRect(e.CellBounds);
                bool hovered = _hoverActionRow == e.RowIndex;

                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bg = new SolidBrush(hovered ? Color.FromArgb(219, 234, 254) : Color.FromArgb(241, 245, 249)))
                using (var path = CreateRoundedRect(pillRect, S(6)))
                {
                    g.FillPath(bg, path);
                }

                // Draw crisp 3 horizontal dots (⋯)
                Color dotColor = hovered ? Primary : TextSub;
                using var dotBrush = new SolidBrush(dotColor);
                float cy = pillRect.Top + pillRect.Height / 2f;
                float cx = pillRect.Left + pillRect.Width / 2f;
                float r = Math.Max(1.5f, S(2) * 0.9f);
                float gap = S(5);
                g.FillEllipse(dotBrush, cx - gap - r, cy - r, r * 2, r * 2);
                g.FillEllipse(dotBrush, cx - r, cy - r, r * 2, r * 2);
                g.FillEllipse(dotBrush, cx + gap - r, cy - r, r * 2, r * 2);
                g.SmoothingMode = SmoothingMode.Default;
            }
            else
            {
                string text = e.FormattedValue?.ToString() ?? string.Empty;
                var style = e.CellStyle!;
                var pad = style.Padding;
                var textRect = new Rectangle(
                    e.CellBounds.Left + pad.Left,
                    e.CellBounds.Top + pad.Top,
                    Math.Max(1, e.CellBounds.Width - pad.Horizontal),
                    Math.Max(1, e.CellBounds.Height - pad.Vertical));

                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                flags |= style.Alignment switch
                {
                    DataGridViewContentAlignment.MiddleRight => TextFormatFlags.Right,
                    DataGridViewContentAlignment.MiddleCenter => TextFormatFlags.HorizontalCenter,
                    _ => TextFormatFlags.Left
                };

                Color fg = isSelected ? TextDark : style.ForeColor;
                TextRenderer.DrawText(g, text, style.Font ?? Font, textRect, fg, flags);
            }

            // Crisp uniform grid lines across ALL rows and ALL columns (horizontal + vertical)
            g.SmoothingMode = SmoothingMode.Default;
            using (var hPen = new Pen(BorderColor, 1))
                g.DrawLine(hPen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);
            using (var vPen = new Pen(Color.FromArgb(234, 240, 246), 1))
            {
                if (e.ColumnIndex == 0)
                    g.DrawLine(vPen, e.CellBounds.Left, e.CellBounds.Top, e.CellBounds.Left, e.CellBounds.Bottom - 1);
                g.DrawLine(vPen, e.CellBounds.Right - 1, e.CellBounds.Top, e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);
            }

            e.Handled = true;
        }

        private Rectangle GetActionMenuButtonRect(Rectangle cellBounds)
        {
            int btnW = S(28), btnH = S(24);
            return new Rectangle(
                cellBounds.Left + (cellBounds.Width - btnW) / 2,
                cellBounds.Top + (cellBounds.Height - btnH) / 2,
                btnW, btnH);
        }

        private void DgvCustomers_CellMouseMove(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex >= 0 && dgvCustomers.Columns[e.ColumnIndex].Name == "ColActions")
            {
                if (_hoverActionRow != e.RowIndex)
                {
                    _hoverActionRow = e.RowIndex;
                    dgvCustomers.Cursor = Cursors.Hand;
                    dgvCustomers.InvalidateColumn(e.ColumnIndex);
                }
                return;
            }

            if (_hoverActionRow != -1)
            {
                _hoverActionRow = -1;
                dgvCustomers.Cursor = Cursors.Default;
                var col = dgvCustomers.Columns["ColActions"];
                if (col != null) dgvCustomers.InvalidateColumn(col.Index);
            }
        }

        private void DgvCustomers_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (dgvCustomers.Rows[e.RowIndex].Tag is not CustomerDto customer) return;

            bool isActionClick = dgvCustomers.Columns[e.ColumnIndex].Name == "ColActions" && e.Button == MouseButtons.Left;
            bool isRightClick = e.Button == MouseButtons.Right;

            if (!isActionClick && !isRightClick) return;

            dgvCustomers.ClearSelection();
            dgvCustomers.Rows[e.RowIndex].Selected = true;
            _menuTargetCustomer = customer;

            if (isActionClick)
            {
                var cellRect = dgvCustomers.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, true);
                var btnRect = GetActionMenuButtonRect(cellRect);
                _rowActionMenu.Show(dgvCustomers, new Point(btnRect.Left, btnRect.Bottom + 2));
            }
            else
            {
                _rowActionMenu.Show(Cursor.Position);
            }
        }

        // =========================================================================
        // 7. RIGHT PROFILE UPDATE & HISTORY TABS
        // =========================================================================
        private async Task OnCustomerSelectionChangedAsync()
        {
            if (dgvCustomers.SelectedRows.Count == 0 ||
                dgvCustomers.SelectedRows[0].Tag is not CustomerDto customer)
            {
                ClearDetailPanel();
                return;
            }

            _selectedCustomer = customer;
            lblStatusPill.Visible = true;
            btnAddPoints.Enabled = true;
            btnDeductPoints.Enabled = true;
            btnFullHistory.Enabled = true;

            lblDetailName.Text = customer.Name;
            lblDetailCodePhone.Text = $"{customer.CustomerCode}  •  {customer.Phone}";

            var (tierBg, tierFg) = GetTierColors(customer.RewardPoints);
            lblDetailTierPill.Visible = true;
            lblDetailTierPill.Text = $"Thành viên {customer.TierName}";
            lblDetailTierPill.FillColor = tierBg;
            lblDetailTierPill.ForeColor = tierFg;

            lblDetailPointsVal.Text = customer.RewardPoints.ToString("N0", Vi);
            lblDetailSpentVal.Text = FormatCompactMoney(customer.TotalSpent);
            _toolTip.SetToolTip(lblDetailSpentVal, Money(customer.TotalSpent));

            if (customer.CreatedAt.HasValue)
            {
                var localCreated = customer.CreatedAt.Value.Kind == DateTimeKind.Utc
                    ? customer.CreatedAt.Value.ToLocalTime()
                    : customer.CreatedAt.Value;
                lblInfoJoinedVal.Text = localCreated.ToString("dd/MM/yyyy");
            }
            else
            {
                lblInfoJoinedVal.Text = "—";
            }

            lblInfoTierVal.Text = customer.TierName;
            lblInfoOrdersVal.Text = customer.TotalInvoices.ToString("N0", Vi);
            lblInfoLastPurchaseVal.Text = customer.LastPurchaseDate.HasValue
                ? customer.LastPurchaseDate.Value.ToString("dd/MM/yyyy")
                : "Chưa có";

            var (progText, progPct, progSub) = CalculateTierProgress(customer.RewardPoints);
            lblProgressTitle.Text = progText;
            lblProgressPercent.Text = $"{progPct}%";
            pbTierProgress.Percent = progPct;
            lblProgressSub.Text = progSub;

            try
            {
                int selectedId = customer.Id;
                var purchases = (await _customerService.GetPurchaseHistoryAsync(selectedId)).ToList();
                var points = (await _customerService.GetPointHistoryAsync(selectedId)).ToList();
                if (_selectedCustomer?.Id != selectedId) return;

                PopulateHistoryGrids(purchases, points);
            }
            catch
            {
                PopulateHistoryGrids(new List<CustomerInvoiceHistoryDto>(), new List<CustomerPointHistoryDto>());
            }
        }

        private void ClearDetailPanel()
        {
            _selectedCustomer = null;
            lblStatusPill.Visible = false;
            lblDetailName.Text = "Chưa chọn khách hàng";
            lblDetailCodePhone.Text = "Nhấp chọn từ bảng bên trái";
            lblDetailTierPill.Visible = false;
            lblDetailPointsVal.Text = "0";
            lblDetailSpentVal.Text = "0đ";
            lblInfoJoinedVal.Text = "—";
            lblInfoTierVal.Text = "—";
            lblInfoOrdersVal.Text = "0";
            lblInfoLastPurchaseVal.Text = "—";
            lblProgressTitle.Text = "Tiến trình lên hạng";
            lblProgressPercent.Text = "0%";
            pbTierProgress.Percent = 0;
            lblProgressSub.Text = "";

            btnAddPoints.Enabled = false;
            btnDeductPoints.Enabled = false;
            btnFullHistory.Enabled = false;

            PopulateHistoryGrids(new List<CustomerInvoiceHistoryDto>(), new List<CustomerPointHistoryDto>());
        }

        private void PopulateHistoryGrids(
            List<CustomerInvoiceHistoryDto> purchases,
            List<CustomerPointHistoryDto> points)
        {
            dgvPurchaseHistory.Rows.Clear();
            foreach (var h in purchases.Take(10))
            {
                dgvPurchaseHistory.Rows.Add(
                    $"{h.InvoiceNo} - Mua hàng",
                    h.CreatedAt.ToString("dd/MM/yyyy"),
                    $"+{h.PointsEarned:N0} điểm"
                );
            }
            bool noPurchases = dgvPurchaseHistory.Rows.Count == 0;
            lblPurchaseEmpty.Visible = noPurchases;
            dgvPurchaseHistory.Visible = !noPurchases;

            dgvPointHistory.Rows.Clear();
            foreach (var p in points.Take(10))
            {
                string sign = p.PointsDelta >= 0 ? "+" : "";
                dgvPointHistory.Rows.Add(
                    p.Title,
                    p.CreatedAt.ToString("dd/MM/yyyy"),
                    $"{sign}{p.PointsDelta:N0} điểm"
                );
            }
            bool noPoints = dgvPointHistory.Rows.Count == 0;
            lblPointEmpty.Visible = noPoints;
            dgvPointHistory.Visible = !noPoints;
        }

        // =========================================================================
        // 8. CRUD & POINT ACTIONS
        // =========================================================================
        private async Task OpenCreateDialogAsync()
        {
            using var dlg = new CustomerEditDialog(_customerService);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SavedCustomer != null)
            {
                await LoadDataAsync(dlg.SavedCustomer.Id);
            }
        }

        private async Task OpenEditDialogAsync(CustomerDto customer)
        {
            using var dlg = new CustomerEditDialog(_customerService, customer);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SavedCustomer != null)
            {
                await LoadDataAsync(dlg.SavedCustomer.Id);
            }
        }

        private async Task DeleteCustomerAsync(CustomerDto customer)
        {
            var confirm = MessageBox.Show(
                $"Bạn có chắc chắn muốn xóa khách hàng '{customer.Name}' ({customer.CustomerCode} - SĐT: {customer.Phone})?\nThao tác này không thể hoàn tác.",
                "Xác nhận xóa khách hàng",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            try
            {
                bool deleted = await _customerService.DeleteCustomerAsync(customer.Id);
                if (deleted)
                {
                    MessageBox.Show("Đã xóa khách hàng thành công.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Không thể xóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task OpenPointAdjustmentDialogAsync(bool isAdd)
        {
            if (_selectedCustomer == null) return;

            if (!isAdd && _selectedCustomer.RewardPoints <= 0)
            {
                MessageBox.Show("Khách hàng hiện đang có 0 điểm, không thể trừ thêm.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new PointAdjustmentDialog(_customerService, _selectedCustomer, isAdd);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.UpdatedCustomer != null)
            {
                await LoadDataAsync(dlg.UpdatedCustomer.Id);
            }
        }

        private void OpenFullHistoryDialog()
        {
            if (_selectedCustomer == null) return;
            using var dlg = new CustomerHistoryDialog(_customerService, _selectedCustomer);
            dlg.ShowDialog(this);
        }

        // =========================================================================
        // 9. TIER & GRAPHICS HELPERS
        // =========================================================================
        private static (string Label, int Percent, string SubText) CalculateTierProgress(int points)
        {
            int silver = LoyaltyRules.Settings.SilverThreshold;
            int gold = LoyaltyRules.Settings.GoldThreshold;
            int diamond = LoyaltyRules.Settings.DiamondThreshold;

            if (points >= diamond)
                return ($"Đã đạt hạng cao nhất: {LoyaltyRules.TierName(points)}", 100,
                        $"Đã mở khóa toàn bộ ưu đãi hạng {LoyaltyRules.TierName(points)}");

            int nextTarget;
            string nextName;
            int prevFloor;

            if (points >= gold)
            {
                prevFloor = gold;
                nextTarget = diamond;
                nextName = "Kim Cương";
            }
            else if (points >= silver)
            {
                prevFloor = silver;
                nextTarget = gold;
                nextName = "Vàng";
            }
            else
            {
                prevFloor = 0;
                nextTarget = silver;
                nextName = "Bạc";
            }

            int pct = nextTarget > prevFloor
                ? (int)Math.Clamp(Math.Round((points - prevFloor) * 100.0 / (nextTarget - prevFloor)), 0, 100)
                : 100;
            int missingPts = Math.Max(0, nextTarget - points);
            decimal missingMoney = missingPts * LoyaltyRules.VndPerEarnPoint;
            return ($"Tiến trình lên hạng {nextName}", pct,
                $"Còn thiếu {missingPts:N0} điểm (~{missingMoney.ToString("N0", Vi)}đ chi tiêu)");
        }

        private static (Color Bg, Color Fg) GetTierColors(int points)
            => LoyaltyRules.TierBadgeColors(points);

        private static void EnableDoubleBuffer(Control control)
        {
            typeof(Control).InvokeMember(
                "DoubleBuffered",
                BindingFlags.SetProperty | BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                control,
                new object[] { true });
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void DrawPeopleIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            using var softBrush = new SolidBrush(Color.FromArgb(190, color));
            g.FillEllipse(softBrush, r.X + r.Width * 0.48f, r.Y + r.Height * 0.16f, r.Width * 0.28f, r.Height * 0.28f);
            g.FillPie(softBrush, r.X + r.Width * 0.36f, r.Y + r.Height * 0.48f, r.Width * 0.54f, r.Height * 0.6f, 180, 180);
            g.FillEllipse(brush, r.X + r.Width * 0.16f, r.Y + r.Height * 0.18f, r.Width * 0.32f, r.Height * 0.32f);
            g.FillPie(brush, r.X + r.Width * 0.04f, r.Y + r.Height * 0.52f, r.Width * 0.58f, r.Height * 0.62f, 180, 180);
        }

        private static void DrawUserPlusIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, r.X + r.Width * 0.18f, r.Y + r.Height * 0.14f, r.Width * 0.34f, r.Height * 0.34f);
            g.FillPie(brush, r.X + r.Width * 0.06f, r.Y + r.Height * 0.52f, r.Width * 0.58f, r.Height * 0.62f, 180, 180);
            using var pen = new Pen(color, 2.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float px = r.X + r.Width * 0.78f, py = r.Y + r.Height * 0.52f, s = r.Width * 0.14f;
            g.DrawLine(pen, px - s, py, px + s, py);
            g.DrawLine(pen, px, py - s, px, py + s);
        }

        private static void DrawCrownIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            PointF[] pts =
            {
                new(r.X + r.Width * 0.12f, r.Y + r.Height * 0.76f),
                new(r.X + r.Width * 0.10f, r.Y + r.Height * 0.30f),
                new(r.X + r.Width * 0.33f, r.Y + r.Height * 0.52f),
                new(r.X + r.Width * 0.50f, r.Y + r.Height * 0.22f),
                new(r.X + r.Width * 0.67f, r.Y + r.Height * 0.52f),
                new(r.X + r.Width * 0.90f, r.Y + r.Height * 0.30f),
                new(r.X + r.Width * 0.88f, r.Y + r.Height * 0.76f)
            };
            g.FillPolygon(brush, pts);
        }

        private static void DrawStarIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            PointF[] pts = new PointF[10];
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float outer = Math.Min(r.Width, r.Height) * 0.45f;
            float inner = outer * 0.45f;
            for (int i = 0; i < 10; i++)
            {
                double ang = -Math.PI / 2 + i * Math.PI / 5;
                float rad = i % 2 == 0 ? outer : inner;
                pts[i] = new PointF(cx + (float)Math.Cos(ang) * rad, cy + (float)Math.Sin(ang) * rad);
            }
            g.FillPolygon(brush, pts);
        }

        private static void DrawCartWatermark(Graphics g, int x, int y, int size, Color color)
        {
            using var pen = new Pen(color, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(pen, new[]
            {
                new PointF(x, y + size * 0.15f),
                new PointF(x + size * 0.22f, y + size * 0.15f),
                new PointF(x + size * 0.35f, y + size * 0.65f),
                new PointF(x + size * 0.85f, y + size * 0.65f),
                new PointF(x + size * 0.95f, y + size * 0.30f),
                new PointF(x + size * 0.26f, y + size * 0.30f)
            });
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, x + size * 0.36f, y + size * 0.75f, size * 0.14f, size * 0.14f);
            g.FillEllipse(brush, x + size * 0.72f, y + size * 0.75f, size * 0.14f, size * 0.14f);
        }

        private static void DrawSearchIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 1.7f) { StartCap = LineCap.Round };
            int d = (int)(r.Width * 0.68f);
            g.DrawEllipse(pen, r.X + 1, r.Y + 1, d, d);
            g.DrawLine(pen, r.X + d, r.Y + d, r.Right - 1, r.Bottom - 1);
        }

        private static void DrawTierGlyph(Graphics g, Rectangle r, Color color, int points)
        {
            if (points >= LoyaltyRules.Settings.DiamondThreshold)
            {
                using var b = new SolidBrush(color);
                g.FillPolygon(b, new[]
                {
                    new PointF(r.X + r.Width / 2f, r.Y),
                    new PointF(r.Right, r.Y + r.Height / 2f),
                    new PointF(r.X + r.Width / 2f, r.Bottom),
                    new PointF(r.X, r.Y + r.Height / 2f)
                });
            }
            else
            {
                DrawStarIcon(g, r, color);
            }
        }

        private static void DrawUserIcon(Graphics g, Rectangle r, Color color) => DrawUserSilhouette(g, r, color);

        private static void DrawUserSilhouette(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, r.X + r.Width * 0.28f, r.Y + r.Height * 0.10f, r.Width * 0.44f, r.Height * 0.44f);
            g.FillPie(brush, r.X + r.Width * 0.10f, r.Y + r.Height * 0.56f, r.Width * 0.80f, r.Height * 0.68f, 180, 180);
        }

        private static void DrawMiniStarIcon(Graphics g, Rectangle r, Color color) => DrawStarIcon(g, r, color);

        private static void DrawMiniWalletIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 1.4f);
            g.DrawRectangle(pen, r.X + 1, r.Y + 2, r.Width - 2, r.Height - 4);
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, r.Right - 5, r.Y + r.Height / 2 - 1, 3, 3);
        }

        private static void DrawInfoCircleIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 1.4f);
            g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, r.X + r.Width / 2f - 1, r.Y + r.Height * 0.24f, 2, 2);
            g.FillRectangle(brush, r.X + r.Width / 2f - 1, r.Y + r.Height * 0.46f, 2, r.Height * 0.34f);
        }

        private static void DrawMiniCalendarIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 1.2f);
            g.DrawRectangle(pen, r.X + 1, r.Y + 2, r.Width - 2, r.Height - 3);
            g.DrawLine(pen, r.X + 1, r.Y + r.Height * 0.38f, r.Right - 1, r.Y + r.Height * 0.38f);
        }

        private static void DrawMiniCrownIcon(Graphics g, Rectangle r, Color color) => DrawCrownIcon(g, r, color);

        private static void DrawMiniReceiptIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 1.2f);
            g.DrawRectangle(pen, r.X + 2, r.Y + 1, r.Width - 4, r.Height - 2);
            g.DrawLine(pen, r.X + 4, r.Y + r.Height * 0.38f, r.Right - 4, r.Y + r.Height * 0.38f);
            g.DrawLine(pen, r.X + 4, r.Y + r.Height * 0.64f, r.Right - 5, r.Y + r.Height * 0.64f);
        }

        private static void DrawMiniClockIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 1.3f) { StartCap = LineCap.Round };
            g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            g.DrawLine(pen, r.X + r.Width / 2f, r.Y + r.Height / 2f, r.X + r.Width / 2f, r.Y + r.Height * 0.26f);
            g.DrawLine(pen, r.X + r.Width / 2f, r.Y + r.Height / 2f, r.Right - r.Width * 0.24f, r.Y + r.Height / 2f);
        }

        private static void DrawHistoryCircleIcon(Graphics g, Rectangle r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, 40, 290);
            g.DrawLine(pen, r.X + r.Width / 2f, r.Y + r.Height / 2f, r.X + r.Width / 2f, r.Y + r.Height * 0.28f);
            g.DrawLine(pen, r.X + r.Width / 2f, r.Y + r.Height / 2f, r.Right - r.Width * 0.25f, r.Y + r.Height / 2f);
        }

        // =========================================================================
        // 10. CUSTOM SMOOTH CONTROLS & MODERN TABCONTROL
        // =========================================================================
        private sealed class ModernTabControl : TabControl
        {
            private const int TCM_ADJUSTRECT = 0x1328;
            private bool _updatingSize;

            [StructLayout(LayoutKind.Sequential)]
            private struct RECT { public int Left, Top, Right, Bottom; }

            public ModernTabControl()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                DrawMode = TabDrawMode.OwnerDrawFixed;
                SizeMode = TabSizeMode.Fixed;
                BackColor = Color.White;
            }

            public void UpdateTabWidth()
            {
                if (_updatingSize || TabCount <= 0 || Width <= 20) return;
                int w = Math.Max(60, (Width - 6) / TabCount);
                if (Math.Abs(ItemSize.Width - w) <= 1) return;
                _updatingSize = true;
                try
                {
                    ItemSize = new Size(w, ItemSize.Height);
                }
                finally
                {
                    _updatingSize = false;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == TCM_ADJUSTRECT && !DesignMode)
                {
                    var rc = Marshal.PtrToStructure<RECT>(m.LParam);
                    rc.Left -= 4;
                    rc.Right += 4;
                    rc.Top -= 1;
                    rc.Bottom += 4;
                    Marshal.StructureToPtr(rc, m.LParam, true);
                }
                base.WndProc(ref m);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Color.White);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                for (int i = 0; i < TabCount; i++)
                {
                    Rectangle r = GetTabRect(i);
                    bool selected = SelectedIndex == i;

                    using (var bg = new SolidBrush(selected ? Color.FromArgb(245, 249, 255) : Color.White))
                        e.Graphics.FillRectangle(bg, r);

                    Color fg = selected ? Primary : TextMuted;
                    int iconSize = Math.Max(11, r.Height / 2 - 3);
                    int textWidth = TextRenderer.MeasureText(TabPages[i].Text, Font).Width;
                    int contentW = iconSize + 6 + textWidth;
                    int iconX = r.Left + Math.Max(6, (r.Width - contentW) / 2);
                    int iconY = r.Top + (r.Height - iconSize) / 2;

                    if (i == 0)
                        DrawMiniReceiptIcon(e.Graphics, new Rectangle(iconX, iconY, iconSize, iconSize), fg);
                    else
                        DrawMiniStarIcon(e.Graphics, new Rectangle(iconX, iconY, iconSize, iconSize), fg);

                    var textRect = new Rectangle(iconX + iconSize + 5, r.Top, Math.Max(10, r.Right - (iconX + iconSize + 7)), r.Height);
                    TextRenderer.DrawText(
                        e.Graphics,
                        TabPages[i].Text,
                        Font,
                        textRect,
                        fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    using var linePen = new Pen(selected ? Primary : BorderColor, selected ? 2.5f : 1f);
                    int yLine = r.Bottom - 2;
                    e.Graphics.DrawLine(linePen, r.Left + 2, yLine, r.Right - 2, yLine);
                }
            }
        }

        private sealed class GradientRoundedPanel : Panel
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Radius { get; set; } = 14;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color ColorStart { get; set; } = PrimaryDeep;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color ColorEnd { get; set; } = PrimaryBright;

            public GradientRoundedPanel()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using var path = CreateRoundedRect(rect, Radius);
                using var brush = new LinearGradientBrush(rect, ColorStart, ColorEnd, LinearGradientMode.Horizontal);
                e.Graphics.FillPath(brush, path);
            }
        }

        private sealed class RoundedCardPanel : Panel
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Radius { get; set; } = 12;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color FillColor { get; set; } = Color.White;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color BorderColor { get; set; } = Color.FromArgb(226, 232, 240);

            public RoundedCardPanel()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                if (Width > 8 && Height > 8)
                {
                    var shadowRect = new Rectangle(1, 2, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
                    using var shadowPath = CreateRoundedRect(shadowRect, Radius);
                    using var shadowBrush = new SolidBrush(Color.FromArgb(12, 15, 23, 42));
                    e.Graphics.FillPath(shadowBrush, shadowPath);
                }

                var rect = new Rectangle(0, 0, Math.Max(1, Width - 2), Math.Max(1, Height - 3));
                using var path = CreateRoundedRect(rect, Radius);
                using var fill = new SolidBrush(FillColor);
                using var border = new Pen(BorderColor, 1f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
        }

        private sealed class RoundedBorderPanel : Panel
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Radius { get; set; } = 9;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color FillColor { get; set; } = Color.White;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color BorderColor { get; set; } = Color.FromArgb(203, 213, 225);

            public RoundedBorderPanel()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using var path = CreateRoundedRect(rect, Radius);
                using var fill = new SolidBrush(FillColor);
                using var border = new Pen(BorderColor, 1f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
        }

        private sealed class RoundedPillLabel : Label
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color FillColor { get; set; } = Color.FromArgb(220, 252, 231);

            public RoundedPillLabel()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using var path = CreateRoundedRect(rect, Math.Max(6, Height / 2));
                using var fill = new SolidBrush(FillColor);
                e.Graphics.FillPath(fill, path);
            }
        }

        private sealed class RoundedButton : Control
        {
            private bool _hovered;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Radius { get; set; } = 8;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color FillColor { get; set; } = Primary;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color HoverColor { get; set; } = Color.FromArgb(0, 89, 194);
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color BorderColor { get; set; } = Color.Transparent;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public bool ShowHistoryIcon { get; set; }

            public RoundedButton()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.Selectable, false);
            }

            protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using var path = CreateRoundedRect(rect, Radius);

                Color bg = !Enabled ? Color.FromArgb(241, 245, 249) : (_hovered ? HoverColor : FillColor);
                using var fill = new SolidBrush(bg);
                e.Graphics.FillPath(fill, path);

                if (BorderColor != Color.Transparent)
                {
                    using var pen = new Pen(BorderColor, 1f);
                    e.Graphics.DrawPath(pen, path);
                }

                if (!string.IsNullOrEmpty(Text))
                {
                    Color fg = !Enabled ? Color.FromArgb(148, 163, 184) : ForeColor;
                    if (ShowHistoryIcon)
                    {
                        int iconSz = Math.Max(12, Height / 2 - 4);
                        int textW = TextRenderer.MeasureText(Text, Font).Width;
                        int totalW = iconSz + 8 + textW;
                        int startX = rect.Left + Math.Max(8, (rect.Width - totalW) / 2);
                        int iconY = rect.Top + (rect.Height - iconSz) / 2;
                        DrawHistoryCircleIcon(e.Graphics, new Rectangle(startX, iconY, iconSz, iconSz), fg);
                        var textRect = new Rectangle(startX + iconSz + 8, rect.Top, Math.Max(10, rect.Right - (startX + iconSz + 10)), rect.Height);
                        TextRenderer.DrawText(e.Graphics, Text, Font, textRect, fg,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }
                    else
                    {
                        TextRenderer.DrawText(e.Graphics, Text, Font, rect, fg,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }
                }

                base.OnPaint(e);
            }
        }

        private sealed class SmoothProgressBar : Control
        {
            private int _percent;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Percent
            {
                get => _percent;
                set { _percent = Math.Clamp(value, 0, 100); Invalidate(); }
            }

            public SmoothProgressBar()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                var trackRect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using var trackPath = CreateRoundedRect(trackRect, Height / 2);
                using var trackBrush = new SolidBrush(Color.FromArgb(226, 232, 240));
                e.Graphics.FillPath(trackBrush, trackPath);

                if (_percent > 0)
                {
                    int fillW = Math.Max(Height, (int)Math.Round((Width - 1) * (_percent / 100.0)));
                    var fillRect = new Rectangle(0, 0, Math.Min(Width - 1, fillW), Math.Max(1, Height - 1));
                    using var fillPath = CreateRoundedRect(fillRect, Height / 2);
                    using var fillBrush = new LinearGradientBrush(fillRect, Primary, Color.FromArgb(56, 189, 248), LinearGradientMode.Horizontal);
                    e.Graphics.FillPath(fillBrush, fillPath);
                }
            }
        }
    }
}
