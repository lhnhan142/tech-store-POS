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
    /// Hộp thoại xem toàn bộ lịch sử mua hàng và lịch sử tích / đổi điểm của khách hàng.
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class CustomerHistoryDialog : Form
    {
        private static readonly CultureInfo Vi = new("vi-VN");
        private static readonly Color Primary = Color.FromArgb(0, 112, 243);
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);

        private readonly ICustomerService _customerService;
        private readonly CustomerDto _customer;

        private Button btnTabPurchases = null!;
        private Button btnTabPoints = null!;
        private DataGridView dgvPurchases = null!;
        private DataGridView dgvPoints = null!;
        private Label lblEmpty = null!;
        private bool _showingPurchases = true;

        public CustomerHistoryDialog(ICustomerService customerService, CustomerDto customer)
        {
            _customerService = customerService;
            _customer = customer;

            InitializeCustomComponent();
            Load += async (_, _) => await LoadHistoryAsync();
        }

        private void InitializeCustomComponent()
        {
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(760, 520);
            MinimumSize = new Size(640, 420);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 9.5F);
            Text = $"Lịch sử khách hàng - {_customer.Name}";

            // Header
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                Padding = new Padding(22, 12, 22, 12)
            };
            pnlHeader.Paint += (s, e) =>
            {
                using var brush = new LinearGradientBrush(
                    pnlHeader.ClientRectangle,
                    Color.FromArgb(17, 82, 178),
                    Primary,
                    LinearGradientMode.Horizontal);
                e.Graphics.FillRectangle(brush, pnlHeader.ClientRectangle);
            };

            var lblTitle = new Label
            {
                Text = $"Lịch sử giao dịch: {_customer.Name}",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(22, 11),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            var lblSub = new Label
            {
                Text = $"{_customer.CustomerCode} • {_customer.Phone} • Hạng {_customer.TierName} ({_customer.RewardPoints:N0} điểm)",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(219, 234, 254),
                AutoSize = true,
                Location = new Point(22, 39),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);

            // Tab Bar
            var pnlTabs = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.White,
                Padding = new Padding(20, 6, 20, 0)
            };
            pnlTabs.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawLine(p, 0, pnlTabs.Height - 1, pnlTabs.Width, pnlTabs.Height - 1);
            };

            btnTabPurchases = CreateTabButton("Lịch sử mua hàng", 20);
            btnTabPoints = CreateTabButton("Lịch sử điểm thưởng", 190);
            btnTabPurchases.Click += (_, _) => SwitchTab(true);
            btnTabPoints.Click += (_, _) => SwitchTab(false);

            pnlTabs.Controls.Add(btnTabPurchases);
            pnlTabs.Controls.Add(btnTabPoints);

            // Body container
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16)
            };

            var pnlCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(8)
            };
            pnlCard.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawRectangle(p, 0, 0, pnlCard.Width - 1, pnlCard.Height - 1);
            };

            dgvPurchases = CreateGrid();
            dgvPurchases.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn { Name = "ColInvNo", HeaderText = "Mã hóa đơn", Width = 130 },
                new DataGridViewTextBoxColumn { Name = "ColDate", HeaderText = "Thời gian", Width = 140 },
                new DataGridViewTextBoxColumn { Name = "ColMethod", HeaderText = "Thanh toán", Width = 115 },
                new DataGridViewTextBoxColumn { Name = "ColDiscount", HeaderText = "Giảm giá", Width = 105, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                new DataGridViewTextBoxColumn { Name = "ColTotal", HeaderText = "Tổng thanh toán", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                new DataGridViewTextBoxColumn { Name = "ColEarned", HeaderText = "Điểm cộng", Width = 95, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, ForeColor = Color.FromArgb(22, 163, 74) } }
            });

            dgvPoints = CreateGrid();
            dgvPoints.Visible = false;
            dgvPoints.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn { Name = "ColPDate", HeaderText = "Thời gian", Width = 145 },
                new DataGridViewTextBoxColumn { Name = "ColPTitle", HeaderText = "Nội dung", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
                new DataGridViewTextBoxColumn { Name = "ColPNote", HeaderText = "Ghi chú", Width = 180 },
                new DataGridViewTextBoxColumn { Name = "ColPDelta", HeaderText = "Biến động", Width = 110, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } }
            });
            dgvPoints.CellFormatting += (s, e) =>
            {
                if (dgvPoints.Columns[e.ColumnIndex].Name == "ColPDelta" && e.Value is string txt)
                {
                    e.CellStyle!.ForeColor = txt.StartsWith("-") ? Color.FromArgb(220, 38, 38) : Color.FromArgb(22, 163, 74);
                    e.CellStyle.Font = new Font("Segoe UI Semibold", 9.5F);
                }
            };

            lblEmpty = new Label
            {
                Text = "Không có dữ liệu lịch sử.",
                Font = new Font("Segoe UI", 10F, FontStyle.Italic),
                ForeColor = TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };

            pnlCard.Controls.Add(lblEmpty);
            pnlCard.Controls.Add(dgvPoints);
            pnlCard.Controls.Add(dgvPurchases);
            pnlBody.Controls.Add(pnlCard);

            // Footer
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 54,
                BackColor = Color.White,
                Padding = new Padding(16, 9, 16, 9)
            };
            pnlFooter.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
            };

            var btnClose = new Button
            {
                Text = "Đóng",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = Color.White,
                BackColor = Primary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 100
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (_, _) => Close();
            pnlFooter.Controls.Add(btnClose);

            Controls.Add(pnlBody);
            Controls.Add(pnlFooter);
            Controls.Add(pnlTabs);
            Controls.Add(pnlHeader);

            UpdateTabStyles();
        }

        private static Button CreateTabButton(string text, int x)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, 6),
                Size = new Size(160, 38),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9.5F),
                Cursor = Cursors.Hand,
                BackColor = Color.White
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private static DataGridView CreateGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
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
                RowTemplate = { Height = 38 },
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 38
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = TextDark;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F);
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            grid.DefaultCellStyle.ForeColor = TextDark;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(239, 246, 255);
            grid.DefaultCellStyle.SelectionForeColor = TextDark;
            grid.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            return grid;
        }

        private void SwitchTab(bool showPurchases)
        {
            _showingPurchases = showPurchases;
            UpdateTabStyles();
            UpdateEmptyState();
        }

        private void UpdateTabStyles()
        {
            btnTabPurchases.ForeColor = _showingPurchases ? Primary : TextMuted;
            btnTabPoints.ForeColor = !_showingPurchases ? Primary : TextMuted;
            dgvPurchases.Visible = _showingPurchases;
            dgvPoints.Visible = !_showingPurchases;
        }

        private void UpdateEmptyState()
        {
            bool hasRows = _showingPurchases ? dgvPurchases.Rows.Count > 0 : dgvPoints.Rows.Count > 0;
            lblEmpty.Visible = !hasRows;
            if (_showingPurchases) dgvPurchases.Visible = hasRows;
            else dgvPoints.Visible = hasRows;
        }

        private async Task LoadHistoryAsync()
        {
            try
            {
                var purchases = (await _customerService.GetPurchaseHistoryAsync(_customer.Id)).ToList();
                var points = (await _customerService.GetPointHistoryAsync(_customer.Id)).ToList();

                dgvPurchases.Rows.Clear();
                foreach (var p in purchases)
                {
                    dgvPurchases.Rows.Add(
                        p.InvoiceNo,
                        p.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        p.PaymentMethod,
                        p.DiscountAmount.ToString("N0", Vi) + "đ",
                        p.TotalAmount.ToString("N0", Vi) + "đ",
                        $"+{p.PointsEarned:N0} điểm"
                    );
                }

                dgvPoints.Rows.Clear();
                foreach (var pt in points)
                {
                    string sign = pt.PointsDelta >= 0 ? "+" : "";
                    dgvPoints.Rows.Add(
                        pt.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        pt.Title,
                        pt.Note ?? "",
                        $"{sign}{pt.PointsDelta:N0} điểm"
                    );
                }

                UpdateEmptyState();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể tải lịch sử khách hàng: " + ex.Message,
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
