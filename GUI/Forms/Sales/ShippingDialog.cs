using System.Net.Http.Json;
using System.Text.Json;

namespace GUI.Forms.Sales
{
    /// <summary>Thông tin giao hàng lấy từ màn hình POS.</summary>
    public sealed record ShippingInfo(bool IsShipping, decimal Fee, string Address, string Note);

    /// <summary>Nhập phí ship, địa chỉ (API công khai) và ghi chú cho đơn hàng.</summary>
    public sealed class ShippingDialog : Form
    {
        private static readonly HttpClient Http = CreateClient();
        private static readonly JsonSerializerOptions JsonOpt = new() { PropertyNameCaseInsensitive = true };

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 TechStorePOS/1.0");
            return client;
        }

        private record ApiPlace(int Code, string Name);
        private sealed class ApiDistrictsResponse { public List<ApiPlace>? Districts { get; set; } }
        private sealed class ApiWardsResponse { public List<ApiPlace>? Wards { get; set; } }

        private readonly CheckBox _chkShipping = new();
        private readonly Label _lblFee = new();
        private readonly FlatComboBox _cboProvince = new();
        private readonly FlatComboBox _cboDistrict = new();
        private readonly FlatComboBox _cboWard = new();
        private readonly TextBox _txtDetail = new();
        private readonly TextBox _txtNote = new();
        private readonly Button _btnReload = new();

        private List<ApiPlace> _provinces = new();
        private List<ApiPlace> _districts = new();
        private List<ApiPlace> _wards = new();
        private readonly decimal _subtotal;
        private decimal _fee;

        public ShippingInfo Result { get; private set; } = new(false, 0, "", "");

        // Phí ship theo web: gần 30k, xa 100k, miễn phí từ 500k.
        private const decimal FeeNear = 30_000m;
        private const decimal FeeFar = 100_000m;
        private const decimal FreeThreshold = 500_000m;
        private static readonly string[] NearProvinces =
        {
            "Hà Nội", "Bắc Ninh", "Hưng Yên", "Hải Dương", "Vĩnh Phúc", "Thái Bình", "Hà Nam"
        };

        public ShippingDialog(ShippingInfo current, decimal subtotal)
        {
            _subtotal = subtotal;
            Text = "Giao hàng & ghi chú";
            Font = AppTheme.FontRegular;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(660, 520);
            MinimumSize = new Size(600, 480);
            BackColor = AppTheme.Background;

            BuildUi();

            _chkShipping.Checked = current.IsShipping;
            _fee = current.IsShipping ? current.Fee : 0;
            SetAddressEnabled();
            UpdateFeeLabel();
            Load += async (_, _) => await LoadProvincesAsync();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(20, 16, 20, 14),
                BackColor = AppTheme.Background
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58)); // tiêu đề
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 100)); // giao hàng + phí
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150)); // địa chỉ API
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); // địa chỉ chi tiết
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // ghi chú
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56)); // nút

            // Tiêu đề
            var header = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var sub = new Label
            {
                Text = "Thông tin giao hàng và ghi chú cho đơn hàng POS",
                Font = AppTheme.FontSmall, ForeColor = UiKit.LabelGray,
                Dock = DockStyle.Top, Height = 20
            };
            var title = new Label
            {
                Text = "Giao hàng & ghi chú",
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 15F), ForeColor = AppTheme.TextDark,
                Dock = DockStyle.Top, Height = 32
            };
            header.Controls.Add(sub);
            header.Controls.Add(title);
            root.Controls.Add(header, 0, 0);

            // Card 1: tick + phí ship
            var card1 = NewCard();
            _chkShipping.Text = "Giao hàng (không nhận tại quầy)";
            _chkShipping.Font = AppTheme.FontBold;
            _chkShipping.ForeColor = AppTheme.TextDark;
            _chkShipping.Dock = DockStyle.Top;
            _chkShipping.Height = 32;
            _chkShipping.Margin = Padding.Empty;
            _chkShipping.CheckedChanged += (_, _) =>
            {
                SetAddressEnabled();
                CalculateFee();
            };

            var feeRow = new Panel { Dock = DockStyle.Top, Height = 44, Margin = Padding.Empty };
            _lblFee.Dock = DockStyle.Fill;
            _lblFee.Font = AppTheme.FontBold;
            _lblFee.ForeColor = AppTheme.Primary;
            _lblFee.TextAlign = ContentAlignment.MiddleLeft;
            var feeLabel = new Label
            {
                Text = "Phí giao hàng (tự tính)", Dock = DockStyle.Left, Width = 172,
                Font = AppTheme.FontSmall, ForeColor = UiKit.LabelGray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            feeRow.Controls.Add(_lblFee);
            feeRow.Controls.Add(feeLabel);
            card1.Controls.Add(feeRow);
            card1.Controls.Add(_chkShipping);
            root.Controls.Add(card1, 0, 1);

            // Card 2: địa chỉ 3 cấp
            var card2 = NewCard();
            var addrTitle = new Label
            {
                Text = "Địa chỉ giao hàng", Font = AppTheme.FontBold, ForeColor = AppTheme.TextDark,
                Dock = DockStyle.Top, Height = 24
            };
            var addressGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 58, ColumnCount = 4, RowCount = 2, Margin = Padding.Empty
            };
            for (int c = 0; c < 3; c++) addressGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            addressGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
            addressGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
            addressGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

            AddAddressField(addressGrid, 0, "Tỉnh / Thành", _cboProvince, "Đang tải...");
            _cboProvince.SelectedIndexChanged += async (_, _) =>
            {
                CalculateFee();
                await LoadDistrictsAsync();
            };
            AddAddressField(addressGrid, 1, "Quận / Huyện", _cboDistrict, "Quận / Huyện");
            _cboDistrict.SelectedIndexChanged += async (_, _) => await LoadWardsAsync();
            AddAddressField(addressGrid, 2, "Phường / Xã", _cboWard, "Phường / Xã");

            _btnReload.Dock = DockStyle.Fill;
            UiKit.StyleFlatButton(_btnReload, "Tải lại", primary: false, AppTheme.FontSmall);
            _btnReload.Click += async (_, _) => await LoadProvincesAsync();
            addressGrid.Controls.Add(_btnReload, 3, 1);

            card2.Controls.Add(addressGrid);
            card2.Controls.Add(addrTitle);
            root.Controls.Add(card2, 0, 2);

            // Địa chỉ chi tiết
            var detailRow = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            _txtDetail.PlaceholderText = "Số nhà, tên đường, tòa nhà...";
            _txtDetail.Font = AppTheme.FontRegular;
            var detailLabel = new Label
            {
                Text = "Địa chỉ chi tiết", Width = 122, Dock = DockStyle.Left,
                Font = AppTheme.FontSmall, ForeColor = UiKit.LabelGray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            detailRow.Controls.Add(UiKit.WrapInput(_txtDetail, this));
            detailRow.Controls.Add(detailLabel);
            root.Controls.Add(detailRow, 0, 3);

            // Ghi chú
            var noteRow = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var noteLabel = new Label
            {
                Text = "Ghi chú", Dock = DockStyle.Top, Height = 24,
                Font = AppTheme.FontSmall, ForeColor = UiKit.LabelGray,
                TextAlign = ContentAlignment.BottomLeft
            };
            var noteWrap = new RoundedPanel
            {
                Radius = 10, Dock = DockStyle.Fill, BackColor = AppTheme.Surface,
                Padding = new Padding(10, 8, 10, 8),
                Margin = new Padding(0, 4, 0, 0)
            };
            // Viền + bóng nhẹ để ô ghi chú nổi lên khỏi nền.
            noteWrap.Paint += (_, e) =>
            {
                using var pen = new Pen(AppTheme.Border, 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, noteWrap.Width - 1, noteWrap.Height - 1);
            };
            _txtNote.Multiline = true;
            _txtNote.BorderStyle = BorderStyle.None;
            _txtNote.Dock = DockStyle.Fill;
            _txtNote.BackColor = AppTheme.Surface;
            _txtNote.Font = AppTheme.FontRegular;
            _txtNote.PlaceholderText = "Ghi chú cho đơn hàng (tùy chọn)";
            noteWrap.Controls.Add(_txtNote);
            noteRow.Controls.Add(noteWrap);
            noteRow.Controls.Add(noteLabel);
            root.Controls.Add(noteRow, 0, 4);

            // Nút
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty
            };
            var ok = new Button { DialogResult = DialogResult.OK, Size = new Size(118, 40) };
            UiKit.StyleFlatButton(ok, "Lưu", primary: true, AppTheme.FontBold);
            var cancel = new Button { DialogResult = DialogResult.Cancel, Size = new Size(118, 40) };
            UiKit.StyleFlatButton(cancel, "Bỏ qua", primary: false, AppTheme.FontBold);
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            root.Controls.Add(buttons, 0, 5);

            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(root);
        }

        private static RoundedPanel NewCard() => new()
        {
            Dock = DockStyle.Fill,
            Radius = 12,
            BackColor = AppTheme.Surface,
            Padding = new Padding(14, 10, 14, 8),
            Margin = new Padding(0, 0, 0, 8)
        };

        private static Label Label(string text) => UiKit.MakeLabel(text, AppTheme.FontSmall,
            UiKit.LabelGray, ContentAlignment.MiddleLeft);

        private static void AddAddressField(TableLayoutPanel grid, int column, string title,
            FlatComboBox cbo, string placeholder)
        {
            var lbl = UiKit.MakeLabel(title, AppTheme.FontSmall, UiKit.LabelGray, ContentAlignment.BottomLeft);
            grid.Controls.Add(lbl, column, 0);

            cbo.Dock = DockStyle.Fill;
            cbo.DropDownStyle = ComboBoxStyle.DropDownList;
            cbo.DropDownHeight = 180; // danh sách 63 tỉnh không đổ ngược lên khỏi form
            cbo.DropDownWidth = 220;
            cbo.IntegralHeight = false;
            cbo.Font = AppTheme.FontSmall;
            cbo.BackColor = UiKit.InputBg;
            cbo.ForeColor = AppTheme.TextDark;
            cbo.Items.Add(placeholder);
            cbo.SelectedIndex = 0;
            grid.Controls.Add(cbo, column, 1);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK)
            {
                string province = _cboProvince.SelectedIndex > 0 ? _cboProvince.Text : "";
                string district = _cboDistrict.SelectedIndex > 0 ? _cboDistrict.Text : "";
                string ward = _cboWard.SelectedIndex > 0 ? _cboWard.Text : "";
                string address = string.Join(", ", new[] { _txtDetail.Text.Trim(), ward, district, province }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
                if (_chkShipping.Checked && address.Length == 0)
                {
                    MessageBox.Show("Vui lòng nhập địa chỉ giao hàng.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                    return;
                }
                Result = new ShippingInfo(_chkShipping.Checked,
                    _chkShipping.Checked ? _fee : 0,
                    _chkShipping.Checked ? address : "",
                    _txtNote.Text.Trim());
            }
            base.OnFormClosing(e);
        }

        // ---------- API địa chỉ: https://provinces.open-api.vn ----------
        private async Task LoadProvincesAsync()
        {
            try
            {
                // /api/?depth=1 trả về MẢNG trực tiếp, không phải { provinces: [...] }.
                var data = await Http.GetFromJsonAsync<List<ApiPlace>>(
                    "https://provinces.open-api.vn/api/?depth=1", JsonOpt);
                _provinces = data ?? new List<ApiPlace>();
                Fill(_cboProvince, _provinces, "Chọn tỉnh / thành");
            }
            catch
            {
                // Offline: các combo vẫn dùng được nhưng để trống, người dùng nhập tay ô chi tiết.
                if (_cboProvince.Items.Count <= 1)
                {
                    _cboProvince.Items.Clear();
                    _cboProvince.Items.Add("Nhập địa chỉ bên dưới");
                    _cboProvince.SelectedIndex = 0;
                }
            }
        }

        private async Task LoadDistrictsAsync()
        {
            _districts.Clear();
            Fill(_cboDistrict, _districts, "Quận / Huyện");
            _wards.Clear();
            Fill(_cboWard, _wards, "Phường / Xã");
            if (_cboProvince.SelectedIndex <= 0 || _cboProvince.SelectedIndex > _provinces.Count) return;

            try
            {
                int code = _provinces[_cboProvince.SelectedIndex - 1].Code;
                var data = await Http.GetFromJsonAsync<ApiDistrictsResponse>(
                    $"https://provinces.open-api.vn/api/p/{code}?depth=2", JsonOpt);
                _districts = data?.Districts ?? new List<ApiPlace>();
                Fill(_cboDistrict, _districts, "Chọn quận / huyện");
            }
            catch { /* giữ nhập tay */ }
        }

        private async Task LoadWardsAsync()
        {
            _wards.Clear();
            Fill(_cboWard, _wards, "Phường / Xã");
            if (_cboDistrict.SelectedIndex <= 0 || _cboDistrict.SelectedIndex > _districts.Count) return;

            try
            {
                int code = _districts[_cboDistrict.SelectedIndex - 1].Code;
                var data = await Http.GetFromJsonAsync<ApiWardsResponse>(
                    $"https://provinces.open-api.vn/api/d/{code}?depth=2", JsonOpt);
                _wards = data?.Wards ?? new List<ApiPlace>();
                Fill(_cboWard, _wards, "Chọn phường / xã");
            }
            catch { /* giữ nhập tay */ }
        }

        private void CalculateFee()
        {
            if (_subtotal >= FreeThreshold) _fee = 0;
            else
            {
                string province = _cboProvince.SelectedIndex > 0 ? _cboProvince.Text : "";
                bool near = NearProvinces.Any(p => province.Contains(p, StringComparison.OrdinalIgnoreCase));
                _fee = near ? FeeNear : FeeFar;
            }
            UpdateFeeLabel();
        }

        private void UpdateFeeLabel()
        {
            if (_lblFee == null) return;
            if (!_chkShipping.Checked)
            {
                _lblFee.Text = "Chưa chọn giao hàng";
                _lblFee.ForeColor = UiKit.LabelGray;
                return;
            }
            _lblFee.ForeColor = AppTheme.Primary;
            if (_subtotal >= FreeThreshold)
                _lblFee.Text = "Miễn phí (đơn từ 500.000đ)";
            else if (_cboProvince.SelectedIndex <= 0)
                // Chưa chọn tỉnh: chưa biết gần/xa, chỉ báo biểu phí (nếu lưu luôn sẽ tạm tính phí xa)
                _lblFee.Text = "Chọn tỉnh để tính phí — gần 30.000đ / xa 100.000đ";
            else
                _lblFee.Text = _fee.ToString("N0", new System.Globalization.CultureInfo("vi-VN")) + "đ";
        }

        // Chỉ cho chọn địa chỉ sau khi đã tick "Giao hàng".
        private void SetAddressEnabled()
        {
            bool on = _chkShipping.Checked;
            _cboProvince.Enabled = on;
            _cboDistrict.Enabled = on;
            _cboWard.Enabled = on;
            _btnReload.Enabled = on;
            _txtDetail.Enabled = on;
            _txtNote.Enabled = on;
        }

        private static void Fill(FlatComboBox cbo, List<ApiPlace> items, string first)
        {
            cbo.BeginUpdate();
            cbo.Items.Clear();
            cbo.Items.Add(first);
            foreach (var item in items) cbo.Items.Add(item.Name);
            cbo.SelectedIndex = 0;
            cbo.EndUpdate();
        }
    }
}
