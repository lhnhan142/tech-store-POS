using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Globalization;

namespace GUI.UserControls
{
    public partial class ucProductCard : UserControl
    {
        // Tên dài bị rút gọn "…" sau 2 dòng: rê chuột để xem tên đầy đủ
        private static readonly ToolTip _nameTip = new();
        public event EventHandler<int>? ProductClicked;
        public event Action<int, bool>? CompareToggled;
        public event EventHandler<int>? DetailRequested;
        private int _productId;
        private readonly CheckBox _chkCompare = new();
        private readonly Button _btnDetail = new();

        // Cache ảnh theo đường dẫn: lọc/tìm kiếm tạo lại hàng trăm thẻ liên tục,
        // không đọc lại cùng một file từ đĩa mỗi lần -> POS khởi động/lọc nhanh hơn.
        private static readonly object ImageCacheLock = new();
        private static readonly Dictionary<string, Image> ImageCache = new(StringComparer.OrdinalIgnoreCase);
        private const int MaxCachedImages = 256;

        private static Image GetCachedImage(string path)
        {
            lock (ImageCacheLock)
            {
                if (ImageCache.TryGetValue(path, out var cached)) return cached;
                using var img = Image.FromFile(path);
                var copy = new Bitmap(img); // copy ra để không khóa file
                if (ImageCache.Count >= MaxCachedImages) ImageCache.Clear();
                ImageCache[path] = copy;
                return copy;
            }
        }

        public ucProductCard()
        {
            InitializeComponent();

            // Ảnh được chia sẻ qua cache nên không dispose ở đây (chỉ bỏ reference).
            Disposed += (s, e) => picImage.Image = null;

            // Ảnh vừa khung, không bị méo
            picImage.SizeMode = PictureBoxSizeMode.Zoom;

            // Ô ảnh co giãn hợp lý, đảm bảo chừa đủ chỗ cho tên và giá
            void AdjustLayout()
            {
                int usableHeight = Height - Padding.Vertical;
                int maxPicHeight = Math.Max(60, usableHeight - pnlBottom.Height - 48);
                int desiredPicHeight = (int)((Width - Padding.Horizontal) * 0.68);
                picImage.Height = Math.Min(maxPicHeight, desiredPicHeight);
                _chkCompare.Location = new Point(Math.Max(4, Width - _chkCompare.Width - 6), 4);

                // Bố trí đáy thẻ: Giá - Chi tiết - Tồn kho, không để nút che giá.
                int bottomWidth = pnlBottom.ClientSize.Width;
                int stockWidth = this.S(66);
                lblPrice.Location = new Point(this.S(8), 0);
                lblPrice.Size = new Size(Math.Max(this.S(70), bottomWidth - stockWidth - this.S(12)), pnlBottom.Height);
                lblPrice.TextAlign = ContentAlignment.MiddleLeft;

                lblStock.Location = new Point(bottomWidth - stockWidth - this.S(4), 0);
                lblStock.Size = new Size(stockWidth, pnlBottom.Height);
                lblStock.TextAlign = ContentAlignment.MiddleRight;

                // Nút "Chi tiết" nằm góc phải phía trên ảnh, ngay dưới ô "So sánh"; kích thước nhân theo DPI
                _btnDetail.Size = new Size(this.S(68), this.S(26));
                _btnDetail.Location = new Point(Math.Max(this.S(4), Width - _btnDetail.Width - this.S(6)),
                    _chkCompare.Bottom + this.S(6));
            }

            _chkCompare.Text = "So sánh";
            _chkCompare.Font = new Font("Segoe UI", 8F);
            _chkCompare.BackColor = Color.White;
            _chkCompare.FlatStyle = FlatStyle.Flat;
            _chkCompare.AutoSize = true;
            _chkCompare.CheckedChanged += (_, _) => CompareToggled?.Invoke(_productId, _chkCompare.Checked);
            Controls.Add(_chkCompare);
            Controls.SetChildIndex(_chkCompare, 0); // đưa lên trước ảnh, nếu không sẽ bị che

            lblPrice.Dock = DockStyle.None;
            lblStock.Dock = DockStyle.None;
            _btnDetail.Text = "Chi tiết";
            _btnDetail.Font = new Font("Segoe UI Semibold", 8F);
            _btnDetail.ForeColor = AppTheme.Primary;
            _btnDetail.BackColor = AppTheme.Surface;
            _btnDetail.FlatStyle = FlatStyle.Flat;
            _btnDetail.FlatAppearance.BorderColor = AppTheme.Border;
            _btnDetail.FlatAppearance.MouseOverBackColor = UiKit.InputFocusBg;
            _btnDetail.UseVisualStyleBackColor = false;
            _btnDetail.UseMnemonic = false;
            _btnDetail.Cursor = Cursors.Hand;
            _btnDetail.Dock = DockStyle.None;
            _btnDetail.Margin = Padding.Empty;
            _btnDetail.Click += (_, _) => DetailRequested?.Invoke(this, _productId);
            Controls.Add(_btnDetail);
            Controls.SetChildIndex(_btnDetail, 0);
            _btnDetail.BringToFront();

            Resize += (s, e) => AdjustLayout();

            // Click vào bất kỳ chỗ nào trên thẻ đều tính là chọn sản phẩm
            foreach (Control c in new Control[] { this, picImage, lblName, pnlBottom, lblPrice, lblStock })
            {
                c.Click += (s, e) => ProductClicked?.Invoke(this, _productId);
                c.Cursor = Cursors.Hand;
            }

            AdjustLayout();
        }

        public void SetData(int id, string name, decimal price, int stock, string? imagePath)
        {
            _productId = id;
            _chkCompare.Checked = false;
            lblName.Text = name;
            _nameTip.SetToolTip(lblName, name);
            lblPrice.Text = price.ToString("N0", new CultureInfo("vi-VN")) + "đ";
            lblStock.Text = $"Kho: {stock}";

            try
            {
                picImage.Image = !string.IsNullOrEmpty(imagePath) && File.Exists(imagePath)
                    ? GetCachedImage(imagePath)
                    : CreatePlaceholder();
            }
            catch
            {
                // File hỏng / sai định dạng / thiếu: hiện ảnh giữ chỗ, không crash app.
                picImage.Image = CreatePlaceholder();
            }
        }

        [Browsable(false)]
        public int ProductId => _productId;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool CompareSelected
        {
            get => _chkCompare.Checked;
            set { if (_chkCompare.Checked != value) _chkCompare.Checked = value; }
        }

        private static Bitmap CreatePlaceholder()
        {
            var bmp = new Bitmap(240, 180);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(238, 240, 245));
                using var font = new Font("Segoe UI", 11F);
                using var brush = new SolidBrush(Color.FromArgb(140, 146, 160));
                var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString("Không có ảnh", font, brush,
                    new RectangleF(0, 0, bmp.Width, bmp.Height), format);
            }
            return bmp;
        }

        // Các hàm dưới do Designer tạo khi nhấp đúp. Giữ lại để khỏi lỗi build.
        private void picImage_Click(object sender, EventArgs e)
        {
        }

        private void lblName_Click(object sender, EventArgs e)
        {
        }

        private void lblName_Click_1(object sender, EventArgs e)
        {
        }
    }
}