using System.Globalization;

namespace GUI.Forms.Sales
{
    /// <summary>
    /// Hộp thoại xem chi tiết một sản phẩm trên màn hình POS: ảnh, giá, tồn kho, thông tin chung
    /// và bảng thông số kỹ thuật. Bấm "Thêm vào giỏ" thì trả về DialogResult.OK để POS thêm sản phẩm.
    /// Mọi kích thước thiết kế ở 100% (96 DPI) và nhân theo DPI thật bằng this.S(...),
    /// màu/font lấy từ AppTheme, UiKit cho đồng bộ với các màn hình khác.
    /// </summary>
    public sealed class ProductDetailForm : Form
    {
        // Cùng mức mặc định với Inventory:LowStockThreshold trong appsettings.json
        private const int LowStockThreshold = 10;
        private static readonly CultureInfo Vi = new("vi-VN");

        private readonly PictureBox _pic = new();

        public ProductDetailForm(
            int id,
            string name,
            decimal price,
            int stock,
            string barcode,
            string categoryName,
            string? brandName,
            string? imagePath,
            IReadOnlyDictionary<string, string>? specs)
        {
            Text = "Chi tiết sản phẩm";
            Font = AppTheme.FontRegular;
            BackColor = AppTheme.Background;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(this.S(880), this.S(600));

            BuildUi(id, name, price, stock, barcode, categoryName, brandName, imagePath, specs);

            FormClosed += (_, _) =>
            {
                var img = _pic.Image;
                _pic.Image = null;
                img?.Dispose();
            };
        }

        private void BuildUi(int id, string name, decimal price, int stock, string barcode,
            string categoryName, string? brandName, string? imagePath,
            IReadOnlyDictionary<string, string>? specs)
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(this.S(20), this.S(18), this.S(20), this.S(14)),
                BackColor = AppTheme.Background
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, this.S(58)));

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                BackColor = AppTheme.Background
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, this.S(300)));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            content.Controls.Add(BuildImageCard(stock, imagePath), 0, 0);
            content.Controls.Add(BuildInfoCard(id, name, price, stock, barcode, categoryName, brandName, specs), 1, 0);

            root.Controls.Add(content, 0, 0);
            root.Controls.Add(BuildFooter(stock), 0, 1);
            Controls.Add(root);
        }

        // ---------- Cột trái: ảnh + trạng thái tồn kho
        private Control BuildImageCard(int stock, string? imagePath)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Padding = new Padding(this.S(14)),
                Margin = new Padding(0, 0, this.S(14), 0)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                BackColor = AppTheme.Surface
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, this.S(40)));

            _pic.Dock = DockStyle.Fill;
            _pic.Margin = Padding.Empty;
            _pic.BackColor = AppTheme.ImageBg;
            _pic.SizeMode = PictureBoxSizeMode.Zoom;
            _pic.Image = LoadImageCopy(imagePath);

            Control imageArea = _pic;
            if (_pic.Image == null)
            {
                var noImage = UiKit.MakeLabel("Chưa có ảnh", AppTheme.FontSmall, AppTheme.TextMuted,
                    ContentAlignment.MiddleCenter);
                noImage.BackColor = AppTheme.ImageBg;
                imageArea = noImage;
            }

            var (badgeText, badgeColor) = stock <= 0
                ? ("Hết hàng", AppTheme.Danger)
                : stock <= LowStockThreshold
                    ? ($"Sắp hết hàng: còn {stock.ToString("N0", Vi)}", AppTheme.Warning)
                    : ($"Còn hàng: {stock.ToString("N0", Vi)} sản phẩm", AppTheme.Success);
            var badge = UiKit.MakeLabel(badgeText, AppTheme.FontSemibold, badgeColor, ContentAlignment.MiddleCenter);
            badge.Margin = new Padding(0, this.S(8), 0, 0);
            badge.BackColor = UiKit.InputBg;

            layout.Controls.Add(imageArea, 0, 0);
            layout.Controls.Add(badge, 0, 1);
            card.Controls.Add(layout);
            return card;
        }

        // ---------- Cột phải: tên, giá, thông tin chung, thông số kỹ thuật
        private Control BuildInfoCard(int id, string name, decimal price, int stock, string barcode,
            string categoryName, string? brandName, IReadOnlyDictionary<string, string>? specs)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Padding = new Padding(this.S(20), this.S(14), this.S(20), this.S(16)),
                Margin = Padding.Empty
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Margin = Padding.Empty,
                BackColor = AppTheme.Surface
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 5; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblCategory = AutoLabel(categoryName.ToUpper(Vi), AppTheme.FontSmall, AppTheme.TextMuted);
            var lblName = AutoLabel(name, new Font("Segoe UI Semibold", 15F), AppTheme.TextDark);
            lblName.Margin = new Padding(0, this.S(2), 0, this.S(4));
            var lblPrice = AutoLabel(price.ToString("N0", Vi) + "đ", new Font("Segoe UI Semibold", 18F), AppTheme.Primary);
            lblPrice.Margin = new Padding(0, 0, 0, this.S(10));

            // Tên dài tự xuống dòng theo bề ngang thẻ thay vì bị cắt
            void FitWidth()
            {
                int w = Math.Max(this.S(200), layout.ClientSize.Width - this.S(4));
                foreach (var l in new[] { lblCategory, lblName, lblPrice })
                    l.MaximumSize = new Size(w, 0);
            }
            layout.Resize += (_, _) => FitWidth();

            var facts = BuildFacts(id, barcode, categoryName, brandName, stock);

            var lblSpecs = AutoLabel("Thông số kỹ thuật", new Font("Segoe UI Semibold", 12F), AppTheme.TextDark);
            lblSpecs.Margin = new Padding(0, this.S(14), 0, this.S(6));

            layout.Controls.Add(lblCategory, 0, 0);
            layout.Controls.Add(lblName, 0, 1);
            layout.Controls.Add(lblPrice, 0, 2);
            layout.Controls.Add(facts, 0, 3);
            layout.Controls.Add(lblSpecs, 0, 4);
            layout.Controls.Add(BuildSpecs(specs), 0, 5);

            card.Controls.Add(layout);
            FitWidth();
            return card;
        }

        private Control BuildFacts(int id, string barcode, string categoryName, string? brandName, int stock)
        {
            var facts = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Margin = Padding.Empty,
                Padding = new Padding(this.S(12), this.S(8), this.S(12), this.S(8)),
                BackColor = UiKit.InputBg
            };
            facts.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, this.S(120)));
            facts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var rows = new (string Label, string Value)[]
            {
                ("Mã sản phẩm", id.ToString(Vi)),
                ("Mã vạch", string.IsNullOrWhiteSpace(barcode) ? "-" : barcode),
                ("Danh mục", categoryName),
                ("Thương hiệu", string.IsNullOrWhiteSpace(brandName) ? "-" : brandName),
                ("Tồn kho", stock.ToString("N0", Vi))
            };

            facts.RowCount = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                facts.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var k = AutoLabel(rows[i].Label, AppTheme.FontSmall, UiKit.LabelGray);
                var v = AutoLabel(rows[i].Value, AppTheme.FontSemibold, AppTheme.TextDark);
                k.Margin = v.Margin = new Padding(0, this.S(3), 0, this.S(3));
                facts.Controls.Add(k, 0, i);
                facts.Controls.Add(v, 1, i);
            }

            facts.Resize += (_, _) =>
            {
                int w = Math.Max(this.S(120), facts.ClientSize.Width - this.S(120) - facts.Padding.Horizontal);
                foreach (Control c in facts.Controls)
                    if (facts.GetColumn(c) == 1) c.MaximumSize = new Size(w, 0);
            };
            return facts;
        }

        private Control BuildSpecs(IReadOnlyDictionary<string, string>? specs)
        {
            if (specs == null || specs.Count == 0)
            {
                var empty = UiKit.MakeLabel("Sản phẩm này chưa có thông số kỹ thuật.", AppTheme.FontSmall,
                    AppTheme.TextMuted, ContentAlignment.TopLeft);
                empty.Padding = new Padding(0, this.S(4), 0, 0);
                return empty;
            }

            var grid = new DataGridView();
            UiKit.StyleGrid(grid, this, rowHeight: 34);
            grid.ScrollBars = ScrollBars.Vertical;
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Thông số",
                Width = this.S(170),
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            var valueCol = new DataGridViewTextBoxColumn
            {
                HeaderText = "Giá trị",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            valueCol.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.Columns.Add(valueCol);
            grid.Columns[0].DefaultCellStyle.ForeColor = UiKit.LabelGray;

            // Giữ đúng thứ tự thông số như trong dữ liệu (Socket, Số nhân... đứng đầu),
            // không sắp theo bảng chữ cái.
            foreach (var spec in specs)
                grid.Rows.Add(spec.Key, spec.Value);

            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
            grid.ClearSelection();
            grid.SelectionChanged += (_, _) => grid.ClearSelection(); // bảng chỉ để xem
            return grid;
        }

        // ---------- Đáy: Đóng / Thêm vào giỏ
        private Control BuildFooter(int stock)
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = new Padding(0, this.S(12), 0, 0),
                BackColor = AppTheme.Background
            };

            var btnAdd = new Button { Size = new Size(this.S(170), this.S(40)), Margin = new Padding(this.S(10), 0, 0, 0) };
            UiKit.StyleFlatButton(btnAdd, stock > 0 ? "Thêm vào giỏ" : "Hết hàng", primary: true);
            btnAdd.Enabled = stock > 0;
            if (stock <= 0)
            {
                // Nút bị khóa: đổi sang màu xám để không trông như vẫn bấm được
                btnAdd.BackColor = AppTheme.Border;
                btnAdd.ForeColor = AppTheme.TextMuted;
            }
            btnAdd.DialogResult = DialogResult.OK;

            var btnClose = new Button { Size = new Size(this.S(120), this.S(40)), Margin = Padding.Empty };
            UiKit.StyleFlatButton(btnClose, "Đóng", primary: false);
            btnClose.FlatAppearance.BorderSize = 1;
            btnClose.FlatAppearance.BorderColor = AppTheme.Border;
            btnClose.DialogResult = DialogResult.Cancel;

            foreach (var b in new[] { btnAdd, btnClose })
            {
                b.Resize += (_, _) => UiKit.Round(b, this.S(8));
                UiKit.Round(b, this.S(8));
            }

            bar.Controls.Add(btnAdd);
            bar.Controls.Add(btnClose);

            CancelButton = btnClose;                  // Esc để đóng
            if (stock > 0) AcceptButton = btnAdd;     // Enter để thêm vào giỏ
            return bar;
        }

        private static Label AutoLabel(string text, Font font, Color color) => new()
        {
            Text = text,
            Font = font,
            ForeColor = color,
            AutoSize = true,
            UseMnemonic = false,
            Margin = Padding.Empty,
            Anchor = AnchorStyles.Left | AnchorStyles.Top
        };

        // Đọc ảnh ra bản sao trong bộ nhớ để không khóa file ảnh trong lúc hộp thoại đang mở
        private static Image? LoadImageCopy(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var img = Image.FromStream(fs);
                return new Bitmap(img);
            }
            catch
            {
                return null;
            }
        }
    }
}
