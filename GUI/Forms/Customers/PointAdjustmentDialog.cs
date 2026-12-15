using BLL.DTOs.Customer;
using BLL.Services.Interfaces;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GUI.Forms.Customers
{
    /// <summary>
    /// Hộp thoại Cộng điểm hoặc Trừ / Đổi điểm thưởng cho khách hàng.
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class PointAdjustmentDialog : Form
    {
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color GreenAccent = Color.FromArgb(22, 163, 74);
        private static readonly Color RedAccent = Color.FromArgb(220, 38, 38);

        private readonly ICustomerService _customerService;
        private readonly CustomerDto _customer;
        private readonly bool _isAdd;

        private NumericUpDown numPoints = null!;
        private TextBox txtReason = null!;
        private Label lblPreview = null!;
        private Label lblError = null!;
        private Button btnConfirm = null!;

        public CustomerDto? UpdatedCustomer { get; private set; }

        public PointAdjustmentDialog(ICustomerService customerService, CustomerDto customer, bool isAdd)
        {
            _customerService = customerService;
            _customer = customer;
            _isAdd = isAdd;

            InitializeCustomComponent();
            UpdatePreview();
        }

        private void InitializeCustomComponent()
        {
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(460, 400);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Segoe UI", 9.5F);
            KeyPreview = true;
            Text = _isAdd ? "Cộng điểm thưởng - Tech Store POS" : "Trừ / Đổi điểm thưởng - Tech Store POS";

            Color gradStart = _isAdd ? Color.FromArgb(21, 128, 61) : Color.FromArgb(185, 28, 28);
            Color gradEnd = _isAdd ? GreenAccent : RedAccent;

            // Header
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                Padding = new Padding(20, 12, 16, 12)
            };
            pnlHeader.Paint += (s, e) =>
            {
                using var brush = new LinearGradientBrush(pnlHeader.ClientRectangle, gradStart, gradEnd, LinearGradientMode.Horizontal);
                e.Graphics.FillRectangle(brush, pnlHeader.ClientRectangle);
            };

            var lblTitle = new Label
            {
                Text = _isAdd ? "+ CỘNG ĐIỂM THƯỞNG" : "− TRỪ / ĐỔI ĐIỂM THƯỞNG",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(20, 13),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            var lblSub = new Label
            {
                Text = $"{_customer.Name} ({_customer.CustomerCode}) • Hiện có: {_customer.RewardPoints:N0} điểm",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(241, 245, 249),
                AutoSize = true,
                Location = new Point(20, 40),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);

            // Body
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 16, 24, 10)
            };

            var lblAmtTitle = new Label
            {
                Text = _isAdd ? "Số điểm muốn cộng *" : "Số điểm muốn trừ *",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = TextDark,
                Location = new Point(24, 14),
                AutoSize = true
            };

            numPoints = new NumericUpDown
            {
                Minimum = 1,
                Maximum = _isAdd ? 1_000_000 : Math.Max(1, _customer.RewardPoints),
                Value = _isAdd ? 50 : Math.Min(50, Math.Max(1, _customer.RewardPoints)),
                ThousandsSeparator = true,
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = _isAdd ? GreenAccent : RedAccent,
                Location = new Point(24, 40),
                Size = new Size(412, 32)
            };
            numPoints.ValueChanged += (s, e) => UpdatePreview();

            // Quick point chips
            var flpQuick = new FlowLayoutPanel
            {
                Location = new Point(24, 80),
                Size = new Size(412, 34),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            foreach (int preset in new[] { 50, 100, 200, 500 })
            {
                var btnChip = new Button
                {
                    Text = (_isAdd ? "+" : "-") + preset.ToString("N0"),
                    Font = new Font("Segoe UI Semibold", 8.5F),
                    ForeColor = _isAdd ? GreenAccent : RedAccent,
                    BackColor = _isAdd ? Color.FromArgb(240, 253, 244) : Color.FromArgb(254, 242, 242),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Size = new Size(68, 28),
                    Margin = new Padding(0, 0, 8, 0)
                };
                btnChip.FlatAppearance.BorderColor = _isAdd ? Color.FromArgb(187, 247, 208) : Color.FromArgb(254, 202, 202);
                btnChip.Click += (s, e) =>
                {
                    if (!_isAdd && preset > _customer.RewardPoints)
                    {
                        numPoints.Value = Math.Max(1, _customer.RewardPoints);
                    }
                    else
                    {
                        numPoints.Value = preset;
                    }
                };
                flpQuick.Controls.Add(btnChip);
            }

            // Reason
            var lblReasonTitle = new Label
            {
                Text = "Lý do / Ghi chú",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = TextDark,
                Location = new Point(24, 122),
                AutoSize = true
            };

            var pnlReasonBox = new Panel
            {
                Location = new Point(24, 148),
                Size = new Size(412, 38),
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 8)
            };
            pnlReasonBox.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1.2f);
                e.Graphics.DrawRectangle(p, 0, 0, pnlReasonBox.Width - 1, pnlReasonBox.Height - 1);
            };

            txtReason = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10F),
                PlaceholderText = _isAdd ? "VD: Thưởng thành viên thân thiết" : "VD: Đổi điểm giảm giá đơn hàng",
                Text = _isAdd ? "Cộng điểm chăm sóc khách hàng" : "Đổi điểm giảm giá"
            };
            pnlReasonBox.Controls.Add(txtReason);

            // Preview card
            lblPreview = new Label
            {
                Location = new Point(24, 198),
                Size = new Size(412, 40),
                BackColor = Color.FromArgb(239, 246, 255),
                ForeColor = Color.FromArgb(30, 64, 175),
                Font = new Font("Segoe UI Semibold", 9.5F),
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };

            lblError = new Label
            {
                Location = new Point(24, 242),
                Size = new Size(412, 22),
                ForeColor = RedAccent,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
                Visible = false
            };

            pnlBody.Controls.AddRange(new Control[]
            {
                lblAmtTitle, numPoints, flpQuick, lblReasonTitle, pnlReasonBox, lblPreview, lblError
            });

            // Footer
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(24, 11, 24, 11)
            };
            pnlFooter.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
            };

            btnConfirm = new Button
            {
                Text = _isAdd ? "Xác nhận cộng điểm" : "Xác nhận trừ điểm",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = Color.White,
                BackColor = _isAdd ? GreenAccent : RedAccent,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 165,
                Height = 38
            };
            btnConfirm.FlatAppearance.BorderSize = 0;
            btnConfirm.Click += async (s, e) => await ConfirmAsync();

            var btnCancel = new Button
            {
                Text = "Hủy bỏ",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = TextMuted,
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 90,
                Height = 38,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnCancel.FlatAppearance.BorderColor = BorderColor;
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlFooter.Controls.Add(btnCancel);
            pnlFooter.Controls.Add(btnConfirm);

            Controls.Add(pnlBody);
            Controls.Add(pnlFooter);
            Controls.Add(pnlHeader);

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    btnConfirm.PerformClick();
                }
            };
        }

        private void UpdatePreview()
        {
            int delta = (int)numPoints.Value * (_isAdd ? 1 : -1);
            int after = Math.Max(0, _customer.RewardPoints + delta);
            string tierAfter = after >= 1000 ? "Kim Cương" : after >= 500 ? "Vàng" : after >= 100 ? "Bạc" : "Đồng";
            lblPreview.Text = $"Điểm sau điều chỉnh: {after:N0} điểm  •  Hạng: {tierAfter}";
        }

        private async Task ConfirmAsync()
        {
            lblError.Visible = false;
            int amount = (int)numPoints.Value;
            if (amount <= 0)
            {
                ShowError("Số điểm phải lớn hơn 0.");
                return;
            }
            if (!_isAdd && amount > _customer.RewardPoints)
            {
                ShowError($"Khách hàng chỉ có {_customer.RewardPoints:N0} điểm.");
                return;
            }

            try
            {
                btnConfirm.Enabled = false;
                int delta = _isAdd ? amount : -amount;
                UpdatedCustomer = await _customerService.AdjustPointsAsync(_customer.Id, delta, txtReason.Text);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
                btnConfirm.Enabled = true;
            }
        }

        private void ShowError(string msg)
        {
            lblError.Text = msg;
            lblError.Visible = true;
        }
    }
}
