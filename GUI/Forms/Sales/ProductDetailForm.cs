using System.Globalization;

namespace GUI.Forms.Sales
{
    public sealed class ProductDetailForm : Form
    {
        private static readonly CultureInfo Vi = new("vi-VN");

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
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(760, 560);
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Segoe UI", 9.5F);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(20),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var left = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(10) };
            var pic = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(241, 245, 249),
                SizeMode = PictureBoxSizeMode.Zoom
            };

            try
            {
                pic.Image = !string.IsNullOrWhiteSpace(imagePath) && File.Exists(imagePath)
                    ? Image.FromFile(imagePath)
                    : null;
            }
            catch
            {
                pic.Image = null;
            }

            left.Controls.Add(pic);

            var right = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(18) };

            var lblName = new Label
            {
                Dock = DockStyle.Top,
                Height = 82,
                Text = name,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = false,
                AutoEllipsis = false,
                TextAlign = ContentAlignment.TopLeft,
                Padding = new Padding(0, 4, 0, 4)
            };

            var lblPrice = new Label
            {
                Dock = DockStyle.Top,
                Height = 42,
                Text = $"Giá bán: {price.ToString("N0", Vi)}đ",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 112, 243)
            };

            var summary = new Label
            {
                Dock = DockStyle.Top,
                Height = 84,
                Text = $"Mã SP: {id}\nMã vạch: {barcode}\nDanh mục: {categoryName}\nThương hiệu: {brandName ?? "-"}  |  Tồn kho: {stock}",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                EnableHeadersVisualStyles = false
            };
            grid.ColumnHeadersVisible = false;
            grid.Columns.Add("Property", "Thuộc tính");
            grid.Columns.Add("Value", "Giá trị");
            grid.Columns[0].Width = 150;
            grid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            if (specs == null || specs.Count == 0)
            {
                grid.Rows.Add("Thông số", "Sản phẩm chưa có thông số kỹ thuật.");
            }
            else
            {
                foreach (var spec in specs.OrderBy(x => x.Key))
                    grid.Rows.Add(spec.Key, spec.Value);
            }

            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;

            right.Controls.Add(grid);
            right.Controls.Add(summary);
            right.Controls.Add(lblPrice);
            right.Controls.Add(lblName);

            root.Controls.Add(left, 0, 0);
            root.Controls.Add(right, 1, 0);
            Controls.Add(root);

            FormClosed += (_, _) => pic.Image?.Dispose();
        }
    }
}
