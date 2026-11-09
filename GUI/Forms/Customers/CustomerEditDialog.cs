using BLL.DTOs.Customer;
using BLL.Services.Interfaces;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace GUI.Forms.Customers
{
    /// <summary>
    /// Hộp thoại Thêm mới hoặc Chỉnh sửa thông tin khách hàng.
    /// Thiết kế hiện đại, tinh tế, kiểm tra dữ liệu chặt chẽ.
    /// </summary>
    [DesignerCategory("Code")]
    public partial class CustomerEditDialog : Form
    {
        private static readonly Color Primary = Color.FromArgb(0, 112, 243);
        private static readonly Color PrimaryHover = Color.FromArgb(0, 89, 194);
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);

        private readonly ICustomerService _customerService;
        private readonly int? _customerId;

        public CustomerDto? SavedCustomer { get; private set; }

        private TextBox txtName = null!;
        private TextBox txtPhone = null!;
        private Button btnSave = null!;
        private Button btnCancel = null!;
        private Label lblError = null!;

        public CustomerEditDialog(ICustomerService customerService, CustomerDto? existing = null, string? initialPhone = null)
        {
            _customerService = customerService;
            _customerId = existing?.Id;

            InitializeCustomComponent();

            if (existing != null)
            {
                Text = "Chỉnh sửa khách hàng - Tech Store POS";
                txtName.Text = existing.Name;
                txtPhone.Text = existing.Phone;
            }
            else if (!string.IsNullOrWhiteSpace(initialPhone))
            {
                txtPhone.Text = initialPhone.Trim();
            }
        }

        private void InitializeCustomComponent()
        {
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(460, 360);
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
                Height = 68,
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
                Text = _customerId.HasValue ? "✏️ CHỈNH SỬA KHÁCH HÀNG" : "➕ THÊM KHÁCH HÀNG MỚI",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(20, 14),
                BackColor = Color.Transparent
            };

            var lblSubtitle = new Label
            {
                Text = "Lưu thông tin để tích điểm và bảo hành sản phẩm",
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

            // 2. Body
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(26, 20, 26, 10)
            };

            // Input Họ và tên
            var lblNameTitle = new Label
            {
                Text = "Họ và tên khách hàng *",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = TextDark,
                Dock = DockStyle.Top,
                Height = 22
            };

            var pnlNameBox = CreateInputContainer();
            txtName = new TextBox
            {
                Font = new Font("Segoe UI", 11F),
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                PlaceholderText = "Ví dụ: Nguyễn Văn An"
            };
            pnlNameBox.Controls.Add(txtName);

            var spacer1 = new Panel { Dock = DockStyle.Top, Height = 14 };

            // Input Số điện thoại
            var lblPhoneTitle = new Label
            {
                Text = "Số điện thoại liên hệ *",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = TextDark,
                Dock = DockStyle.Top,
                Height = 22
            };

            var pnlPhoneBox = CreateInputContainer();
            txtPhone = new TextBox
            {
                Font = new Font("Segoe UI", 11F),
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                PlaceholderText = "Ví dụ: 0912345678"
            };
            txtPhone.KeyPress += (s, e) =>
            {
                // Chỉ cho nhập chữ số và phím điều khiển
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    e.Handled = true;
            };
            pnlPhoneBox.Controls.Add(txtPhone);

            // Thông báo lỗi
            lblError = new Label
            {
                Font = new Font("Segoe UI", 9F, FontStyle.Italic),
                ForeColor = Color.FromArgb(220, 38, 38),
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleLeft,
                Visible = false
            };

            pnlBody.Controls.Add(lblError);
            pnlBody.Controls.Add(pnlPhoneBox);
            pnlBody.Controls.Add(lblPhoneTitle);
            pnlBody.Controls.Add(spacer1);
            pnlBody.Controls.Add(pnlNameBox);
            pnlBody.Controls.Add(lblNameTitle);

            // 3. Footer
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 62,
                BackColor = Color.White,
                Padding = new Padding(24, 12, 24, 12)
            };
            pnlFooter.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1);
                e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
            };

            btnSave = new Button
            {
                Text = "💾 Lưu khách hàng",
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = Color.White,
                BackColor = Primary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 145,
                Height = 38
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += async (s, e) => await SaveCustomerAsync();

            btnCancel = new Button
            {
                Text = "Hủy bỏ",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = TextMuted,
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
                Width = 85,
                Height = 38,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnCancel.FlatAppearance.BorderColor = BorderColor;
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlFooter.Controls.Add(btnCancel);
            pnlFooter.Controls.Add(btnSave);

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
                    btnSave.PerformClick();
                }
            };

            Shown += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text))
                    txtName.Focus();
                else
                    txtPhone.Focus();
            };
        }

        private static Panel CreateInputContainer()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 10)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1.2f);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };
            return pnl;
        }

        private async System.Threading.Tasks.Task SaveCustomerAsync()
        {
            string name = txtName.Text.Trim();
            string phone = txtPhone.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                ShowError("Vui lòng nhập họ và tên khách hàng.");
                txtName.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(phone))
            {
                ShowError("Vui lòng nhập số điện thoại.");
                txtPhone.Focus();
                return;
            }

            if (!Regex.IsMatch(phone, @"^(0|\+84)[0-9]{9,10}$"))
            {
                ShowError("Số điện thoại không hợp lệ (cần 10 chữ số, ví dụ 0912345678).");
                txtPhone.Focus();
                return;
            }

            try
            {
                btnSave.Enabled = false;
                btnSave.Text = "Đang lưu...";

                if (_customerId.HasValue)
                {
                    SavedCustomer = await _customerService.UpdateCustomerAsync(new UpdateCustomerDto
                    {
                        Id = _customerId.Value,
                        Name = name,
                        Phone = phone
                    });
                }
                else
                {
                    SavedCustomer = await _customerService.CreateCustomerAsync(new CreateCustomerDto
                    {
                        Name = name,
                        Phone = phone
                    });
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                btnSave.Enabled = true;
                btnSave.Text = "💾 Lưu khách hàng";
            }
        }

        private void ShowError(string msg)
        {
            lblError.Text = "⚠️ " + msg;
            lblError.Visible = true;
        }
    }
}
