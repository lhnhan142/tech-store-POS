using BLL.DTOs.Customer;
using BLL.Helpers;
using BLL.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GUI.Forms.Customers
{
    /// <summary>
    /// Hộp thoại tra cứu nhanh khách hàng tại quầy thu ngân (POS).
    /// Hỗ trợ tìm theo SĐT/Tên tức thì, phím tắt nhanh, thêm khách mới 1 chạm.
    /// Thiết kế chuẩn tỷ lệ, hỗ trợ DPI cao, bố cục rõ ràng không bị đè chữ.
    /// </summary>
    [DesignerCategory("Code")]
    public partial class CustomerLookupDialog : Form
    {
        private static readonly Color Primary = Color.FromArgb(0, 112, 243);
        private static readonly Color PrimaryLight = Color.FromArgb(240, 249, 255);
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);

        private readonly ICustomerService _customerService;
        private List<CustomerDto> _allCustomers = new();

        public CustomerDto? SelectedCustomer { get; private set; }
        public bool IsWalkInCustomer { get; private set; }

        private TextBox txtSearch = null!;
        private Button btnClearSearch = null!;
        private DataGridView dgvCustomers = null!;
        private Label lblTotalResults = null!;
        private Button btnSelect = null!;
        private Button btnAddNew = null!;
        private Button btnWalkIn = null!;

        public CustomerLookupDialog(ICustomerService customerService)
        {
            _customerService = customerService;

            InitializeCustomComponent();
            LoadDataAsync();
        }

        private void InitializeCustomComponent()
        {
            Text = "Tra cứu khách hàng - Tech Store POS";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(640, 520);
            MinimumSize = new Size(540, 460);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            KeyPreview = true;

            // 1. Header
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 70,
                BackColor = Color.FromArgb(14, 85, 158),
                Padding = new Padding(20, 12, 16, 12)
            };
            pnlHeader.Paint += (s, e) =>
            {
                using var brush = new LinearGradientBrush(
                    pnlHeader.ClientRectangle,
                    Color.FromArgb(14, 85, 158),
                    Primary,
                    LinearGradientMode.Horizontal);
                e.Graphics.FillRectangle(brush, pnlHeader.ClientRectangle);
            };

            var lblTitle = new Label
            {
                Text = "🔍 TÌM KIẾM KHÁCH HÀNG TÍCH ĐIỂM",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(20, 13),
                BackColor = Color.Transparent
            };

            var lblSubtitle = new Label
            {
                Text = "Nhập Số điện thoại hoặc Tên để tra cứu nhanh thông tin và điểm thưởng",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(224, 242, 254),
                AutoSize = true,
                Location = new Point(22, 38),
                BackColor = Color.Transparent
            };

            var btnCloseTop = new Button
            {
                Text = "✕",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(40, 255, 255, 255),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Size = new Size(32, 32),
                Location = new Point(pnlHeader.Width - 44, 18),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnCloseTop.FlatAppearance.BorderSize = 0;
            btnCloseTop.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);
            pnlHeader.Controls.Add(btnCloseTop);

            // 2. Toolbar
            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                Padding = new Padding(18, 9, 18, 9),
                BackColor = Color.White
            };
            pnlToolbar.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawLine(p, 0, pnlToolbar.Height - 1, pnlToolbar.Width, pnlToolbar.Height - 1);
            };

            btnAddNew = new Button
            {
                Text = "➕ Thêm mới",
                Font = new Font("Segoe UI Semibold", 9F),
                ForeColor = Primary,
                BackColor = PrimaryLight,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 105,
                Margin = Padding.Empty
            };
            btnAddNew.FlatAppearance.BorderColor = Color.FromArgb(186, 230, 253);
            btnAddNew.Click += async (s, e) => await OpenAddNewDialogAsync();

            var pnlSearchBox = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(10, 6, 8, 6),
                Margin = new Padding(0, 0, 10, 0)
            };
            pnlSearchBox.Paint += (s, e) =>
            {
                using var p = new Pen(Primary, 1.2f);
                e.Graphics.DrawRectangle(p, 0, 0, pnlSearchBox.Width - 1, pnlSearchBox.Height - 1);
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
                BackColor = Color.FromArgb(241, 245, 249),
                Dock = DockStyle.Fill,
                PlaceholderText = "🔎 Nhập số điện thoại hoặc tên khách hàng..."
            };
            txtSearch.TextChanged += (s, e) =>
            {
                btnClearSearch.Visible = !string.IsNullOrEmpty(txtSearch.Text);
                FilterList();
            };
            txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Down && dgvCustomers.Rows.Count > 0)
                {
                    dgvCustomers.Focus();
                }
                else if (e.KeyCode == Keys.Enter && dgvCustomers.SelectedRows.Count > 0)
                {
                    e.SuppressKeyPress = true;
                    ConfirmSelection();
                }
            };

            pnlSearchBox.Controls.Add(txtSearch);
            pnlSearchBox.Controls.Add(btnClearSearch);

            var pnlSearchWrapper = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 0, 10, 0)
            };
            pnlSearchWrapper.Controls.Add(pnlSearchBox);

            pnlToolbar.Controls.Add(pnlSearchWrapper);
            pnlToolbar.Controls.Add(btnAddNew);

            // 3. DataGridView Body
            var pnlGridContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 10, 18, 10),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            dgvCustomers = new DataGridView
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
                RowTemplate = { Height = 40 },
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 36
            };

            dgvCustomers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvCustomers.ColumnHeadersDefaultCellStyle.ForeColor = TextDark;
            dgvCustomers.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F);
            dgvCustomers.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgvCustomers.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False; // Ngăn tiêu đề bị xuống dòng cắt cụt
            dgvCustomers.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 0, 0);

            dgvCustomers.DefaultCellStyle.ForeColor = TextDark;
            dgvCustomers.DefaultCellStyle.SelectionBackColor = PrimaryLight;
            dgvCustomers.DefaultCellStyle.SelectionForeColor = Primary;
            dgvCustomers.DefaultCellStyle.Font = new Font("Segoe UI", 9.5F);
            dgvCustomers.DefaultCellStyle.Padding = new Padding(6, 0, 0, 0);

            dgvCustomers.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn { Name = "ColName", HeaderText = "Tên khách hàng", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 140 },
                new DataGridViewTextBoxColumn { Name = "ColPhone", HeaderText = "Số điện thoại", Width = 115 },
                new DataGridViewTextBoxColumn { Name = "ColTier", HeaderText = "Hạng", Width = 100 },
                new DataGridViewTextBoxColumn { Name = "ColPoints", HeaderText = "Điểm thưởng", Width = 105, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } },
                new DataGridViewTextBoxColumn { Name = "ColInvoices", HeaderText = "Số đơn", Width = 75, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
            });

            dgvCustomers.DoubleClick += (s, e) => ConfirmSelection();
            dgvCustomers.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ConfirmSelection();
                }
            };

            pnlGridContainer.Controls.Add(dgvCustomers);

            // 4. Footer
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(18, 12, 18, 12)
            };
            pnlFooter.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
            };

            btnWalkIn = new Button
            {
                Text = "👤 Khách lẻ",
                Font = new Font("Segoe UI Semibold", 9F),
                ForeColor = TextDark,
                BackColor = Color.FromArgb(241, 245, 249),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Left,
                Width = 140,
                Height = 36
            };
            btnWalkIn.FlatAppearance.BorderColor = BorderColor;
            btnWalkIn.Click += (s, e) =>
            {
                IsWalkInCustomer = true;
                SelectedCustomer = null;
                DialogResult = DialogResult.OK;
                Close();
            };

            btnSelect = new Button
            {
                Text = "✔ Chọn khách",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = Color.White,
                BackColor = Primary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 130,
                Height = 36
            };
            btnSelect.FlatAppearance.BorderSize = 0;
            btnSelect.Click += (s, e) => ConfirmSelection();

            lblTotalResults = new Label
            {
                Text = "Đang tải dữ liệu...",
                Font = new Font("Segoe UI", 9F),
                ForeColor = TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true
            };

            pnlFooter.Controls.Add(lblTotalResults);
            pnlFooter.Controls.Add(btnWalkIn);
            pnlFooter.Controls.Add(btnSelect);

            Controls.Add(pnlGridContainer);
            Controls.Add(pnlToolbar);
            Controls.Add(pnlFooter);
            Controls.Add(pnlHeader);

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };

            Shown += (s, e) => txtSearch.Focus();
        }

        private async void LoadDataAsync()
        {
            try
            {
                var list = await _customerService.GetAllCustomersAsync();
                _allCustomers = list.Where(c => c.Phone != LoyaltyRules.WalkInPhone).ToList();
                FilterList();
            }
            catch (Exception ex)
            {
                lblTotalResults.Text = "Lỗi tải: " + ex.Message;
                lblTotalResults.ForeColor = Color.FromArgb(220, 38, 38);
            }
        }

        private void FilterList()
        {
            string kw = txtSearch.Text.Trim().ToLower();
            var filtered = string.IsNullOrWhiteSpace(kw)
                ? _allCustomers
                : _allCustomers.Where(c => c.Name.ToLower().Contains(kw) || c.Phone.Contains(kw)).ToList();

            dgvCustomers.Rows.Clear();
            foreach (var c in filtered)
            {
                int rowIdx = dgvCustomers.Rows.Add(
                    c.Name,
                    c.Phone,
                    c.TierName,
                    $"{c.RewardPoints:N0} ⭐",
                    c.TotalInvoices > 0 ? $"{c.TotalInvoices} đơn" : "-"
                );
                dgvCustomers.Rows[rowIdx].Tag = c;
            }

            lblTotalResults.ForeColor = TextMuted;
            lblTotalResults.Text = $"Tìm thấy {filtered.Count} khách hàng";
        }

        private void ConfirmSelection()
        {
            if (dgvCustomers.SelectedRows.Count == 0)
            {
                MessageBox.Show("Vui lòng nhấp chọn một khách hàng trong danh sách.",
                    "Chọn khách hàng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (dgvCustomers.SelectedRows[0].Tag is CustomerDto customer)
            {
                SelectedCustomer = customer;
                IsWalkInCustomer = false;
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        private async Task OpenAddNewDialogAsync()
        {
            string typedPhone = txtSearch.Text.Trim();
            string? initialPhone = typedPhone.All(char.IsDigit) && typedPhone.Length >= 8 ? typedPhone : null;

            using var dlg = new CustomerEditDialog(_customerService, null, initialPhone);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SavedCustomer != null)
            {
                SelectedCustomer = dlg.SavedCustomer;
                IsWalkInCustomer = false;
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }
}
