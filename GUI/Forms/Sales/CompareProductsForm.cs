using System.Globalization;
using BLL.DTOs;
using BLL.Services.Interfaces;

namespace GUI.Forms.Sales
{
    /// <summary>So sánh tối đa 3 sản phẩm theo giá, thương hiệu và thông số kỹ thuật.</summary>
    public sealed class CompareProductsForm : Form
    {
        private const int MaxItems = 3;
        // Kích thước thiết kế ở 100% (96 DPI); khi vẽ nhân theo DPI thực của màn hình
        // để cột/nhãn không bị cắt "Xung nhịp tối ..." trên máy đặt tỉ lệ 125%/150%.
        private const int LabelWidth = 150;
        private const int ColWidth = 250;
        private const int ColGap = 10;
        private const int RowHeight = 36;
        private const int HeaderHeight = 92;
        private int LabelWidthS => this.S(LabelWidth);
        private int ColWidthS => this.S(ColWidth);
        private int ColGapS => this.S(ColGap);
        private int RowHeightS => this.S(RowHeight);
        private int HeaderHeightS => this.S(HeaderHeight);
        private static readonly CultureInfo Vi = new("vi-VN");

        private readonly IProductService _products;
        private readonly TextBox _txtSearch = new();
        private readonly CheckedListBox _lstProducts = new();
        private readonly Panel _compareArea = new();
        private readonly List<ProductCompareDTO> _selected = new();

        private List<ProductCompareDTO> _all = new();
        private List<ProductCompareDTO> _filtered = new();
        private bool _busy;

        public CompareProductsForm(IProductService products, IEnumerable<ProductCompareDTO>? initial = null)
        {
            if (initial != null) _selected.AddRange(initial.Take(3));

            _products = products;
            Text = "So sánh sản phẩm (tối đa 3)";
            Font = AppTheme.FontRegular;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1180, 720);
            MinimumSize = new Size(900, 560);
            BackColor = AppTheme.Background;

            BuildUi();
            Load += async (_, _) => await LoadDataAsync();
        }

        private static string Money(decimal v) => v.ToString("N0", Vi) + "đ";

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(16),
                BackColor = AppTheme.Background
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // ---------- Trái: tìm & chọn sản phẩm
            var left = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Background };
            var lblHint = UiKit.MakeLabel("Chọn tối đa 3 sản phẩm", new Font("Segoe UI Semibold", 12F),
                AppTheme.TextDark, ContentAlignment.MiddleLeft);
            lblHint.Dock = DockStyle.Top;
            lblHint.Height = 34;

            _txtSearch.PlaceholderText = "Tìm tên sản phẩm...";
            _txtSearch.TextChanged += (_, _) => ApplyFilter();
            var searchWrap = UiKit.WrapInput(_txtSearch, this);
            searchWrap.Dock = DockStyle.Top;
            searchWrap.Height = 44;
            searchWrap.Margin = new Padding(0, 0, 0, 10);

            _lstProducts.Dock = DockStyle.Fill;
            _lstProducts.BorderStyle = BorderStyle.None;
            _lstProducts.BackColor = AppTheme.Surface;
            _lstProducts.ForeColor = AppTheme.TextDark;
            _lstProducts.Font = AppTheme.FontSmall;
            _lstProducts.IntegralHeight = false;
            _lstProducts.ItemCheck += LstProducts_ItemCheck;

            var note = UiKit.MakeLabel("Tick tối đa 3 sản phẩm cùng danh mục để so sánh.",
                AppTheme.FontSmall, AppTheme.TextMuted, ContentAlignment.MiddleLeft);
            note.Dock = DockStyle.Bottom;
            note.Height = 30;

            left.Controls.Add(_lstProducts);
            left.Controls.Add(note);
            left.Controls.Add(searchWrap);
            left.Controls.Add(lblHint);

            // ---------- Phải: bảng so sánh
            var right = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Background, Padding = new Padding(12, 0, 0, 0) };
            var lblTitle = UiKit.MakeLabel("Bảng so sánh", new Font("Segoe UI Semibold", 14F),
                AppTheme.TextDark, ContentAlignment.MiddleLeft);
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 40;

            _compareArea.Dock = DockStyle.Fill;
            _compareArea.BackColor = AppTheme.Surface;
            _compareArea.AutoScroll = true;

            right.Controls.Add(_compareArea);
            right.Controls.Add(lblTitle);

            root.Controls.Add(left, 0, 0);
            root.Controls.Add(right, 1, 0);
            Controls.Add(root);
        }

        private async Task LoadDataAsync()
        {
            try
            {
                _all = (await _products.GetCompareItemsAsync()).ToList();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không tải được danh sách sản phẩm: {ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyFilter()
        {
            var selectedIds = _selected.Select(p => p.Id).ToHashSet();
            string keyword = _txtSearch.Text.Trim();

            _filtered = _all.Where(p => keyword.Length == 0 ||
                    p.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    p.CategoryName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.CategoryName).ThenBy(p => p.Name)
                .ToList();

            _busy = true;
            _lstProducts.Items.Clear();
            foreach (var p in _filtered)
                _lstProducts.Items.Add($"{p.Name}  [{p.CategoryName}]");
            for (int i = 0; i < _filtered.Count; i++)
                _lstProducts.SetItemChecked(i, selectedIds.Contains(_filtered[i].Id));
            _busy = false;

            RenderCompare();
        }

        private void LstProducts_ItemCheck(object? sender, ItemCheckEventArgs e)
        {
            if (_busy || e.Index < 0 || e.Index >= _filtered.Count) return;
            var item = _filtered[e.Index];
            if (e.NewValue == CheckState.Checked)
            {
                // Chỉ so sánh các sản phẩm cùng danh mục (RAM với RAM, SSD với SSD...).
                var other = _selected.FirstOrDefault(x => x.Id != item.Id);
                if (other != null && other.CategoryId != item.CategoryId)
                {
                    e.NewValue = CheckState.Unchecked;
                    MessageBox.Show($"Chỉ so sánh sản phẩm cùng danh mục.\nĐang so sánh: {other.CategoryName}.",
                        "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }
            if (e.NewValue == CheckState.Checked && _selected.Count >= MaxItems && !_selected.Any(x => x.Id == item.Id))
            {
                e.NewValue = CheckState.Unchecked;
                MessageBox.Show($"Chỉ có thể so sánh tối đa {MaxItems} sản phẩm.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            BeginInvoke(new Action(SyncSelection));
        }

        private void SyncSelection()
        {
            for (int i = 0; i < _filtered.Count && i < _lstProducts.Items.Count; i++)
            {
                var item = _filtered[i];
                bool check = _lstProducts.GetItemChecked(i);
                bool exists = _selected.Any(x => x.Id == item.Id);
                if (check && !exists && _selected.Count < MaxItems) _selected.Add(item);
                else if (!check && exists) _selected.RemoveAll(x => x.Id == item.Id);
            }
            RenderCompare();
        }

        private void RenderCompare()
        {
            _compareArea.SuspendLayout();
            foreach (Control c in _compareArea.Controls.Cast<Control>().ToList())
            {
                _compareArea.Controls.Remove(c);
                c.Dispose();
            }

            if (_selected.Count == 0)
            {
                var empty = UiKit.MakeLabel("Chọn sản phẩm ở bên trái để bắt đầu so sánh.",
                    AppTheme.FontRegular, AppTheme.TextMuted, ContentAlignment.MiddleCenter);
                empty.Dock = DockStyle.Fill;
                _compareArea.Controls.Add(empty);
                _compareArea.ResumeLayout(true);
                return;
            }

            int cols = _selected.Count;
            int width = Math.Min(ColWidthS, Math.Max(150, (_compareArea.ClientSize.Width - 40 - LabelWidthS) / cols - ColGapS));
            var keys = BuildSpecKeys();

            AddCell("Sản phẩm", 10, 10, LabelWidthS, HeaderHeightS, UiKit.InputBg, UiKit.LabelGray, AppTheme.FontSemibold);
            for (int c = 0; c < cols; c++)
            {
                var p = _selected[c];
                int x = 10 + LabelWidthS + c * (width + ColGapS);
                AddCell($"{p.Name}\n{Money(p.Price)}\n{p.BrandName ?? "—"} • {p.CategoryName}",
                    x, 10, width, HeaderHeightS, UiKit.InputBg, AppTheme.TextDark, AppTheme.FontSmall);

                var remove = new Button
                {
                    Text = "✕",
                    Size = new Size(26, 26),
                    Location = new Point(x + width - 30, 12),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = AppTheme.Surface,
                    ForeColor = AppTheme.Danger,
                    Font = AppTheme.FontSmall,
                    Cursor = Cursors.Hand
                };
                remove.FlatAppearance.BorderSize = 0;
                remove.Click += (_, _) =>
                {
                    int id = p.Id;
                    _selected.RemoveAll(z => z.Id == id);
                    for (int i = 0; i < _filtered.Count; i++)
                        if (_filtered[i].Id == id) _lstProducts.SetItemChecked(i, false);
                    RenderCompare();
                };
                _compareArea.Controls.Add(remove);
            }

            var attributes = new List<(string Label, Func<ProductCompareDTO, string> Get)>
            {
                ("Giá", p => Money(p.Price)),
                ("Thương hiệu", p => p.BrandName ?? "—"),
                ("Danh mục", p => p.CategoryName),
                ("Tồn kho", p => p.Stock.ToString("N0", Vi)),
            };
            attributes.AddRange(keys.Select(k => (Label: k, Get: (Func<ProductCompareDTO, string>)(p =>
                p.Specs.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v : "—"))));

            for (int r = 0; r < attributes.Count; r++)
            {
                int y = 10 + HeaderHeightS + 8 + r * RowHeightS;
                var values = _selected.Select(attributes[r].Get).ToList();
                bool different = values.Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1;
                Color rowBg = different ? UiKit.InputFocusBg : AppTheme.Surface;

                AddCell(attributes[r].Label, 10, y, LabelWidthS, RowHeightS, rowBg, UiKit.LabelGray, AppTheme.FontSmall);
                for (int c = 0; c < cols; c++)
                    AddCell(values[c], 10 + LabelWidthS + c * (width + ColGapS), y, width, RowHeightS,
                        rowBg, different ? AppTheme.TextDark : UiKit.LabelGray, AppTheme.FontSmall, bold: different);
            }

            int contentHeight = 20 + HeaderHeightS + 8 + attributes.Count * RowHeightS;
            _compareArea.AutoScrollMinSize = new Size(LabelWidthS + cols * (width + ColGapS) + 20, contentHeight);
            _compareArea.ResumeLayout(true);
        }

        private List<string> BuildSpecKeys()
        {
            var keys = new List<string>();
            foreach (var p in _selected)
                foreach (var k in p.Specs.Keys)
                    if (!keys.Contains(k, StringComparer.OrdinalIgnoreCase)) keys.Add(k);
            return keys;
        }

        private void AddCell(string text, int x, int y, int width, int height,
            Color back, Color fore, Font font, bool bold = false)
        {
            var lbl = new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                BackColor = back,
                ForeColor = fore,
                Font = bold ? AppTheme.FontBold : font,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 2, 4, 2),
                AutoEllipsis = true
            };
            _compareArea.Controls.Add(lbl);
        }
    }
}
