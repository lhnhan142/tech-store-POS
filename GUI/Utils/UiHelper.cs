using BLL.Exceptions;
using GUI.Themes;

namespace GUI.Utils
{
    /// <summary>
    /// Xử lý ngoại lệ tập trung cho GUI và áp dụng giao diện phẳng cho DataGridView.
    /// </summary>
    public static class UiHelper
    {
        /// <summary>
        /// Hiển thị thông báo lỗi thân thiện tiếng Việt theo BusinessErrorCode.
        /// </summary>
        public static void HandleBusinessException(BusinessException ex)
        {
            string title = ex.Code switch
            {
                BusinessErrorCode.Forbidden => "Không có quyền",
                BusinessErrorCode.ApprovalRequired => "Cần duyệt",
                BusinessErrorCode.ConcurrencyConflict => "Xung đột dữ liệu",
                BusinessErrorCode.ReturnWindowExpired => "Quá thời hạn",
                BusinessErrorCode.QtyExceedsReturnable => "Số lượng không hợp lệ",
                BusinessErrorCode.ItemNotReturnable => "Không thể đổi trả",
                BusinessErrorCode.NotFound => "Không tìm thấy",
                BusinessErrorCode.InvalidStatusTransition => "Thao tác không hợp lệ",
                _ => "Thông báo nghiệp vụ"
            };

            var icon = ex.Code switch
            {
                BusinessErrorCode.Forbidden => MessageBoxIcon.Stop,
                BusinessErrorCode.ConcurrencyConflict => MessageBoxIcon.Warning,
                _ => MessageBoxIcon.Warning
            };

            MessageBox.Show(ex.Message, title, MessageBoxButtons.OK, icon);
        }

        /// <summary>
        /// Xử lý ngoại lệ chung: BusinessException hoặc Exception không lường trước.
        /// </summary>
        public static void HandleException(Exception ex)
        {
            if (ex is BusinessException bex)
            {
                HandleBusinessException(bex);
            }
            else
            {
                var baseEx = ex.GetBaseException();
                MessageBox.Show(
                    $"Đã xảy ra lỗi ngoài ý muốn:\n{baseEx.Message}",
                    "Lỗi hệ thống",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Áp dụng style phẳng, sạch sẽ chuẩn POS cho DataGridView.
        /// </summary>
        public static void ApplyFlatGridStyle(DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = false;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Color.FromArgb(243, 244, 246);
            grid.BackgroundColor = Color.White;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.AutoGenerateColumns = false;
            grid.RowTemplate.Height = 44; // Chiều cao tối thiểu 44px theo yêu cầu

            // Header Style
            // Cho phép tiêu đề tự tăng chiều cao khi phải xuống dòng (tránh bị cắt "...")
            grid.ColumnHeadersHeight = 44;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(71, 85, 105);
            grid.ColumnHeadersDefaultCellStyle.Font = InvoiceTheme.BodyBoldFont;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;

            // Row Style
            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.ForeColor = Color.FromArgb(15, 23, 42);
            grid.DefaultCellStyle.Font = InvoiceTheme.BodyFont;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(236, 253, 245); // Màu xanh ngọc rất nhạt khi hover/select
            grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(6, 95, 70);
            grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            grid.ShowCellToolTips = true; // rê chuột vào ô bị cắt sẽ thấy đầy đủ nội dung

            // Alternating Row Style
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 250, 250);
            grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(236, 253, 245);
            grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = Color.FromArgb(6, 95, 70);

            EnableAutoFitColumns(grid);
        }

        // ------------------------------------------------------------------
        // Tự nới rộng cột cho vừa nội dung
        // ------------------------------------------------------------------
        // Độ rộng cột (Width) khai báo bằng pixel cố định KHÔNG được WinForms scale theo DPI,
        // trong khi font thì có. Trên màn hình đặt tỉ lệ 125% / 150% chữ to ra nhưng cột giữ
        // nguyên nên bị cắt thành "Đã...", "SL t...". Hàm này nới các cột cố định cho vừa tiêu đề
        // và các ô đang hiển thị; cột Fill được đặt MinimumWidth bằng độ rộng tiêu đề.
        private static readonly HashSet<DataGridView> _fitPending = new();

        public static void EnableAutoFitColumns(DataGridView grid)
        {
            grid.DataBindingComplete += (_, _) => ScheduleFit(grid);
            grid.RowsAdded += (_, _) => ScheduleFit(grid);
            grid.ColumnAdded += (_, _) => ScheduleFit(grid);
            grid.FontChanged += (_, _) => ScheduleFit(grid);
            grid.HandleCreated += (_, _) => ScheduleFit(grid);
            grid.SizeChanged += (_, _) => ScheduleFit(grid);
        }

        private static void ScheduleFit(DataGridView grid)
        {
            if (grid.IsDisposed) return;
            if (!grid.IsHandleCreated) return; // HandleCreated sẽ gọi lại
            if (!_fitPending.Add(grid)) return; // đã có lượt chờ, gộp nhiều sự kiện thành 1 lần
            grid.BeginInvoke(new Action(() =>
            {
                _fitPending.Remove(grid);
                FitColumnsToContent(grid);
            }));
        }

        // Độ rộng tối thiểu để tiêu đề không bị "...": nếu tiêu đề được phép xuống dòng thì chỉ
        // cần đủ cho từ dài nhất, ngược lại cần đủ cả dòng.
        private static int HeaderNeed(DataGridView grid, DataGridViewColumn col)
        {
            var style = col.HeaderCell.InheritedStyle;
            string text = col.HeaderText ?? "";
            if (style.WrapMode != DataGridViewTriState.True || text.IndexOf(' ') < 0)
                return col.GetPreferredWidth(DataGridViewAutoSizeColumnMode.ColumnHeader, true);
            var font = style.Font ?? grid.Font;
            int word = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                           .Max(w => TextRenderer.MeasureText(w, font).Width);
            return word + style.Padding.Horizontal + 24; // + chỗ cho mũi tên sắp xếp
        }

        public static void FitColumnsToContent(DataGridView grid)
        {
            if (grid.IsDisposed || grid.Columns.Count == 0) return;

            // Ngân sách: phần bề ngang còn dư sau khi chừa cho mỗi cột Fill tối thiểu 160px,
            // để việc nới cột cố định (mã vạch, ngày...) không đẩy cột quan trọng ra ngoài màn hình.
            var visible = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
            int fillCount = visible.Count(c => c.InheritedAutoSizeMode == DataGridViewAutoSizeColumnMode.Fill);
            int fixedSum = visible.Where(c => c.InheritedAutoSizeMode != DataGridViewAutoSizeColumnMode.Fill).Sum(c => c.Width);
            int budget = fillCount == 0 ? int.MaxValue
                : grid.ClientSize.Width - fixedSum - fillCount * 160;

            foreach (DataGridViewColumn col in grid.Columns)
            {
                if (!col.Visible) continue;
                int header = HeaderNeed(grid, col);
                var mode = col.InheritedAutoSizeMode;
                if (mode == DataGridViewAutoSizeColumnMode.Fill)
                {
                    col.MinimumWidth = Math.Max(col.MinimumWidth, Math.Min(header, 400));
                    // Cột co giãn (tên sản phẩm, khách hàng...) mà hẹp hơn nội dung thì cho xuống dòng
                    // và để hàng tự cao lên, thay vì cắt thành "Lót chuột Corsair M..."
                    int content = col.GetPreferredWidth(DataGridViewAutoSizeColumnMode.DisplayedCellsExceptHeader, true);
                    if (content > col.Width && col.DefaultCellStyle.WrapMode != DataGridViewTriState.True)
                    {
                        col.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                        int minH = Math.Max(44, grid.RowTemplate.Height); // giữ chiều cao hàng đã thiết kế
                        grid.RowTemplate.MinimumHeight = minH;
                        foreach (DataGridViewRow r in grid.Rows) r.MinimumHeight = minH;
                        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
                    }
                    continue;
                }
                if (mode != DataGridViewAutoSizeColumnMode.None && mode != DataGridViewAutoSizeColumnMode.NotSet)
                    continue; // cột đã tự co giãn theo chế độ riêng

                // Tiêu đề luôn được hiện đủ (tiêu đề ngắn, đã cho xuống dòng)
                if (col.Width < header) { budget -= header - col.Width; col.Width = header; }

                int need = Math.Max(header, col.GetPreferredWidth(DataGridViewAutoSizeColumnMode.DisplayedCellsExceptHeader, true));
                need = Math.Min(need, 280); // chặn cột quá dài (ghi chú, địa chỉ...) — phần dư xem bằng tooltip
                int grow = Math.Min(need - col.Width, Math.Max(0, budget));
                if (grow > 0) { col.Width += grow; budget -= grow; }
            }
        }

        /// <summary>
        /// Vẽ chip trạng thái bo góc dạng viên thuốc cho cột trạng thái trong CellPainting.
        /// </summary>
        public static void PaintStatusCell(DataGridViewCellPaintingEventArgs e, string text, Color bg, Color textColor)
        {
            e.PaintBackground(e.ClipBounds, true);

            if (!string.IsNullOrEmpty(text) && e.Graphics != null)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                var textSize = TextRenderer.MeasureText(text, InvoiceTheme.SmallFont);
                int chipWidth = textSize.Width + 18;
                int chipHeight = 26;
                int chipX = e.CellBounds.X + (e.CellBounds.Width - chipWidth) / 2;
                int chipY = e.CellBounds.Y + (e.CellBounds.Height - chipHeight) / 2;

                var rect = new Rectangle(chipX, chipY, chipWidth, chipHeight);
                using (var path = CreateRoundedRectanglePath(rect, 13))
                using (var brush = new SolidBrush(bg))
                {
                    g.FillPath(brush, path);
                }

                TextRenderer.DrawText(
                    g,
                    text,
                    InvoiceTheme.SmallFont,
                    rect,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            e.Handled = true;
        }

        private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedRectanglePath(Rectangle rect, int radius)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
