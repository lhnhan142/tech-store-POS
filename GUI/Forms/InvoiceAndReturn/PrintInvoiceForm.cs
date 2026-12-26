using BLL.DTOs.Invoice;
using BLL.Services.Interfaces;
using Common.Enums;
using GUI.Services;
using Microsoft.Extensions.DependencyInjection;
using PdfSharpCore;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GUI.Forms.InvoiceAndReturn
{
    /// <summary>
    /// Màn hình Xem trước, In Hóa Đơn (F5) và Xuất PDF chuẩn thương mại Tech Store POS.
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class PrintInvoiceForm : Form
    {
        private static readonly CultureInfo Vi = new("vi-VN");
        private static readonly Color FormBg = Color.FromArgb(241, 245, 249);
        private static readonly Color SurfaceBg = Color.White;
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color InputBorder = Color.FromArgb(203, 213, 225);
        private static readonly Color Primary = Color.FromArgb(0, 112, 243);
        private static readonly Color PrimaryDark = Color.FromArgb(11, 99, 206);
        private static readonly Color PrimaryLight = Color.FromArgb(46, 152, 255);
        private static readonly Color PrimarySoft = Color.FromArgb(224, 242, 254);
        private static readonly Color NavyBadge = Color.FromArgb(21, 94, 178);
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextSub = Color.FromArgb(71, 85, 105);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color GreenHeaderBg = Color.FromArgb(226, 247, 235);
        private static readonly Color GreenBodyBg = Color.FromArgb(242, 251, 246);
        private static readonly Color GreenBorder = Color.FromArgb(187, 247, 208);
        private static readonly Color GreenText = Color.FromArgb(22, 163, 74);
        private static readonly Color DangerRed = Color.FromArgb(220, 38, 38);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly int? _invoiceId;
        private readonly string? _invoiceNo;
        private readonly int? _earnedPointsOverride;
        private readonly VietQrService _vietQrService = new();

        private InvoiceDetailDto? _invoice;
        private int _earnedPoints;
        private Image? _bankQrImage;
        private ReceiptPaperSize _paperSize = ReceiptPaperSize.A4;

        private enum ReceiptPaperSize { A4, Thermal80mm, Thermal58mm }

        // Left info controls
        private Label lblInvCodeVal = null!;
        private Label lblDateVal = null!;
        private Label lblStaffVal = null!;
        private Label lblCustomerVal = null!;
        private TierPillBadge lblTierBadge = null!;
        private Label lblPhoneVal = null!;
        private Label lblPaymentMethodVal = null!;
        private Label lblPaymentStatusPill = null!;

        private DataGridView dgvItems = null!;

        private TableLayoutPanel tblPaySummary = null!;
        private Label lblSubTotalVal = null!;
        private Label lblDiscountVal = null!;
        private Label lblVatCaption = null!;
        private Label lblVatVal = null!;
        private Label lblPayTotalVal = null!;
        private Label lblPointsEarnedVal = null!;
        private Label lblPointsTotalVal = null!;

        private ComboBox cboPrinters = null!;
        private ComboBox cboPaperSize = null!;
        private NumericUpDown nudCopies = null!;

        // Right live preview & actions
        private Panel pnlPreviewScroll = null!;
        private PaperPreviewBox pnlPaperPreview = null!;
        private ActionButton btnPrint = null!;
        private ActionButton btnExportPdf = null!;
        private ActionButton btnBack = null!;

        public PrintInvoiceForm(IServiceScopeFactory scopeFactory, int invoiceId, int? earnedPointsOverride = null)
            : this(scopeFactory, earnedPointsOverride)
        {
            _invoiceId = invoiceId;
        }

        public PrintInvoiceForm(IServiceScopeFactory scopeFactory, string invoiceNo, int? earnedPointsOverride = null)
            : this(scopeFactory, earnedPointsOverride)
        {
            _invoiceNo = invoiceNo;
        }

        private PrintInvoiceForm(IServiceScopeFactory scopeFactory, int? earnedPointsOverride)
        {
            _scopeFactory = scopeFactory;
            _earnedPointsOverride = earnedPointsOverride;

            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            InitializeCustomComponent();

            Load += async (_, _) => await LoadInvoiceAsync();
            Disposed += (_, _) =>
            {
                _bankQrImage?.Dispose();
                _bankQrImage = null;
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

        private static string Money(decimal v) => v.ToString("N0", Vi) + " đ";

        // =========================================================================
        // 1. INITIALIZE UI MATCHING MOCKUP
        // =========================================================================
        private void InitializeCustomComponent()
        {
            var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 768);
            int targetW = Math.Min(S(1160), Math.Max(S(880), wa.Width - S(48)));
            int targetH = Math.Min(S(760), Math.Max(S(580), wa.Height - S(40)));

            Text = "In Hóa Đơn";
            BackColor = FormBg;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            Size = new Size(targetW, targetH);
            MinimumSize = new Size(Math.Min(S(860), wa.Width - 20), Math.Min(S(540), wa.Height - 20));
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            Icon = CreateCartWindowIcon();

            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.F5)
                {
                    e.Handled = true;
                    ExecutePrint();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    Close();
                }
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = FormBg,
                Padding = new Padding(S(14)),
                Margin = Padding.Empty
            };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49F));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(12)));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51F));

            root.Controls.Add(BuildLeftPane(), 0, 0);
            root.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg }, 1, 0);
            root.Controls.Add(BuildRightPane(), 2, 0);

            Controls.Add(root);
        }

        private Control BuildLeftPane()
        {
            var left = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7,
                BackColor = FormBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, S(148))); // Card 1: Thông Tin Hóa Đơn
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, S(8)));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // Card 2: Danh Sách Sản Phẩm
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, S(8)));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, S(128))); // Row 3: Tổng Thanh Toán + Điểm Tích Lũy
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, S(8)));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, S(48)));  // Row 4: Chọn máy in / Khổ giấy / Số bản

            left.Controls.Add(BuildInvoiceInfoCard(), 0, 0);
            left.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg }, 0, 1);
            left.Controls.Add(BuildItemsCard(), 0, 2);
            left.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg }, 0, 3);
            left.Controls.Add(BuildSummaryAndPointsRow(), 0, 4);
            left.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg }, 0, 5);
            left.Controls.Add(BuildPrinterBar(), 0, 6);

            return left;
        }

        private RoundedCardPanel BuildInvoiceInfoCard()
        {
            var card = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(10),
                FillColor = SurfaceBg,
                BorderColor = BorderColor,
                Padding = new Padding(1)
            };

            var hdr = new GradientHeaderPanel
            {
                Dock = DockStyle.Top,
                Height = S(50),
                Title = "Thông Tin Hóa Đơn",
                Subtitle = "Kiểm tra thông tin trước khi in",
                TopRadius = S(10),
                IconKind = HeaderIconKind.InvoiceDoc
            };

            lblPaymentStatusPill = new Label
            {
                Text = "Đã thanh toán",
                Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                ForeColor = Color.FromArgb(21, 128, 61),
                BackColor = Color.FromArgb(220, 252, 231),
                AutoSize = true,
                Padding = new Padding(S(8), S(3), S(8), S(3)),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                TextAlign = ContentAlignment.MiddleCenter
            };
            hdr.Controls.Add(lblPaymentStatusPill);
            hdr.Resize += (_, _) =>
            {
                lblPaymentStatusPill.Location = new Point(
                    Math.Max(S(160), hdr.Width - lblPaymentStatusPill.Width - S(12)),
                    (hdr.Height - lblPaymentStatusPill.Height) / 2);
            };

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 3,
                BackColor = SurfaceBg,
                Padding = new Padding(S(14), S(6), S(14), S(6)),
                Margin = Padding.Empty
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(86)));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(80)));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            for (int r = 0; r < 3; r++)
                body.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));

            lblInvCodeVal = new Label
            {
                Text = "—",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Primary,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            lblDateVal = CreateIconValueLabel(SmallIconKind.Calendar, out var dateRow);

            var pnlCustRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = SurfaceBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            var icUser = CreateSmallIconBox(SmallIconKind.User);
            lblCustomerVal = new Label
            {
                Text = "Khách lẻ",
                Font = new Font("Segoe UI", 9.2F, FontStyle.Bold),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                AutoSize = true,
                Margin = new Padding(S(4), S(6), S(6), 0)
            };
            lblTierBadge = new TierPillBadge
            {
                Text = "Kim Cương",
                AutoSize = true,
                Visible = false,
                Margin = new Padding(0, S(4), 0, 0)
            };
            pnlCustRow.Controls.Add(icUser);
            pnlCustRow.Controls.Add(lblCustomerVal);
            pnlCustRow.Controls.Add(lblTierBadge);

            lblPhoneVal = CreateIconValueLabel(SmallIconKind.Phone, out var phoneRow);

            lblStaffVal = new Label
            {
                Text = "—",
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            lblPaymentMethodVal = new Label
            {
                Text = "—",
                Font = new Font("Segoe UI", 9.2F, FontStyle.Bold),
                ForeColor = PrimaryDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            body.Controls.Add(CreateFieldLabel("Mã hóa đơn:"), 0, 0);
            body.Controls.Add(lblInvCodeVal, 1, 0);
            body.Controls.Add(CreateFieldLabel("Nhân viên:"), 2, 0);
            body.Controls.Add(lblStaffVal, 3, 0);

            body.Controls.Add(CreateFieldLabel("Ngày lập:"), 0, 1);
            body.Controls.Add(dateRow, 1, 1);
            body.Controls.Add(CreateFieldLabel("SĐT:"), 2, 1);
            body.Controls.Add(phoneRow, 3, 1);

            body.Controls.Add(CreateFieldLabel("Khách hàng:"), 0, 2);
            body.Controls.Add(pnlCustRow, 1, 2);
            body.Controls.Add(CreateFieldLabel("Thanh toán:"), 2, 2);
            body.Controls.Add(lblPaymentMethodVal, 3, 2);

            card.Controls.Add(body);
            card.Controls.Add(hdr);
            return card;
        }

        private RoundedCardPanel BuildItemsCard()
        {
            var card = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(10),
                FillColor = SurfaceBg,
                BorderColor = BorderColor,
                Padding = new Padding(1)
            };

            var hdr = new GradientHeaderPanel
            {
                Dock = DockStyle.Top,
                Height = S(36),
                Title = "Danh Sách Sản Phẩm",
                TopRadius = S(10),
                IconKind = HeaderIconKind.Cart
            };

            dgvItems = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = SurfaceBg,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.None,
                GridColor = BorderColor,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = S(34),
                RowTemplate = { Height = S(34) },
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ScrollBars = ScrollBars.Vertical
            };
            EnableDoubleBuffer(dgvItems);

            dgvItems.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvItems.ColumnHeadersDefaultCellStyle.ForeColor = TextDark;
            dgvItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            dgvItems.ColumnHeadersDefaultCellStyle.Padding = new Padding(S(6), 0, S(6), 0);
            dgvItems.DefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            dgvItems.DefaultCellStyle.ForeColor = TextDark;
            dgvItems.DefaultCellStyle.SelectionBackColor = Color.FromArgb(239, 246, 255);
            dgvItems.DefaultCellStyle.SelectionForeColor = TextDark;
            dgvItems.DefaultCellStyle.Padding = new Padding(S(6), 0, S(6), 0);

            dgvItems.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn
                {
                    Name = "ColStt", HeaderText = "STT",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(46),
                    HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } },
                    DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColName", HeaderText = "Tên sản phẩm",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    MinimumWidth = S(120)
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColQty", HeaderText = "Số lượng",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(74),
                    HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } },
                    DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColPrice", HeaderText = "Đơn giá",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(98),
                    HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                    DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "ColTotal", HeaderText = "Thành tiền",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = S(104),
                    HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                    DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
                }
            });

            dgvItems.CellPainting += DgvItems_CellPainting;

            card.Controls.Add(dgvItems);
            card.Controls.Add(hdr);
            return card;
        }

        private Control BuildSummaryAndPointsRow()
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = FormBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(10)));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));

            // Card 3A: Tổng Thanh Toán
            var payCard = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(10),
                FillColor = SurfaceBg,
                BorderColor = BorderColor,
                Padding = new Padding(1)
            };
            var payHdr = new GradientHeaderPanel
            {
                Dock = DockStyle.Top,
                Height = S(34),
                Title = "Tổng Thanh Toán",
                TopRadius = S(10),
                IconKind = HeaderIconKind.Tag
            };
            var payBody = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 5,
                BackColor = SurfaceBg,
                Padding = new Padding(S(12), S(6), S(12), S(6))
            };
            tblPaySummary = payBody;
            payBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));
            payBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56F));
            payBody.RowStyles.Add(new RowStyle(SizeType.Absolute, S(22)));
            payBody.RowStyles.Add(new RowStyle(SizeType.Absolute, S(22)));
            payBody.RowStyles.Add(new RowStyle(SizeType.Absolute, 0)); // VAT row (tự mở khi có VAT)
            payBody.RowStyles.Add(new RowStyle(SizeType.Absolute, 2));
            payBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            lblSubTotalVal = new Label
            {
                Text = "0 đ",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            lblDiscountVal = new Label
            {
                Text = "- 0 đ",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                ForeColor = DangerRed,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            lblVatCaption = CreateFieldLabel("VAT:");
            lblVatCaption.Visible = false;
            lblVatVal = new Label
            {
                Text = "0 đ",
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                Visible = false
            };
            var divider = new Panel { Dock = DockStyle.Fill, BackColor = BorderColor, Margin = new Padding(0, 1, 0, 1) };
            var lblPayCaption = new Label
            {
                Text = "Thanh toán:",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            lblPayTotalVal = new Label
            {
                Text = "0 đ",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = Primary,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };

            payBody.Controls.Add(CreateFieldLabel("Tạm tính:"), 0, 0);
            payBody.Controls.Add(lblSubTotalVal, 1, 0);
            payBody.Controls.Add(CreateFieldLabel("Giảm giá:"), 0, 1);
            payBody.Controls.Add(lblDiscountVal, 1, 1);
            payBody.Controls.Add(lblVatCaption, 0, 2);
            payBody.Controls.Add(lblVatVal, 1, 2);
            payBody.Controls.Add(divider, 0, 3);
            payBody.SetColumnSpan(divider, 2);
            payBody.Controls.Add(lblPayCaption, 0, 4);
            payBody.Controls.Add(lblPayTotalVal, 1, 4);

            payCard.Controls.Add(payBody);
            payCard.Controls.Add(payHdr);

            // Card 3B: Điểm Tích Lũy
            var ptsCard = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(10),
                FillColor = GreenBodyBg,
                BorderColor = GreenBorder,
                Padding = new Padding(1)
            };
            var ptsHdr = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(34),
                BackColor = GreenHeaderBg,
                Padding = new Padding(S(10), 0, S(10), 0)
            };
            ptsHdr.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int sz = S(15);
                DrawStarGlyph(e.Graphics, new Rectangle(S(10), (ptsHdr.Height - sz) / 2, sz, sz), GreenText);
                TextRenderer.DrawText(
                    e.Graphics,
                    "Điểm Tích Lũy",
                    new Font("Segoe UI", 10F, FontStyle.Bold),
                    new Rectangle(S(30), 0, ptsHdr.Width - S(34), ptsHdr.Height),
                    Color.FromArgb(20, 83, 45),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            };

            var ptsBody = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = GreenBodyBg,
                Padding = new Padding(S(8), S(5), S(8), S(5))
            };
            ptsBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            ptsBody.RowStyles.Add(new RowStyle(SizeType.Percent, 22F));
            ptsBody.RowStyles.Add(new RowStyle(SizeType.Percent, 36F));
            ptsBody.RowStyles.Add(new RowStyle(SizeType.Percent, 22F));
            ptsBody.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));

            var lblPtsCap = new Label
            {
                Text = "Điểm nhận được:",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Regular),
                ForeColor = TextSub,
                BackColor = GreenBodyBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.BottomCenter
            };
            lblPointsEarnedVal = new Label
            {
                Text = "0 điểm",
                Font = new Font("Segoe UI", 14.5F, FontStyle.Bold),
                ForeColor = GreenText,
                BackColor = GreenBodyBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            lblPointsTotalVal = new Label
            {
                Text = "Tổng điểm hiện tại: 0 điểm",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 83, 45),
                BackColor = GreenBodyBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            var lblPtsRule = new Label
            {
                Text = "(100.000đ = 1 điểm)",
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                ForeColor = TextMuted,
                BackColor = GreenBodyBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.TopCenter
            };

            ptsBody.Controls.Add(lblPtsCap, 0, 0);
            ptsBody.Controls.Add(lblPointsEarnedVal, 0, 1);
            ptsBody.Controls.Add(lblPointsTotalVal, 0, 2);
            ptsBody.Controls.Add(lblPtsRule, 0, 3);

            ptsCard.Controls.Add(ptsBody);
            ptsCard.Controls.Add(ptsHdr);

            row.Controls.Add(payCard, 0, 0);
            row.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg }, 1, 0);
            row.Controls.Add(ptsCard, 2, 0);
            return row;
        }

        private RoundedCardPanel BuildPrinterBar()
        {
            var bar = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(10),
                FillColor = SurfaceBg,
                BorderColor = BorderColor,
                Padding = new Padding(S(12), S(8), S(12), S(8))
            };

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 7,
                RowCount = 1,
                BackColor = SurfaceBg,
                Margin = Padding.Empty
            };
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(22)));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(54)));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(44)));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(78)));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(40)));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(52)));

            var icPrinter = CreateSmallIconBox(SmallIconKind.Printer);
            var lblPrinter = new Label
            {
                Text = "Máy in:",
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            cboPrinters = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                BackColor = Color.White,
                ForeColor = TextDark,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, S(3), S(6), 0)
            };
            PopulatePrinters();

            var lblPaper = new Label
            {
                Text = "Khổ:",
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, S(4), 0)
            };

            cboPaperSize = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = Color.White,
                ForeColor = PrimaryDark,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, S(3), S(6), 0)
            };
            cboPaperSize.Items.AddRange(new object[] { "A4", "80mm", "58mm" });
            cboPaperSize.SelectedIndex = 0;
            cboPaperSize.SelectedIndexChanged += (_, _) =>
            {
                _paperSize = cboPaperSize.SelectedIndex switch
                {
                    1 => ReceiptPaperSize.Thermal80mm,
                    2 => ReceiptPaperSize.Thermal58mm,
                    _ => ReceiptPaperSize.A4
                };
                UpdatePreviewPaperSize();
                pnlPaperPreview.Invalidate();
            };

            var lblCopies = new Label
            {
                Text = "Bản:",
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, S(4), 0)
            };

            nudCopies = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 99,
                Value = 1,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                TextAlign = HorizontalAlignment.Center,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, S(3), 0, 0)
            };

            tbl.Controls.Add(icPrinter, 0, 0);
            tbl.Controls.Add(lblPrinter, 1, 0);
            tbl.Controls.Add(cboPrinters, 2, 0);
            tbl.Controls.Add(lblPaper, 3, 0);
            tbl.Controls.Add(cboPaperSize, 4, 0);
            tbl.Controls.Add(lblCopies, 5, 0);
            tbl.Controls.Add(nudCopies, 6, 0);

            bar.Controls.Add(tbl);
            return bar;
        }

        private Control BuildRightPane()
        {
            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = FormBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Live paper preview
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, S(12)));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, S(44))); // 3 Bottom buttons

            var previewOuter = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(10),
                FillColor = SurfaceBg,
                BorderColor = BorderColor,
                Padding = new Padding(S(6))
            };

            pnlPreviewScroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(S(4))
            };
            pnlPaperPreview = new PaperPreviewBox
            {
                BackColor = Color.White,
                Location = Point.Empty
            };
            pnlPaperPreview.PaintPaper = DrawReceiptSheet;
            pnlPreviewScroll.Controls.Add(pnlPaperPreview);
            pnlPreviewScroll.SizeChanged += (_, _) => UpdatePreviewPaperSize();

            previewOuter.Controls.Add(pnlPreviewScroll);

            // Bottom buttons row
            var btnsRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 5,
                RowCount = 1,
                BackColor = FormBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            btnsRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            btnsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            btnsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(8)));
            btnsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            btnsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(8)));
            btnsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            btnPrint = new ActionButton
            {
                Dock = DockStyle.Fill,
                Text = "In Hóa Đơn (F5)",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                FillColor = Primary,
                HoverColor = Color.FromArgb(0, 89, 194),
                ForeColor = Color.White,
                BorderColor = Color.Transparent,
                Radius = S(8),
                IconKind = ActionIconKind.Print
            };
            btnPrint.Click += (_, _) => ExecutePrint();

            btnExportPdf = new ActionButton
            {
                Dock = DockStyle.Fill,
                Text = "Xuất PDF",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                FillColor = Color.White,
                HoverColor = Color.FromArgb(241, 245, 249),
                ForeColor = TextDark,
                BorderColor = InputBorder,
                Radius = S(8),
                IconKind = ActionIconKind.Pdf
            };
            btnExportPdf.Click += (_, _) => ExportToPdf();

            btnBack = new ActionButton
            {
                Dock = DockStyle.Fill,
                Text = "Quay Lại",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                FillColor = Color.White,
                HoverColor = Color.FromArgb(241, 245, 249),
                ForeColor = TextDark,
                BorderColor = InputBorder,
                Radius = S(8),
                IconKind = ActionIconKind.Back
            };
            btnBack.Click += (_, _) => Close();

            btnsRow.Controls.Add(btnPrint, 0, 0);
            btnsRow.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg }, 1, 0);
            btnsRow.Controls.Add(btnExportPdf, 2, 0);
            btnsRow.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg }, 3, 0);
            btnsRow.Controls.Add(btnBack, 4, 0);

            right.Controls.Add(previewOuter, 0, 0);
            right.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = FormBg }, 0, 1);
            right.Controls.Add(btnsRow, 0, 2);

            return right;
        }

        // =========================================================================
        // 2. DATA LOADING
        // =========================================================================
        private void PopulatePrinters()
        {
            cboPrinters.Items.Clear();
            string defaultPrinter = string.Empty;
            try
            {
                defaultPrinter = new PrinterSettings().PrinterName ?? string.Empty;
                foreach (string name in PrinterSettings.InstalledPrinters)
                    cboPrinters.Items.Add(name);
            }
            catch { }

            if (cboPrinters.Items.Count == 0)
            {
                cboPrinters.Items.Add("Microsoft Print to PDF");
                cboPrinters.SelectedIndex = 0;
                return;
            }

            int pdfIdx = -1;
            int defIdx = -1;
            for (int i = 0; i < cboPrinters.Items.Count; i++)
            {
                string item = cboPrinters.Items[i]?.ToString() ?? "";
                if (item.Equals("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase))
                    pdfIdx = i;
                if (item.Equals(defaultPrinter, StringComparison.OrdinalIgnoreCase))
                    defIdx = i;
            }

            cboPrinters.SelectedIndex = pdfIdx >= 0 ? pdfIdx : (defIdx >= 0 ? defIdx : 0);
        }

        public void SelectPaperSizeForPreview(string size)
        {
            int idx = size.ToLowerInvariant() switch
            {
                "80mm" => 1,
                "58mm" => 2,
                _ => 0
            };
            if (cboPaperSize != null && cboPaperSize.Items.Count > idx)
                cboPaperSize.SelectedIndex = idx;
        }

        public bool IsInvoiceLoaded => _invoice != null;

        private async Task LoadInvoiceAsync()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var invoiceService = scope.ServiceProvider.GetRequiredService<IInvoiceService>();

                if (_invoiceId.HasValue)
                    _invoice = await invoiceService.GetDetailAsync(_invoiceId.Value);
                else if (!string.IsNullOrWhiteSpace(_invoiceNo))
                    _invoice = await invoiceService.GetDetailByNoAsync(_invoiceNo);
                else
                {
                    var (items, _) = await invoiceService.SearchAsync(null, null, null, null, 0, 1);
                    if (items.Count > 0)
                        _invoice = await invoiceService.GetDetailAsync(items[0].Id);
                }

                if (_invoice == null)
                {
                    MessageBox.Show("Không tìm thấy dữ liệu hóa đơn để in.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Close();
                    return;
                }

                BindInvoiceData(_invoice);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi tải thông tin hóa đơn: {ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BindInvoiceData(InvoiceDetailDto inv)
        {
            bool isWalkIn = inv.CustomerId == null
                            || string.Equals(inv.CustomerPhone, "0000000000", StringComparison.Ordinal)
                            || string.Equals(inv.CustomerTierName, "Khách lẻ", StringComparison.OrdinalIgnoreCase);

            _earnedPoints = _earnedPointsOverride ?? (isWalkIn ? 0 : (int)Math.Floor(inv.TotalAmount / 100_000m));
            decimal vatAmount = GetVatAmount(inv);
            string paymentSummary = GetPaymentSummaryText(inv);

            lblInvCodeVal.Text = inv.InvoiceNo;
            lblDateVal.Text = inv.CreatedAt.ToString("dd/MM/yyyy HH:mm");
            lblStaffVal.Text = string.IsNullOrWhiteSpace(inv.CreatedByUserName) ? "Nhân viên bán hàng" : inv.CreatedByUserName;
            lblCustomerVal.Text = string.IsNullOrWhiteSpace(inv.CustomerName) ? "Khách lẻ" : inv.CustomerName;
            lblPhoneVal.Text = string.IsNullOrWhiteSpace(inv.CustomerPhone) || inv.CustomerPhone == "0000000000"
                ? "—"
                : inv.CustomerPhone;
            lblPaymentMethodVal.Text = paymentSummary;

            var (statusText, statusFg, statusBg) = GetPaymentStatusInfo(inv);
            lblPaymentStatusPill.Text = statusText;
            lblPaymentStatusPill.ForeColor = statusFg;
            lblPaymentStatusPill.BackColor = statusBg;
            lblPaymentStatusPill.PerformLayout();
            if (lblPaymentStatusPill.Parent != null)
            {
                lblPaymentStatusPill.Location = new Point(
                    Math.Max(S(160), lblPaymentStatusPill.Parent.Width - lblPaymentStatusPill.Width - S(12)),
                    (lblPaymentStatusPill.Parent.Height - lblPaymentStatusPill.Height) / 2);
            }

            lblTierBadge.Text = inv.CustomerTierName;
            lblTierBadge.TierPoints = inv.CustomerRewardPoints;
            lblTierBadge.IsWalkIn = isWalkIn;
            lblTierBadge.Visible = true;

            dgvItems.Rows.Clear();
            int stt = 1;
            foreach (var item in inv.Items)
            {
                dgvItems.Rows.Add(
                    stt++,
                    item.ProductName,
                    item.Qty.ToString(Vi),
                    item.UnitPrice.ToString("N0", Vi),
                    (item.UnitPrice * item.Qty).ToString("N0", Vi)
                );
            }
            dgvItems.ClearSelection();

            lblSubTotalVal.Text = Money(inv.SubTotal);
            lblDiscountVal.Text = inv.DiscountAmount > 0 ? $"- {Money(inv.DiscountAmount)}" : "- 0 đ";

            bool hasVat = vatAmount > 0.01m;
            lblVatCaption.Visible = hasVat;
            lblVatVal.Visible = hasVat;
            lblVatVal.Text = Money(vatAmount);
            tblPaySummary.RowStyles[2].Height = hasVat ? S(22) : 0;

            lblPayTotalVal.Text = Money(inv.TotalAmount);
            lblPointsEarnedVal.Text = _earnedPoints > 0 ? $"+{_earnedPoints:N0} điểm" : "0 điểm";
            lblPointsTotalVal.Text = isWalkIn
                ? "Khách lẻ không tích điểm"
                : $"Tổng điểm hiện tại: {inv.CustomerRewardPoints:N0} điểm";

            UpdatePreviewPaperSize();
            pnlPaperPreview.Invalidate();

            // Tải mã VietQR ngân hàng thật nếu hóa đơn có phương thức chuyển khoản
            if (IsBankTransferInvoice(inv))
                _ = LoadBankQrAsync(inv);
        }

        private static decimal GetVatAmount(InvoiceDetailDto inv)
        {
            decimal expected = inv.SubTotal - inv.DiscountAmount;
            decimal diff = inv.TotalAmount - expected;
            return diff > 1m ? diff : 0m;
        }

        private static bool IsBankTransferInvoice(InvoiceDetailDto inv)
            => inv.Payments.Any(p => p.Method == PaymentMethod.Transfer);

        private static string GetPaymentSummaryText(InvoiceDetailDto inv)
        {
            if (inv.Payments.Count == 0) return "Tiền mặt";
            return string.Join(" + ", inv.Payments.Select(p => p.MethodDisplayName).Distinct());
        }

        private static (string Text, Color Fg, Color Bg) GetPaymentStatusInfo(InvoiceDetailDto inv)
        {
            if (inv.Status == InvoiceStatus.Cancelled)
                return ("Đã hủy", DangerRed, Color.FromArgb(254, 226, 226));

            bool isPaid = inv.Status is InvoiceStatus.Paid
                or InvoiceStatus.PartiallyReturned
                or InvoiceStatus.FullyReturned;

            return isPaid
                ? ("Đã thanh toán", Color.FromArgb(21, 128, 61), Color.FromArgb(220, 252, 231))
                : ("Chưa thanh toán", Color.FromArgb(180, 83, 9), Color.FromArgb(254, 243, 199));
        }

        private async Task LoadBankQrAsync(InvoiceDetailDto inv)
        {
            try
            {
                string memo = $"TT {inv.InvoiceNo}";
                var (img, _, ok) = await _vietQrService.GenerateQrAsync(inv.TotalAmount, memo);
                if (ok && img != null && !IsDisposed)
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed) { img.Dispose(); return; }
                        _bankQrImage?.Dispose();
                        _bankQrImage = img;
                        pnlPaperPreview.Invalidate();
                    }));
                }
            }
            catch
            {
                // Khi mất mạng vẫn fallback sang QR offline tự vẽ
            }
        }

        private void UpdatePreviewPaperSize()
        {
            if (pnlPreviewScroll == null || pnlPaperPreview == null) return;
            pnlPreviewScroll.AutoScrollPosition = Point.Empty;

            int padH = pnlPreviewScroll.Padding.Horizontal;
            int padV = pnlPreviewScroll.Padding.Vertical;
            int innerW = Math.Max(S(240), pnlPreviewScroll.ClientSize.Width - padH - S(4));
            int estH = EstimateReceiptHeight(innerW, _paperSize);
            bool needVScroll = estH > pnlPreviewScroll.ClientSize.Height - padV;
            int maxPaperW = needVScroll ? Math.Max(S(220), innerW - SystemInformation.VerticalScrollBarWidth - S(4)) : innerW;
            int availH = Math.Max(S(260), pnlPreviewScroll.ClientSize.Height - padV - S(4));

            int w = _paperSize switch
            {
                ReceiptPaperSize.Thermal80mm => Math.Min(maxPaperW, S(345)),
                ReceiptPaperSize.Thermal58mm => Math.Min(maxPaperW, S(275)),
                _ => maxPaperW
            };

            int h = Math.Max(_paperSize == ReceiptPaperSize.A4 ? availH : S(380), EstimateReceiptHeight(w, _paperSize));
            pnlPaperPreview.Size = new Size(w, h);

            int usableW = pnlPreviewScroll.ClientSize.Width - (needVScroll ? SystemInformation.VerticalScrollBarWidth : 0);
            int x = Math.Max(S(4), (usableW - w) / 2);
            pnlPaperPreview.Location = new Point(x, S(4));
        }

        private int EstimateReceiptHeight(int width, ReceiptPaperSize paper)
        {
            bool hasTransfer = _invoice != null && IsBankTransferInvoice(_invoice);
            bool hasVat = _invoice != null && GetVatAmount(_invoice) > 0.01m;
            int rows = Math.Max(1, _invoice?.Items.Count ?? 4);

            if (paper != ReceiptPaperSize.A4)
            {
                float refW = paper == ReceiptPaperSize.Thermal58mm ? 240f : 310f;
                float s = width / refW;
                int baseH = 345 + (hasVat ? 16 : 0) + (hasTransfer ? 175 : 88);
                return (int)Math.Ceiling((baseH + rows * 31) * s);
            }
            else
            {
                float s = width / 460f;
                int baseH = 472 + (hasVat ? 18 : 0) + (hasTransfer ? 54 : 0);
                return (int)Math.Ceiling((baseH + rows * 25) * s);
            }
        }

        // =========================================================================
        // 3. WYSIWYG GDI+ RECEIPT PAINTER (SHARED BY PREVIEW, PRINTER & PDF)
        // =========================================================================
        private void DrawReceiptSheet(Graphics g, RectangleF bounds, bool drawDashedBorder)
        {
            if (_invoice == null) return;

            if (_paperSize != ReceiptPaperSize.A4)
                DrawThermalReceiptSheet(g, bounds, drawDashedBorder, _paperSize);
            else
                DrawA4ReceiptSheet(g, bounds, drawDashedBorder);
        }

        private void DrawA4ReceiptSheet(Graphics g, RectangleF bounds, bool drawDashedBorder)
        {
            if (_invoice == null) return;

            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float scale = bounds.Width / 460f;
            float px(float v) => v * scale;

            using var paperBg = new SolidBrush(Color.White);
            g.FillRectangle(paperBg, bounds);

            // Outer dashed border (shown in preview just like mockup)
            if (drawDashedBorder)
            {
                using var dashPen = new Pen(Color.FromArgb(148, 163, 184), Math.Max(1f, px(1.2f)))
                {
                    DashStyle = DashStyle.Dash
                };
                g.DrawRectangle(dashPen, bounds.X + px(4), bounds.Y + px(4), bounds.Width - px(8), bounds.Height - px(8));
            }

            float padX = px(18);
            float contentW = bounds.Width - padX * 2;
            float y = bounds.Y + px(14);

            bool isWalkIn = _invoice.CustomerId == null
                            || string.Equals(_invoice.CustomerPhone, "0000000000", StringComparison.Ordinal)
                            || string.Equals(_invoice.CustomerTierName, "Khách lẻ", StringComparison.OrdinalIgnoreCase);
            bool isTransfer = IsBankTransferInvoice(_invoice);
            decimal vatAmount = GetVatAmount(_invoice);
            string staffName = string.IsNullOrWhiteSpace(_invoice.CreatedByUserName) ? "Nhân viên bán hàng" : _invoice.CreatedByUserName;
            string payText = GetPaymentSummaryText(_invoice);

            // Fonts
            using var fBrand = new Font("Segoe UI", Math.Max(11f, px(17f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fTagline = new Font("Segoe UI", Math.Max(7.5f, px(10f)), FontStyle.Italic, GraphicsUnit.Pixel);
            using var fSmall = new Font("Segoe UI", Math.Max(7f, px(9.5f)), FontStyle.Regular, GraphicsUnit.Pixel);
            using var fSmallBold = new Font("Segoe UI", Math.Max(7f, px(9.5f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fTiny = new Font("Segoe UI", Math.Max(6.5f, px(8.2f)), FontStyle.Regular, GraphicsUnit.Pixel);
            using var fBanner = new Font("Segoe UI", Math.Max(10f, px(13.5f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fTableHdr = new Font("Segoe UI", Math.Max(7.5f, px(9.2f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fTableBody = new Font("Segoe UI", Math.Max(7f, px(9.2f)), FontStyle.Regular, GraphicsUnit.Pixel);
            using var fTotalBig = new Font("Segoe UI", Math.Max(10f, px(13f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fThanks = new Font("Segoe UI", Math.Max(8.5f, px(11f)), FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel);

            // 1. Store brand header (Logo + TECH STORE POS)
            float brandTextW = TextRenderer.MeasureText(g, "TECH STORE POS", fBrand, Size.Empty, TextFormatFlags.NoPadding).Width;
            float logoSize = px(32);
            float brandBlockW = logoSize + px(10) + brandTextW;
            float brandStartX = bounds.X + (bounds.Width - brandBlockW) / 2f;

            DrawBlueCartLogo(g, new RectangleF(brandStartX, y, logoSize, logoSize), Primary);
            TextRenderer.DrawText(g, "TECH STORE POS", fBrand,
                new Point((int)(brandStartX + logoSize + px(8)), (int)y),
                TextDark, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "Công nghệ trong tầm tay bạn!", fTagline,
                new Point((int)(brandStartX + logoSize + px(10)), (int)(y + px(20))),
                TextSub, TextFormatFlags.NoPadding);

            y += logoSize + px(8);

            using (var sepPen = new Pen(BorderColor, Math.Max(1f, px(0.8f))))
                g.DrawLine(sepPen, bounds.X + padX, y, bounds.Right - padX, y);
            y += px(6);

            // 2. Store contact lines
            float infoLeft = bounds.X + padX + px(4);
            DrawContactLine(g, SmallIconKind.Pin, "Địa chỉ: 123 Nguyễn Văn Cừ, Q.1, TP.HCM", infoLeft, y, contentW, px(14), fSmall);
            y += px(14);
            DrawContactLine(g, SmallIconKind.Phone, "Hotline: 1900 1234", infoLeft, y, contentW * 0.45f, px(14), fSmall);
            DrawContactLine(g, SmallIconKind.Globe, "www.techstore.vn", infoLeft + contentW * 0.46f, y, contentW * 0.52f, px(14), fSmall);
            y += px(18);

            // 3. Blue Banner "HÓA ĐƠN BÁN HÀNG"
            var bannerRect = new RectangleF(bounds.X + padX, y, contentW, px(44));
            using (var bPath = CreateRoundedRectF(bannerRect, px(7)))
            using (var bBrush = new LinearGradientBrush(bannerRect, PrimaryDark, Primary, LinearGradientMode.Horizontal))
                g.FillPath(bBrush, bPath);

            TextRenderer.DrawText(g, "HÓA ĐƠN BÁN HÀNG", fBanner,
                new Rectangle((int)bannerRect.X, (int)(bannerRect.Y + px(4)), (int)bannerRect.Width, (int)px(19)),
                Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, $"Số: {_invoice.InvoiceNo}  |  {_invoice.CreatedAt:dd/MM/yyyy HH:mm}  |  NV: {staffName}", fSmall,
                new Rectangle((int)bannerRect.X, (int)(bannerRect.Y + px(23)), (int)bannerRect.Width, (int)px(16)),
                Color.FromArgb(224, 242, 254), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            y += bannerRect.Height + px(9);

            // 4. Customer & Payment strip
            string custName = string.IsNullOrWhiteSpace(_invoice.CustomerName) ? "Khách lẻ" : _invoice.CustomerName;
            string custPhone = string.IsNullOrWhiteSpace(_invoice.CustomerPhone) || _invoice.CustomerPhone == "0000000000" ? "—" : _invoice.CustomerPhone;

            float leftColValX = bounds.X + padX + px(66);
            float rightColX = bounds.X + padX + contentW * 0.56f;
            float rightColValX = rightColX + px(62);

            TextRenderer.DrawText(g, "Khách hàng:", fSmallBold,
                new Point((int)(bounds.X + padX), (int)y), PrimaryDark, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, custName, fSmallBold,
                new Rectangle((int)leftColValX, (int)y, (int)(rightColX - leftColValX - px(4)), (int)px(15)),
                TextDark, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, "Hạng TV:", fSmallBold,
                new Point((int)rightColX, (int)y), PrimaryDark, TextFormatFlags.NoPadding);
            float tierIconSz = px(10);
            DrawDiamondOrStar(g, new RectangleF(rightColValX, y + px(2), tierIconSz, tierIconSz), Primary);
            TextRenderer.DrawText(g, _invoice.CustomerTierName, fSmallBold,
                new Point((int)(rightColValX + tierIconSz + px(4)), (int)y), TextDark, TextFormatFlags.NoPadding);

            y += px(16);
            TextRenderer.DrawText(g, "SĐT:", fSmallBold,
                new Point((int)(bounds.X + padX), (int)y), PrimaryDark, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, custPhone, fSmall,
                new Point((int)leftColValX, (int)y), TextDark, TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, "Thanh toán:", fSmallBold,
                new Point((int)rightColX, (int)y), PrimaryDark, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, payText, fSmallBold,
                new Rectangle((int)rightColValX, (int)y, (int)(bounds.Right - padX - rightColValX), (int)px(15)),
                TextDark, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            y += px(19);

            // 5. Items table (Blue header + crisp grid rows)
            float cStt = contentW * 0.08f;
            float cQty = contentW * 0.09f;
            float cPrice = contentW * 0.19f;
            float cTotal = contentW * 0.21f;
            float cName = contentW - cStt - cQty - cPrice - cTotal;
            float[] cols = { cStt, cName, cQty, cPrice, cTotal };
            string[] hdrs = { "STT", "Tên sản phẩm", "SL", "Đơn giá", "Thành tiền" };

            float hdrH = px(23);
            using (var hdrBrush = new SolidBrush(PrimaryDark))
                g.FillRectangle(hdrBrush, bounds.X + padX, y, contentW, hdrH);

            float cx = bounds.X + padX;
            for (int i = 0; i < cols.Length; i++)
            {
                var cellRect = new Rectangle((int)cx + (int)px(4), (int)y, (int)cols[i] - (int)px(8), (int)hdrH);
                var align = i == 0 || i == 2 ? TextFormatFlags.HorizontalCenter
                          : i >= 3 ? TextFormatFlags.Right
                          : TextFormatFlags.Left;
                TextRenderer.DrawText(g, hdrs[i], fTableHdr, cellRect, Color.White, align | TextFormatFlags.VerticalCenter);
                cx += cols[i];
            }
            y += hdrH;

            g.SmoothingMode = SmoothingMode.Default;
            using var gridPen = new Pen(BorderColor, Math.Max(1f, px(0.8f)));
            float rowH = px(22);
            for (int r = 0; r < _invoice.Items.Count; r++)
            {
                var item = _invoice.Items[r];
                if (r % 2 == 1)
                {
                    using var altB = new SolidBrush(Color.FromArgb(248, 250, 252));
                    g.FillRectangle(altB, bounds.X + padX, y, contentW, rowH);
                }

                string[] vals =
                {
                    (r + 1).ToString(Vi),
                    item.ProductName,
                    item.Qty.ToString(Vi),
                    item.UnitPrice.ToString("N0", Vi),
                    (item.UnitPrice * item.Qty).ToString("N0", Vi)
                };

                cx = bounds.X + padX;
                for (int i = 0; i < cols.Length; i++)
                {
                    var cellRect = new Rectangle((int)cx + (int)px(4), (int)y, (int)cols[i] - (int)px(8), (int)rowH);
                    var align = i == 0 || i == 2 ? TextFormatFlags.HorizontalCenter
                              : i >= 3 ? TextFormatFlags.Right
                              : TextFormatFlags.Left;
                    TextRenderer.DrawText(g, vals[i], fTableBody, cellRect, TextDark,
                        align | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    g.DrawLine(gridPen, cx, y, cx, y + rowH);
                    cx += cols[i];
                }
                g.DrawLine(gridPen, bounds.X + padX + contentW, y, bounds.X + padX + contentW, y + rowH);
                g.DrawLine(gridPen, bounds.X + padX, y + rowH, bounds.X + padX + contentW, y + rowH);
                y += rowH;
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;

            y += px(9);

            // 6. Totals block (right aligned + light-blue rounded pill)
            float sumLabelX = bounds.X + padX + contentW * 0.48f;
            float sumRight = bounds.X + padX + contentW;

            TextRenderer.DrawText(g, "Tạm tính:", fSmall, new Point((int)sumLabelX, (int)y), TextDark, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Money(_invoice.SubTotal), fSmallBold,
                new Rectangle((int)sumLabelX, (int)y, (int)(sumRight - sumLabelX), (int)px(15)),
                TextDark, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            y += px(16);

            string discStr = _invoice.DiscountAmount > 0 ? $"- {Money(_invoice.DiscountAmount)}" : "0 đ";
            TextRenderer.DrawText(g, "Giảm giá:", fSmall, new Point((int)sumLabelX, (int)y), TextDark, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, discStr, fSmall,
                new Rectangle((int)sumLabelX, (int)y, (int)(sumRight - sumLabelX), (int)px(15)),
                _invoice.DiscountAmount > 0 ? DangerRed : TextDark, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            y += px(16);

            if (vatAmount > 0.01m)
            {
                TextRenderer.DrawText(g, "VAT:", fSmall, new Point((int)sumLabelX, (int)y), TextDark, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, Money(vatAmount), fSmall,
                    new Rectangle((int)sumLabelX, (int)y, (int)(sumRight - sumLabelX), (int)px(15)),
                    TextDark, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                y += px(16);
            }

            var totalPill = new RectangleF(bounds.X + padX + contentW * 0.40f, y, contentW * 0.60f, px(28));
            using (var tpPath = CreateRoundedRectF(totalPill, px(6)))
            using (var tpBg = new SolidBrush(PrimarySoft))
                g.FillPath(tpBg, tpPath);
            TextRenderer.DrawText(g, "Tổng thanh toán:", fSmallBold,
                new Rectangle((int)(totalPill.X + px(10)), (int)totalPill.Y, (int)(totalPill.Width * 0.48f), (int)totalPill.Height),
                PrimaryDark, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Money(_invoice.TotalAmount), fTotalBig,
                new Rectangle((int)totalPill.X, (int)totalPill.Y, (int)(totalPill.Width - px(10)), (int)totalPill.Height),
                TextDark, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            y += totalPill.Height + px(10);

            // 7. Warranty & Return Policy box
            var policyRect = new RectangleF(bounds.X + padX, y, contentW, px(36));
            using (var polPath = CreateRoundedRectF(policyRect, px(6)))
            using (var polBg = new SolidBrush(Color.FromArgb(248, 250, 252)))
            using (var polPen = new Pen(BorderColor, Math.Max(1f, px(0.8f))))
            {
                g.FillPath(polBg, polPath);
                g.DrawPath(polPen, polPath);
            }
            TextRenderer.DrawText(g, "Chính sách bảo hành & đổi trả:", fSmallBold,
                new Point((int)(policyRect.X + px(8)), (int)(policyRect.Y + px(4))), PrimaryDark,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            string policyLine = "Bảo hành chính hãng theo tem & SĐT. Đổi trả trong 07 ngày với sản phẩm còn nguyên tem/hộp.";
            TextRenderer.DrawText(g, policyLine, fTiny,
                new Rectangle((int)(policyRect.X + px(8)), (int)(policyRect.Y + px(18)), (int)(policyRect.Width - px(16)), (int)px(14)),
                TextSub, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            y += policyRect.Height + px(10);

            // 8. Footer: Bank QR (if Transfer) or Invoice QR + Points + Tier Pill
            if (isTransfer)
            {
                var bankBox = new RectangleF(bounds.X + padX, y, contentW, px(102));
                using (var bkPath = CreateRoundedRectF(bankBox, px(7)))
                using (var bkBg = new SolidBrush(Color.FromArgb(240, 249, 255)))
                using (var bkPen = new Pen(Color.FromArgb(186, 230, 253), Math.Max(1f, px(1f))))
                {
                    g.FillPath(bkBg, bkPath);
                    g.DrawPath(bkPen, bkPath);
                }

                float qrSz = px(82);
                var qrRect = new RectangleF(bankBox.X + px(10), bankBox.Y + px(10), qrSz, qrSz);
                if (_bankQrImage != null)
                    g.DrawImage(_bankQrImage, qrRect);
                else
                    InvoiceQrHelper.DrawQr(g, qrRect, $"VIETQR|{_vietQrService.Config.BankBin}|{_vietQrService.Config.AccountNumber}|{(long)_invoice.TotalAmount}|TT {_invoice.InvoiceNo}", TextDark, Color.White);

                float tx = qrRect.Right + px(12);
                float tw = bankBox.Right - tx - px(10);
                TextRenderer.DrawText(g, "QR THANH TOÁN NGÂN HÀNG (VietQR)", fSmallBold,
                    new Rectangle((int)tx, (int)(bankBox.Y + px(7)), (int)tw, (int)px(15)), PrimaryDark,
                    TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, $"Ngân hàng: {_vietQrService.Config.BankName}", fSmall,
                    new Rectangle((int)tx, (int)(bankBox.Y + px(23)), (int)tw, (int)px(14)), TextDark,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, $"Số TK: {_vietQrService.Config.AccountNumber}", fSmallBold,
                    new Rectangle((int)tx, (int)(bankBox.Y + px(38)), (int)tw, (int)px(14)), TextDark,
                    TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, $"Chủ TK: {_vietQrService.Config.AccountName}", fSmall,
                    new Rectangle((int)tx, (int)(bankBox.Y + px(53)), (int)tw, (int)px(14)), TextDark,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, $"Số tiền: {Money(_invoice.TotalAmount)}", fSmallBold,
                    new Rectangle((int)tx, (int)(bankBox.Y + px(68)), (int)tw, (int)px(15)), Primary,
                    TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, $"Nội dung CK: TT {_invoice.InvoiceNo}", fTiny,
                    new Rectangle((int)tx, (int)(bankBox.Y + px(83)), (int)tw, (int)px(14)), TextSub,
                    TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                y += bankBox.Height + px(8);

                var (stText, stFg, stBg) = GetPaymentStatusInfo(_invoice);
                var stPill = new RectangleF(bounds.X + padX + (contentW - px(140)) / 2f, y, px(140), px(20));
                using (var sp = CreateRoundedRectF(stPill, px(10)))
                using (var sb = new SolidBrush(stBg))
                    g.FillPath(sb, sp);
                TextRenderer.DrawText(g, $"Trạng thái: {stText}", fTiny,
                    Rectangle.Round(stPill), stFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                y += stPill.Height + px(6);
            }
            else
            {
                float qrSz = px(66);
                string qrPayload = $"{_invoice.InvoiceNo}|{Math.Round(_invoice.TotalAmount, 0)}|{_invoice.CreatedAt:yyyyMMddHHmm}";
                InvoiceQrHelper.DrawQr(g, new RectangleF(bounds.X + padX, y, qrSz, qrSz), qrPayload, TextDark, Color.White);

                float midX = bounds.X + padX + qrSz + px(14);
                float starSz = px(11);
                DrawStarGlyph(g, new RectangleF(midX, y + px(2), starSz, starSz), Color.FromArgb(234, 179, 8));
                TextRenderer.DrawText(g, "Điểm tích lũy:", fSmallBold,
                    new Point((int)(midX + starSz + px(4)), (int)(y + px(1))), TextDark, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, _earnedPoints > 0 ? $"+{_earnedPoints:N0} điểm" : "0 điểm",
                    fTotalBig, new Point((int)midX, (int)(y + px(17))), GreenText, TextFormatFlags.NoPadding);
                string totalPtsNote = isWalkIn
                    ? "Khách lẻ không tích điểm"
                    : $"Tổng điểm hiện tại: {_invoice.CustomerRewardPoints:N0} điểm";
                TextRenderer.DrawText(g, totalPtsNote, fTiny,
                    new Point((int)midX, (int)(y + px(36))), TextSub, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, "(100.000đ = 1 điểm)", fTiny,
                    new Point((int)midX, (int)(y + px(50))), TextMuted, TextFormatFlags.NoPadding);

                // Status badge + Member Tier Pill stacked cleanly on right
                var (stText, stFg, stBg) = GetPaymentStatusInfo(_invoice);
                float pillW = px(118), pillH = px(42);
                var stPill = new RectangleF(bounds.Right - padX - pillW, y + px(1), pillW, px(18));
                using (var sp = CreateRoundedRectF(stPill, px(9)))
                using (var sb = new SolidBrush(stBg))
                    g.FillPath(sb, sp);
                TextRenderer.DrawText(g, stText, fTiny, Rectangle.Round(stPill), stFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                var tierPill = new RectangleF(bounds.Right - padX - pillW, y + px(23), pillW, pillH);
                using (var pillPath = CreateRoundedRectF(tierPill, px(8)))
                using (var pillBrush = new LinearGradientBrush(tierPill, NavyBadge, Primary, LinearGradientMode.Horizontal))
                    g.FillPath(pillBrush, pillPath);

                float crownSz = px(12);
                DrawCrownGlyph(g, new RectangleF(tierPill.X + px(10), tierPill.Y + px(6), crownSz, crownSz), Color.FromArgb(250, 204, 21));
                TextRenderer.DrawText(g, "Hạng thành viên", fSmall,
                    new Rectangle((int)(tierPill.X + px(24)), (int)(tierPill.Y + px(4)), (int)(pillW - px(28)), (int)px(15)),
                    Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, _invoice.CustomerTierName, fSmallBold,
                    new Rectangle((int)tierPill.X, (int)(tierPill.Y + px(20)), (int)pillW, (int)px(18)),
                    Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                y += qrSz + px(10);
            }

            if (isTransfer)
            {
                // Compact points & tier strip under bank QR box
                string ptsText = isWalkIn
                    ? "Điểm tích lũy: Khách lẻ (0 điểm)"
                    : $"Điểm nhận: +{_earnedPoints:N0} điểm  |  Tổng điểm: {_invoice.CustomerRewardPoints:N0} điểm  |  Hạng: {_invoice.CustomerTierName}";
                TextRenderer.DrawText(g, ptsText, fTiny,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(14)),
                    GreenText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                y += px(18);
            }

            // 9. Thank-you message
            string thanksText = "Cảm ơn quý khách đã mua hàng!";
            int thanksW = TextRenderer.MeasureText(g, thanksText, fThanks, Size.Empty, TextFormatFlags.NoPadding).Width;
            float giftSz = px(13);
            float thanksStartX = bounds.X + (bounds.Width - (giftSz + px(5) + thanksW)) / 2f;
            DrawGiftIcon(g, new RectangleF(thanksStartX, y + px(1), giftSz, giftSz), PrimaryDark);
            TextRenderer.DrawText(g, thanksText, fThanks,
                new Point((int)(thanksStartX + giftSz + px(5)), (int)y), PrimaryDark, TextFormatFlags.NoPadding);
            y += px(16);
            TextRenderer.DrawText(g, "Hẹn gặp lại quý khách!", fTagline,
                new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(14)),
                TextSub, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void DrawThermalReceiptSheet(Graphics g, RectangleF bounds, bool drawDashedBorder, ReceiptPaperSize paper)
        {
            if (_invoice == null) return;

            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float refW = paper == ReceiptPaperSize.Thermal58mm ? 240f : 310f;
            float scale = bounds.Width / refW;
            float px(float v) => v * scale;

            using var paperBg = new SolidBrush(Color.White);
            g.FillRectangle(paperBg, bounds);

            if (drawDashedBorder)
            {
                using var borderPen = new Pen(Color.FromArgb(148, 163, 184), Math.Max(1f, px(1f))) { DashStyle = DashStyle.Dash };
                g.DrawRectangle(borderPen, bounds.X + px(2), bounds.Y + px(2), bounds.Width - px(4), bounds.Height - px(4));
            }

            float padX = px(12);
            float contentW = bounds.Width - padX * 2;
            float y = bounds.Y + px(12);

            bool isWalkIn = _invoice.CustomerId == null
                            || string.Equals(_invoice.CustomerPhone, "0000000000", StringComparison.Ordinal)
                            || string.Equals(_invoice.CustomerTierName, "Khách lẻ", StringComparison.OrdinalIgnoreCase);
            bool isTransfer = IsBankTransferInvoice(_invoice);
            decimal vatAmount = GetVatAmount(_invoice);
            string staffName = string.IsNullOrWhiteSpace(_invoice.CreatedByUserName) ? "Nhân viên" : _invoice.CreatedByUserName;
            string custName = string.IsNullOrWhiteSpace(_invoice.CustomerName) ? "Khách lẻ" : _invoice.CustomerName;
            string custPhone = string.IsNullOrWhiteSpace(_invoice.CustomerPhone) || _invoice.CustomerPhone == "0000000000" ? "—" : _invoice.CustomerPhone;
            string payText = GetPaymentSummaryText(_invoice);

            using var fBrand = new Font("Segoe UI", Math.Max(9.5f, px(14f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fTitle = new Font("Segoe UI", Math.Max(8.5f, px(11.5f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fBody = new Font("Segoe UI", Math.Max(7f, px(9.2f)), FontStyle.Regular, GraphicsUnit.Pixel);
            using var fBold = new Font("Segoe UI", Math.Max(7f, px(9.2f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fTotal = new Font("Segoe UI", Math.Max(9f, px(12.5f)), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fSmall = new Font("Segoe UI", Math.Max(6.5f, px(8.2f)), FontStyle.Regular, GraphicsUnit.Pixel);
            using var dashPen = new Pen(Color.FromArgb(148, 163, 184), Math.Max(0.8f, px(0.8f))) { DashStyle = DashStyle.Dash };

            // Centered logo + brand
            float logoSz = px(20);
            DrawBlueCartLogo(g, new RectangleF(bounds.X + (bounds.Width - logoSz) / 2f, y, logoSz, logoSz), Primary);
            y += logoSz + px(4);
            TextRenderer.DrawText(g, "TECH STORE POS", fBrand,
                new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(18)), TextDark,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            y += px(18);
            TextRenderer.DrawText(g, "123 Nguyễn Văn Cừ, Q.1, TP.HCM", fSmall,
                new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(12)), TextSub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            y += px(12);
            TextRenderer.DrawText(g, "Hotline: 1900 1234", fSmall,
                new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(12)), TextSub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            y += px(15);

            g.DrawLine(dashPen, bounds.X + padX, y, bounds.Right - padX, y);
            y += px(6);

            TextRenderer.DrawText(g, "HÓA ĐƠN BÁN HÀNG", fTitle,
                new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(16)), PrimaryDark,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            y += px(18);

            // Metadata
            void DrawMeta(string k, string v)
            {
                TextRenderer.DrawText(g, k, fSmall, new Point((int)(bounds.X + padX), (int)y), TextSub, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, v, fBold,
                    new Rectangle((int)(bounds.X + padX + contentW * 0.36f), (int)y, (int)(contentW * 0.64f), (int)px(13)),
                    TextDark, TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                y += px(14);
            }

            DrawMeta("Số HĐ:", _invoice.InvoiceNo);
            DrawMeta("Ngày:", _invoice.CreatedAt.ToString("dd/MM/yyyy HH:mm"));
            DrawMeta("Thu ngân:", staffName);
            DrawMeta("Khách hàng:", custName);
            if (custPhone != "—") DrawMeta("SĐT:", custPhone);
            DrawMeta("Thanh toán:", payText);
            DrawMeta("Trạng thái:", GetPaymentStatusInfo(_invoice).Text);

            y += px(2);
            g.DrawLine(dashPen, bounds.X + padX, y, bounds.Right - padX, y);
            y += px(6);

            // Items
            foreach (var item in _invoice.Items)
            {
                TextRenderer.DrawText(g, item.ProductName, fBold,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(13)),
                    TextDark, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                y += px(13);

                string qtyPrice = $"{item.Qty} x {item.UnitPrice.ToString("N0", Vi)}";
                string lineTot = (item.Qty * item.UnitPrice).ToString("N0", Vi) + " đ";
                TextRenderer.DrawText(g, qtyPrice, fSmall, new Point((int)(bounds.X + padX), (int)y), TextSub, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, lineTot, fBody,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(13)),
                    TextDark, TextFormatFlags.Right | TextFormatFlags.NoPadding);
                y += px(15);
            }

            y += px(2);
            g.DrawLine(dashPen, bounds.X + padX, y, bounds.Right - padX, y);
            y += px(6);

            // Totals
            void DrawSum(string k, string v, Color fg, Font f, float rh)
            {
                TextRenderer.DrawText(g, k, f, new Point((int)(bounds.X + padX), (int)y), TextDark, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, v, f,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)rh),
                    fg, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                y += rh;
            }

            DrawSum("Tạm tính:", Money(_invoice.SubTotal), TextDark, fBody, px(15));
            DrawSum("Giảm giá:", _invoice.DiscountAmount > 0 ? $"- {Money(_invoice.DiscountAmount)}" : "0 đ",
                _invoice.DiscountAmount > 0 ? DangerRed : TextDark, fBody, px(15));
            if (vatAmount > 0.01m)
                DrawSum("VAT:", Money(vatAmount), TextDark, fBody, px(15));

            var totBox = new RectangleF(bounds.X + padX, y + px(2), contentW, px(24));
            using (var tp = CreateRoundedRectF(totBox, px(4)))
            using (var tb = new SolidBrush(PrimarySoft))
                g.FillPath(tb, tp);
            TextRenderer.DrawText(g, "TỔNG:", fBold,
                new Rectangle((int)(totBox.X + px(6)), (int)totBox.Y, (int)(totBox.Width * 0.4f), (int)totBox.Height),
                PrimaryDark, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Money(_invoice.TotalAmount), fTotal,
                new Rectangle((int)totBox.X, (int)totBox.Y, (int)(totBox.Width - px(6)), (int)totBox.Height),
                TextDark, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            y += totBox.Height + px(8);

            // Points
            if (!isWalkIn)
            {
                string ptsLine = $"Điểm cộng: +{_earnedPoints:N0} | Tổng: {_invoice.CustomerRewardPoints:N0} ({_invoice.CustomerTierName})";
                TextRenderer.DrawText(g, ptsLine, fSmall,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(13)),
                    GreenText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                y += px(15);
            }

            // QR centered
            float qrSz = px(isTransfer ? 78 : 60);
            var qrRect = new RectangleF(bounds.X + (bounds.Width - qrSz) / 2f, y, qrSz, qrSz);
            if (isTransfer)
            {
                if (_bankQrImage != null)
                    g.DrawImage(_bankQrImage, qrRect);
                else
                    InvoiceQrHelper.DrawQr(g, qrRect, $"VIETQR|{_vietQrService.Config.BankBin}|{_vietQrService.Config.AccountNumber}|{(long)_invoice.TotalAmount}|TT {_invoice.InvoiceNo}", TextDark, Color.White);
                y += qrSz + px(5);
                TextRenderer.DrawText(g, $"{_vietQrService.Config.BankName}", fBold,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(13)),
                    PrimaryDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                y += px(13);
                TextRenderer.DrawText(g, $"STK: {_vietQrService.Config.AccountNumber}", fSmall,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(12)),
                    TextDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                y += px(12);
                TextRenderer.DrawText(g, $"Chủ TK: {_vietQrService.Config.AccountName}", fSmall,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(12)),
                    TextDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                y += px(12);
                TextRenderer.DrawText(g, $"Số tiền: {Money(_invoice.TotalAmount)}", fBold,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(13)),
                    Primary, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                y += px(13);
                TextRenderer.DrawText(g, $"ND: TT {_invoice.InvoiceNo}", fSmall,
                    new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(12)),
                    TextSub, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                y += px(14);
            }
            else
            {
                string qrPayload = $"{_invoice.InvoiceNo}|{Math.Round(_invoice.TotalAmount, 0)}|{_invoice.CreatedAt:yyyyMMddHHmm}";
                InvoiceQrHelper.DrawQr(g, qrRect, qrPayload, TextDark, Color.White);
                y += qrSz + px(4);
            }

            // Policy & thanks
            TextRenderer.DrawText(g, "Đổi trả 07 ngày (còn nguyên tem/hộp).", fSmall,
                new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(12)),
                TextSub, TextFormatFlags.HorizontalCenter);
            y += px(14);
            TextRenderer.DrawText(g, "Cảm ơn quý khách!", fBold,
                new Rectangle((int)(bounds.X + padX), (int)y, (int)contentW, (int)px(14)),
                PrimaryDark, TextFormatFlags.HorizontalCenter);
        }

        // =========================================================================
        // 4. REAL PRINT & PDF EXPORT
        // =========================================================================
        private void ExecutePrint()
        {
            if (_invoice == null) return;

            try
            {
                using var doc = new PrintDocument();
                string selectedPrinter = cboPrinters.SelectedItem?.ToString() ?? "";
                if (!string.IsNullOrWhiteSpace(selectedPrinter))
                    doc.PrinterSettings.PrinterName = selectedPrinter;

                doc.PrinterSettings.Copies = (short)nudCopies.Value;
                doc.DocumentName = $"HoaDon_{_invoice.InvoiceNo}_{_paperSize}";

                if (_paperSize == ReceiptPaperSize.A4)
                {
                    doc.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
                    doc.DefaultPageSettings.Margins = new Margins(36, 36, 36, 36);
                }
                else
                {
                    int paperW = _paperSize == ReceiptPaperSize.Thermal58mm ? 228 : 315; // hundredths of inch (58mm / 80mm)
                    int drawPxW = _paperSize == ReceiptPaperSize.Thermal58mm ? 240 : 310;
                    int estPxH = EstimateReceiptHeight(drawPxW, _paperSize);
                    int paperH = Math.Max(320, (int)Math.Ceiling(estPxH * (paperW / (double)drawPxW)) + 40);
                    doc.DefaultPageSettings.PaperSize = new PaperSize(_paperSize == ReceiptPaperSize.Thermal58mm ? "Thermal 58mm" : "Thermal 80mm", paperW, paperH);
                    doc.DefaultPageSettings.Margins = new Margins(6, 6, 6, 6);
                }

                doc.PrintPage += (_, e) =>
                {
                    if (e.Graphics == null) return;
                    var marginBounds = e.MarginBounds;

                    if (_paperSize == ReceiptPaperSize.A4)
                    {
                        float w = Math.Min(marginBounds.Width, 580f);
                        float h = EstimateReceiptHeight((int)w, ReceiptPaperSize.A4);
                        var rect = new RectangleF(
                            marginBounds.X + (marginBounds.Width - w) / 2f,
                            marginBounds.Y,
                            w,
                            Math.Min(marginBounds.Height, h));
                        DrawReceiptSheet(e.Graphics, rect, drawDashedBorder: false);
                    }
                    else
                    {
                        float w = Math.Max(180f, marginBounds.Width);
                        float h = EstimateReceiptHeight((int)w, _paperSize);
                        var rect = new RectangleF(marginBounds.X, marginBounds.Y, w, h);
                        DrawReceiptSheet(e.Graphics, rect, drawDashedBorder: false);
                    }

                    e.HasMorePages = false;
                };

                doc.Print();

                if (!selectedPrinter.Contains("PDF", StringComparison.OrdinalIgnoreCase))
                {
                    string sizeText = _paperSize switch
                    {
                        ReceiptPaperSize.Thermal80mm => "80mm",
                        ReceiptPaperSize.Thermal58mm => "58mm",
                        _ => "A4"
                    };
                    MessageBox.Show($"Đã gửi lệnh in {_invoice.InvoiceNo} (khổ {sizeText}, {nudCopies.Value} bản) tới máy in \"{selectedPrinter}\".",
                        "In hóa đơn", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể in hóa đơn: {ex.Message}", "Lỗi in ấn",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportToPdf()
        {
            if (_invoice == null) return;

            using var sfd = new SaveFileDialog
            {
                Title = "Xuất hóa đơn PDF",
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = $"{_invoice.InvoiceNo}.pdf"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                ExportReceiptToPdfFile(sfd.FileName);

                var openAsk = MessageBox.Show(
                    $"Đã xuất hóa đơn PDF thành công tại:\n{sfd.FileName}\n\nBạn có muốn mở file PDF vừa xuất không?",
                    "Xuất PDF thành công",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (openAsk == DialogResult.Yes)
                {
                    Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi xuất PDF: {ex.Message}", "Lỗi xuất PDF",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void ExportReceiptToPdfFile(string filePath)
        {
            if (_invoice == null)
                throw new InvalidOperationException("Chưa có dữ liệu hóa đơn.");

            // Render crisp 3x high-resolution receipt bitmap matching the selected paper size (A4 / 80mm / 58mm)
            int bmpW = _paperSize switch
            {
                ReceiptPaperSize.Thermal58mm => 720,
                ReceiptPaperSize.Thermal80mm => 930,
                _ => 1380
            };
            int bmpH = Math.Max(_paperSize == ReceiptPaperSize.A4 ? 1550 : 960, EstimateReceiptHeight(bmpW, _paperSize) + 40);
            using var bmp = new Bitmap(bmpW, bmpH);
            bmp.SetResolution(300, 300);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                DrawReceiptSheet(g, new RectangleF(0, 0, bmpW, bmpH), drawDashedBorder: false);
            }

            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            byte[] pngBytes = ms.ToArray();

            var doc = new PdfDocument();
            doc.Info.Title = $"Hóa đơn {_invoice.InvoiceNo} - Tech Store POS";
            var page = doc.AddPage();

            using var xImg = XImage.FromStream(() => new MemoryStream(pngBytes));

            if (_paperSize == ReceiptPaperSize.A4)
            {
                page.Size = PageSize.A4;
                page.Orientation = PageOrientation.Portrait;
                using var gfx = XGraphics.FromPdfPage(page);
                double margin = 36;
                double maxW = page.Width - margin * 2;
                double maxH = page.Height - margin * 2;
                double ratio = Math.Min(maxW / bmpW, maxH / bmpH);
                double drawW = bmpW * ratio;
                double drawH = bmpH * ratio;
                double drawX = (page.Width - drawW) / 2.0;
                gfx.DrawImage(xImg, drawX, margin, drawW, drawH);
            }
            else
            {
                double mmWidth = _paperSize == ReceiptPaperSize.Thermal58mm ? 58 : 80;
                double ptWidth = XUnit.FromMillimeter(mmWidth).Point;
                double margin = XUnit.FromMillimeter(2).Point;
                double drawW = ptWidth - margin * 2;
                double drawH = drawW * (bmpH / (double)bmpW);
                page.Width = XUnit.FromPoint(ptWidth);
                page.Height = XUnit.FromPoint(drawH + margin * 2);
                using var gfx = XGraphics.FromPdfPage(page);
                gfx.DrawImage(xImg, margin, margin, drawW, drawH);
            }

            doc.Save(filePath);
        }

        // =========================================================================
        // 5. GRID & CUSTOM PAINT HELPERS
        // =========================================================================
        private void DgvItems_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.ColumnIndex < 0) return;

            var g = e.Graphics!;
            g.SmoothingMode = SmoothingMode.Default;

            if (e.RowIndex == -1)
            {
                using (var bg = new SolidBrush(Color.FromArgb(248, 250, 252)))
                    g.FillRectangle(bg, e.CellBounds);

                var hStyle = e.CellStyle ?? dgvItems.ColumnHeadersDefaultCellStyle;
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

                TextRenderer.DrawText(g, e.FormattedValue?.ToString() ?? "", hStyle.Font ?? Font, hRect, hStyle.ForeColor, hFlags);
                using var p = new Pen(BorderColor, 1);
                g.DrawLine(p, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);
                e.Handled = true;
                return;
            }

            if (e.RowIndex < 0) return;

            bool isSelected = (e.State & DataGridViewElementStates.Selected) != 0;
            Color bgCol = isSelected ? Color.FromArgb(239, 246, 255) : (e.RowIndex % 2 == 1 ? Color.FromArgb(248, 250, 252) : Color.White);
            using (var bg = new SolidBrush(bgCol))
                g.FillRectangle(bg, e.CellBounds);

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

            TextRenderer.DrawText(g, e.FormattedValue?.ToString() ?? "", style.Font ?? Font, textRect, TextDark, flags);
            using (var p = new Pen(BorderColor, 1))
                g.DrawLine(p, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);
            e.Handled = true;
        }

        private Label CreateFieldLabel(string text) => new()
        {
            Text = text,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
            ForeColor = TextSub,
            BackColor = SurfaceBg,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        private Label CreateIconValueLabel(SmallIconKind icon, out Control rowPanel)
        {
            var pnl = new Panel { Dock = DockStyle.Fill, BackColor = SurfaceBg, Margin = Padding.Empty };
            var ic = CreateSmallIconBox(icon);
            ic.Dock = DockStyle.Left;
            var lbl = new Label
            {
                Text = "—",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                ForeColor = TextDark,
                BackColor = SurfaceBg,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(S(4), 0, 0, 0)
            };
            pnl.Controls.Add(lbl);
            pnl.Controls.Add(ic);
            rowPanel = pnl;
            return lbl;
        }

        private Panel CreateSmallIconBox(SmallIconKind kind)
        {
            var p = new Panel { Size = new Size(S(20), S(26)), BackColor = SurfaceBg, Margin = Padding.Empty };
            p.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int sz = S(14);
                var r = new RectangleF((p.Width - sz) / 2f, (p.Height - sz) / 2f, sz, sz);
                DrawSmallIcon(e.Graphics, kind, r, Primary);
            };
            return p;
        }

        private static void DrawContactLine(Graphics g, SmallIconKind kind, string text, float x, float y, float w, float h, Font f)
        {
            float sz = Math.Min(12f, h * 0.78f);
            DrawSmallIcon(g, kind, new RectangleF(x, y + (h - sz) / 2f, sz, sz), PrimaryDark);
            TextRenderer.DrawText(g, text, f,
                new Rectangle((int)(x + sz + 6), (int)y, (int)(w - sz - 8), (int)h),
                TextDark, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private static void DrawSmallIcon(Graphics g, SmallIconKind kind, RectangleF r, Color color)
        {
            using var pen = new Pen(color, Math.Max(1.2f, r.Width * 0.11f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var brush = new SolidBrush(color);

            switch (kind)
            {
                case SmallIconKind.Calendar:
                    g.DrawRectangle(pen, r.X + 1, r.Y + r.Height * 0.18f, r.Width - 2, r.Height * 0.72f);
                    g.DrawLine(pen, r.X + 1, r.Y + r.Height * 0.42f, r.Right - 1, r.Y + r.Height * 0.42f);
                    g.DrawLine(pen, r.X + r.Width * 0.30f, r.Y + 1, r.X + r.Width * 0.30f, r.Y + r.Height * 0.25f);
                    g.DrawLine(pen, r.X + r.Width * 0.70f, r.Y + 1, r.X + r.Width * 0.70f, r.Y + r.Height * 0.25f);
                    break;
                case SmallIconKind.User:
                    g.FillEllipse(brush, r.X + r.Width * 0.28f, r.Y + r.Height * 0.08f, r.Width * 0.44f, r.Height * 0.44f);
                    g.FillPie(brush, r.X + r.Width * 0.10f, r.Y + r.Height * 0.52f, r.Width * 0.80f, r.Height * 0.65f, 180, 180);
                    break;
                case SmallIconKind.Phone:
                    g.DrawArc(pen, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4, 15, 230);
                    g.FillEllipse(brush, r.X + 1, r.Y + r.Height * 0.18f, r.Width * 0.28f, r.Height * 0.28f);
                    g.FillEllipse(brush, r.X + r.Width * 0.56f, r.Y + r.Height * 0.62f, r.Width * 0.28f, r.Height * 0.28f);
                    break;
                case SmallIconKind.Pin:
                    g.FillEllipse(brush, r.X + r.Width * 0.2f, r.Y + r.Height * 0.05f, r.Width * 0.6f, r.Height * 0.6f);
                    g.FillPolygon(brush, new[]
                    {
                        new PointF(r.X + r.Width * 0.25f, r.Y + r.Height * 0.45f),
                        new PointF(r.X + r.Width * 0.75f, r.Y + r.Height * 0.45f),
                        new PointF(r.X + r.Width * 0.50f, r.Bottom - 1)
                    });
                    using (var white = new SolidBrush(Color.White))
                        g.FillEllipse(white, r.X + r.Width * 0.38f, r.Y + r.Height * 0.22f, r.Width * 0.24f, r.Height * 0.24f);
                    break;
                case SmallIconKind.Globe:
                    g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                    g.DrawLine(pen, r.X + 1, r.Y + r.Height / 2f, r.Right - 1, r.Y + r.Height / 2f);
                    g.DrawEllipse(pen, r.X + r.Width * 0.28f, r.Y + 1, r.Width * 0.44f, r.Height - 2);
                    break;
                case SmallIconKind.Printer:
                    g.DrawRectangle(pen, r.X + r.Width * 0.2f, r.Y + 1, r.Width * 0.6f, r.Height * 0.30f);
                    g.DrawRectangle(pen, r.X + 1, r.Y + r.Height * 0.30f, r.Width - 2, r.Height * 0.42f);
                    g.DrawRectangle(pen, r.X + r.Width * 0.24f, r.Y + r.Height * 0.56f, r.Width * 0.52f, r.Height * 0.38f);
                    break;
            }
        }

        private static void DrawBlueCartLogo(Graphics g, RectangleF r, Color color)
        {
            using var pen = new Pen(color, Math.Max(2f, r.Width * 0.085f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(pen, new[]
            {
                new PointF(r.X + r.Width * 0.08f, r.Y + r.Height * 0.16f),
                new PointF(r.X + r.Width * 0.26f, r.Y + r.Height * 0.16f),
                new PointF(r.X + r.Width * 0.38f, r.Y + r.Height * 0.66f),
                new PointF(r.X + r.Width * 0.86f, r.Y + r.Height * 0.66f),
                new PointF(r.X + r.Width * 0.94f, r.Y + r.Height * 0.30f),
                new PointF(r.X + r.Width * 0.30f, r.Y + r.Height * 0.30f)
            });
            using var b = new SolidBrush(color);
            float ws = r.Width * 0.15f;
            g.FillEllipse(b, r.X + r.Width * 0.38f, r.Y + r.Height * 0.76f, ws, ws);
            g.FillEllipse(b, r.X + r.Width * 0.74f, r.Y + r.Height * 0.76f, ws, ws);
        }

        private static void DrawGiftIcon(Graphics g, RectangleF r, Color color)
        {
            using var pen = new Pen(color, Math.Max(1.2f, r.Width * 0.1f));
            g.DrawRectangle(pen, r.X + r.Width * 0.12f, r.Y + r.Height * 0.32f, r.Width * 0.76f, r.Height * 0.60f);
            g.DrawRectangle(pen, r.X + 1, r.Y + r.Height * 0.22f, r.Width - 2, r.Height * 0.20f);
            g.DrawLine(pen, r.X + r.Width / 2f, r.Y + r.Height * 0.22f, r.X + r.Width / 2f, r.Y + r.Height * 0.92f);
        }

        private static void DrawDiamondOrStar(Graphics g, RectangleF r, Color color)
        {
            using var b = new SolidBrush(color);
            g.FillPolygon(b, new[]
            {
                new PointF(r.X + r.Width / 2f, r.Y),
                new PointF(r.Right, r.Y + r.Height * 0.42f),
                new PointF(r.X + r.Width / 2f, r.Bottom),
                new PointF(r.X, r.Y + r.Height * 0.42f)
            });
        }

        private static void DrawStarGlyph(Graphics g, RectangleF r, Color color)
        {
            PointF[] pts = new PointF[10];
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float outer = Math.Min(r.Width, r.Height) * 0.48f;
            float inner = outer * 0.45f;
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5;
                float rad = i % 2 == 0 ? outer : inner;
                pts[i] = new PointF(cx + (float)Math.Cos(a) * rad, cy + (float)Math.Sin(a) * rad);
            }
            using var b = new SolidBrush(color);
            g.FillPolygon(b, pts);
        }

        private static void DrawCrownGlyph(Graphics g, RectangleF r, Color color)
        {
            using var b = new SolidBrush(color);
            g.FillPolygon(b, new[]
            {
                new PointF(r.X + r.Width * 0.1f, r.Y + r.Height * 0.8f),
                new PointF(r.X + r.Width * 0.1f, r.Y + r.Height * 0.28f),
                new PointF(r.X + r.Width * 0.34f, r.Y + r.Height * 0.52f),
                new PointF(r.X + r.Width * 0.50f, r.Y + r.Height * 0.18f),
                new PointF(r.X + r.Width * 0.66f, r.Y + r.Height * 0.52f),
                new PointF(r.X + r.Width * 0.90f, r.Y + r.Height * 0.28f),
                new PointF(r.X + r.Width * 0.90f, r.Y + r.Height * 0.8f)
            });
        }

        private static GraphicsPath CreateRoundedRect(Rectangle b, int r)
        {
            var path = new GraphicsPath();
            int d = Math.Max(1, Math.Min(r * 2, Math.Min(b.Width, b.Height)));
            path.AddArc(b.X, b.Y, d, d, 180, 90);
            path.AddArc(b.Right - d, b.Y, d, d, 270, 90);
            path.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
            path.AddArc(b.X, b.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static GraphicsPath CreateRoundedRectF(RectangleF b, float r)
        {
            var path = new GraphicsPath();
            float d = Math.Max(1f, Math.Min(r * 2f, Math.Min(b.Width, b.Height)));
            path.AddArc(b.X, b.Y, d, d, 180, 90);
            path.AddArc(b.Right - d, b.Y, d, d, 270, 90);
            path.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
            path.AddArc(b.X, b.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void EnableDoubleBuffer(Control c)
        {
            typeof(Control).InvokeMember(
                "DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, c, new object[] { true });
        }

        private static Icon CreateCartWindowIcon()
        {
            using var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawBlueCartLogo(g, new RectangleF(2, 2, 28, 28), Primary);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }

        private enum HeaderIconKind { InvoiceDoc, Cart, Tag }
        private enum SmallIconKind { Calendar, User, Phone, Pin, Globe, Printer }
        private enum ActionIconKind { Print, Pdf, Back }

        private sealed class PaperPreviewBox : Panel
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Action<Graphics, RectangleF, bool>? PaintPaper { get; set; }

            public PaperPreviewBox()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                PaintPaper?.Invoke(e.Graphics, new RectangleF(0, 0, Width, Height), true);
            }
        }

        private sealed class RoundedCardPanel : Panel
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Radius { get; set; } = 10;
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
                var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using var path = CreateRoundedRect(rect, Radius);
                using var fill = new SolidBrush(FillColor);
                using var border = new Pen(BorderColor, 1f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
        }

        private sealed class GradientHeaderPanel : Panel
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public string Title { get; set; } = "";
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public string Subtitle { get; set; } = "";
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int TopRadius { get; set; } = 10;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public HeaderIconKind IconKind { get; set; } = HeaderIconKind.InvoiceDoc;

            public GradientHeaderPanel()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height));
                int d = Math.Max(2, TopRadius * 2);
                using var path = new GraphicsPath();
                path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                path.AddLine(rect.Right, rect.Bottom, rect.X, rect.Bottom);
                path.CloseFigure();

                using (var brush = new LinearGradientBrush(rect, Primary, PrimaryLight, LinearGradientMode.Horizontal))
                    g.FillPath(brush, path);

                bool hasSub = !string.IsNullOrEmpty(Subtitle);
                float scale = Height / (hasSub ? 50f : 34f);
                int iconSz = (int)Math.Round((hasSub ? 24 : 16) * scale);
                int iconX = (int)Math.Round(12 * scale);
                int iconY = (Height - iconSz) / 2;
                DrawHeaderIcon(g, new RectangleF(iconX, iconY, iconSz, iconSz));

                int textX = iconX + iconSz + (int)Math.Round(10 * scale);
                if (hasSub)
                {
                    using var fTitle = new Font("Segoe UI", 11.5F, FontStyle.Bold);
                    using var fSub = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                    int topPad = Math.Max(3, (int)Math.Round(Height * 0.10));
                    int titleH = (int)Math.Round(Height * 0.46);
                    int subH = (int)Math.Round(Height * 0.36);
                    TextRenderer.DrawText(g, Title, fTitle, new Rectangle(textX, topPad, Width - textX - 10, titleH), Color.White,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, Subtitle, fSub, new Rectangle(textX, topPad + titleH, Width - textX - 10, subH), Color.FromArgb(224, 242, 254),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                else
                {
                    using var fTitle = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                    TextRenderer.DrawText(g, Title, fTitle, new Rectangle(textX, 0, Width - textX - 10, Height), Color.White,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }

            private void DrawHeaderIcon(Graphics g, RectangleF r)
            {
                using var b = new SolidBrush(Color.White);
                using var p = new Pen(Color.White, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

                switch (IconKind)
                {
                    case HeaderIconKind.InvoiceDoc:
                        using (var path = CreateRoundedRectF(new RectangleF(r.X + 3, r.Y + 1, r.Width - 6, r.Height - 2), 4f))
                            g.FillPath(b, path);
                        using (var linePen = new Pen(Primary, 1.8f) { StartCap = LineCap.Round })
                        {
                            g.DrawLine(linePen, r.X + 8, r.Y + r.Height * 0.36f, r.Right - 8, r.Y + r.Height * 0.36f);
                            g.DrawLine(linePen, r.X + 8, r.Y + r.Height * 0.56f, r.Right - 8, r.Y + r.Height * 0.56f);
                            g.DrawLine(linePen, r.X + 8, r.Y + r.Height * 0.76f, r.Right - 11, r.Y + r.Height * 0.76f);
                        }
                        break;
                    case HeaderIconKind.Cart:
                        DrawBlueCartLogo(g, r, Color.White);
                        break;
                    case HeaderIconKind.Tag:
                        g.FillPolygon(b, new[]
                        {
                            new PointF(r.X + 2, r.Y + 2),
                            new PointF(r.X + r.Width * 0.55f, r.Y + 2),
                            new PointF(r.Right - 1, r.Y + r.Height * 0.55f),
                            new PointF(r.X + r.Width * 0.55f, r.Bottom - 1),
                            new PointF(r.X + 2, r.Y + r.Height * 0.55f)
                        });
                        using (var hole = new SolidBrush(Primary))
                            g.FillEllipse(hole, r.X + 5, r.Y + 5, 4, 4);
                        break;
                }
            }
        }

        private sealed class TierPillBadge : Label
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int TierPoints { get; set; }
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public bool IsWalkIn { get; set; }

            public TierPillBadge()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                Padding = new Padding(22, 3, 10, 3);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color bg = IsWalkIn ? Color.FromArgb(241, 245, 249)
                         : TierPoints >= 1000 ? Color.FromArgb(219, 234, 254)
                         : TierPoints >= 500 ? Color.FromArgb(254, 243, 199)
                         : TierPoints >= 100 ? Color.FromArgb(226, 232, 240)
                         : Color.FromArgb(255, 237, 213);
                Color fg = IsWalkIn ? TextSub
                         : TierPoints >= 1000 ? Color.FromArgb(3, 105, 161)
                         : TierPoints >= 500 ? Color.FromArgb(180, 83, 9)
                         : TierPoints >= 100 ? Color.FromArgb(71, 85, 105)
                         : Color.FromArgb(154, 52, 18);

                var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using (var path = CreateRoundedRect(rect, Math.Max(6, Height / 2)))
                using (var bgBrush = new SolidBrush(bg))
                    g.FillPath(bgBrush, path);

                DrawDiamondOrStar(g, new RectangleF(7, (Height - 10) / 2f, 10, 10), fg);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(19, 0, Width - 22, Height), fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
        }

        private sealed class ActionButton : Control
        {
            private bool _hovered;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color FillColor { get; set; } = Primary;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color HoverColor { get; set; } = Color.FromArgb(0, 89, 194);
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color BorderColor { get; set; } = Color.Transparent;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Radius { get; set; } = 8;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public ActionIconKind IconKind { get; set; } = ActionIconKind.Print;

            public ActionButton()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using var path = CreateRoundedRect(rect, Radius);
                using var bg = new SolidBrush(_hovered ? HoverColor : FillColor);
                g.FillPath(bg, path);

                if (BorderColor != Color.Transparent)
                {
                    using var p = new Pen(BorderColor, 1f);
                    g.DrawPath(p, path);
                }

                int textW = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                int iconSz = 15;
                int totalW = iconSz + 7 + textW;
                int startX = rect.X + Math.Max(8, (rect.Width - totalW) / 2);
                int iconY = rect.Y + (rect.Height - iconSz) / 2;

                Color iconCol = FillColor == Color.White ? Primary : ForeColor;
                if (IconKind == ActionIconKind.Back) iconCol = ForeColor;
                DrawActionIcon(g, new RectangleF(startX, iconY, iconSz, iconSz), iconCol);

                TextRenderer.DrawText(g, Text, Font,
                    new Rectangle(startX + iconSz + 7, rect.Y, Math.Max(10, rect.Right - (startX + iconSz + 8)), rect.Height),
                    ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            private void DrawActionIcon(Graphics g, RectangleF r, Color col)
            {
                using var p = new Pen(col, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                switch (IconKind)
                {
                    case ActionIconKind.Print:
                        DrawSmallIcon(g, SmallIconKind.Printer, r, col);
                        break;
                    case ActionIconKind.Pdf:
                        g.DrawRectangle(p, r.X + 2, r.Y + 1, r.Width - 4, r.Height - 2);
                        g.DrawLine(p, r.X + 5, r.Y + r.Height * 0.36f, r.Right - 5, r.Y + r.Height * 0.36f);
                        g.DrawLine(p, r.X + 5, r.Y + r.Height * 0.56f, r.Right - 5, r.Y + r.Height * 0.56f);
                        g.DrawLine(p, r.X + 5, r.Y + r.Height * 0.76f, r.Right - 7, r.Y + r.Height * 0.76f);
                        break;
                    case ActionIconKind.Back:
                        float cy = r.Y + r.Height / 2f;
                        g.DrawLine(p, r.Right - 2, cy, r.X + 2, cy);
                        g.DrawLine(p, r.X + 6, cy - 4, r.X + 2, cy);
                        g.DrawLine(p, r.X + 6, cy + 4, r.X + 2, cy);
                        break;
                }
            }
        }
    }
}
