using BLL.DTOs.Payroll;
using BLL.Services.Interfaces;
using Common.Enums;
using GUI.Themes;
using GUI.Utils;
using Microsoft.Extensions.DependencyInjection;
using HopeRoundButton = ReaLTaiizor.Controls.HopeRoundButton;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GUI.Forms.HumanResource
{
    [DesignerCategory("Code")]
    public class PayrollManagementForm : Form
    {
        private readonly IServiceScopeFactory _scopeFactory;

        // KPI Cards
        private readonly Label _lblTotalAnnualExpense = new();
        private readonly Label _lblLatestPayrollExpense = new();
        private readonly Label _lblTotalPayrolls = new();
        private readonly Label _lblDraftPayrolls = new();

        // Filters & Controls
        private readonly ComboBox _cboYear = new();
        private readonly ComboBox _cboStatus = new();
        private readonly DataGridView _grid = new();
        private readonly Label _lblCount = new();

        // Buttons
        private readonly HopeRoundButton _btnCreatePayroll = new();
        private readonly HopeRoundButton _btnRecalculate = new();
        private readonly HopeRoundButton _btnFinalize = new();
        private readonly HopeRoundButton _btnViewDetail = new();
        private readonly HopeRoundButton _btnExportExcel = new();
        private readonly HopeRoundButton _btnExportPdf = new();
        private readonly HopeRoundButton _btnDelete = new();
        private readonly HopeRoundButton _btnRefresh = new();

        private List<PayrollSummaryDto> _payrolls = new();

        public PayrollManagementForm(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;

            Text = "Quản lý Bảng lương Nhân viên";
            Font = new Font("Segoe UI", 10F);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(this.S(1200), this.S(720));
            MinimumSize = new Size(this.S(1000), this.S(600));
            BackColor = AppTheme.Background;

            BuildUi();
            Load += async (_, _) => await LoadDataAsync();
        }

        private int S(int px) => (int)Math.Round(px * DeviceDpi / 96.0);

        private void BuildUi()
        {
            var page = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(S(24), S(16), S(24), S(22)),
                BackColor = AppTheme.Background
            };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, S(78)));   // Header
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, S(88)));   // KPI Cards
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));      // Content Card

            // 1. Header (Kho style)
            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Background,
                Margin = Padding.Empty
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(440)));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var titles = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = AppTheme.Background,
                Margin = Padding.Empty
            };
            titles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            titles.RowStyles.Add(new RowStyle(SizeType.Absolute, S(46)));
            titles.RowStyles.Add(new RowStyle(SizeType.Absolute, S(26)));
            titles.Controls.Add(UiKit.MakeLabel("Quản lý bảng lương nhân viên", new Font("Segoe UI Semibold", 17F),
                AppTheme.TextDark, ContentAlignment.BottomLeft), 0, 0);
            titles.Controls.Add(UiKit.MakeLabel("Lập bảng lương hàng tháng, tính lương tự động từ dữ liệu chấm công và chốt lương",
                new Font("Segoe UI", 9.5F), AppTheme.TextMuted, ContentAlignment.TopLeft), 0, 1);

            var topActions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = AppTheme.Background,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(24), 0, S(4))
            };
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
            topActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            UiKit.ConfigButton(_btnCreatePayroll, "+ Lập bảng lương", ReaLTaiizor.Util.HopeButtonType.Primary,
                async (_, _) => await PromptCreatePayrollAsync(), this);
            UiKit.ConfigButton(_btnExportExcel, "Xuất Excel", ReaLTaiizor.Util.HopeButtonType.Success,
                async (_, _) => await ExportExcelAsync(), this);
            UiKit.ConfigButton(_btnExportPdf, "Xuất PDF", ReaLTaiizor.Util.HopeButtonType.Danger,
                async (_, _) => await ExportPdfAsync(), this);

            topActions.Controls.Add(_btnCreatePayroll, 0, 0);
            topActions.Controls.Add(_btnExportExcel, 1, 0);
            topActions.Controls.Add(_btnExportPdf, 2, 0);

            header.Controls.Add(titles, 0, 0);
            header.Controls.Add(topActions, 1, 0);

            // 2. KPI Cards Panel (Kho RoundedPanel)
            var kpiCard = new RoundedPanel
            {
                Radius = S(14),
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Margin = new Padding(0, 0, 0, S(14)),
                Padding = new Padding(S(16), S(6), S(16), S(6))
            };
            var kpiTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            for (int i = 0; i < 4; i++) kpiTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            kpiTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            kpiTable.Controls.Add(CreateKpiItem("TỔNG CHI LƯƠNG NĂM", _lblTotalAnnualExpense, "0 đ", AppTheme.Primary), 0, 0);
            kpiTable.Controls.Add(CreateKpiItem("KỲ LƯƠNG GẦN NHẤT", _lblLatestPayrollExpense, "0 đ", Color.FromArgb(16, 185, 129)), 1, 0);
            kpiTable.Controls.Add(CreateKpiItem("TỔNG SỐ KỲ LƯƠNG", _lblTotalPayrolls, "0 kỳ", Color.FromArgb(99, 102, 241)), 2, 0);
            kpiTable.Controls.Add(CreateKpiItem("BẢN NHÁP CHƯA CHỐT", _lblDraftPayrolls, "0 kỳ", Color.FromArgb(245, 158, 11)), 3, 0);
            kpiCard.Controls.Add(kpiTable);

            // 3. Content Card (Kho RoundedPanel)
            var contentCard = new RoundedPanel
            {
                Radius = S(14),
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Padding = new Padding(S(18)),
                Margin = Padding.Empty
            };
            var contentTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            contentTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            contentTable.RowStyles.Add(new RowStyle(SizeType.Absolute, S(52)));  // Toolbar
            contentTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));     // Grid
            contentTable.RowStyles.Add(new RowStyle(SizeType.Absolute, S(28)));  // Summary / Count

            // Toolbar: Left (Filters) | Right (Action Buttons)
            var toolbar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Surface,
                Margin = new Padding(0, 0, 0, S(8))
            };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(660)));
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Left Filters
            var filterFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(4), 0, 0)
            };
            var lblYear = new Label
            {
                Text = "Năm:",
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, S(8), S(4), 0)
            };
            _cboYear.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboYear.Font = new Font("Segoe UI", 9.5F);
            _cboYear.Size = new Size(S(90), S(34));
            int currentYear = DateTime.Now.Year;
            _cboYear.Items.Clear();
            for (int y = currentYear - 3; y <= currentYear + 1; y++) _cboYear.Items.Add(y);
            _cboYear.SelectedItem = currentYear;
            _cboYear.SelectedIndexChanged += async (_, _) => await LoadDataAsync();

            var lblStatus = new Label
            {
                Text = "Trạng thái:",
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(S(16), S(8), S(4), 0)
            };
            _cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboStatus.Font = new Font("Segoe UI", 9.5F);
            _cboStatus.Size = new Size(S(130), S(34));
            _cboStatus.Items.Clear();
            _cboStatus.Items.AddRange(new object[] { "Tất cả", "Bản nháp", "Đã chốt" });
            _cboStatus.SelectedIndex = 0;
            _cboStatus.SelectedIndexChanged += (_, _) => FilterData();

            filterFlow.Controls.AddRange(new Control[] { lblYear, _cboYear, lblStatus, _cboStatus });

            // Right Action Buttons in a dedicated TableLayoutPanel (no wrapping, no clipping!)
            var actionTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 5,
                RowCount = 1,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(2), 0, S(2))
            };
            actionTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(155))); // Chốt bảng lương
            actionTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(145))); // Tính lại lương
            actionTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(130))); // Xem chi tiết
            actionTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(110))); // Xóa nháp
            actionTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(110))); // Làm mới
            actionTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            UiKit.ConfigButton(_btnFinalize, "Chốt bảng lương", ReaLTaiizor.Util.HopeButtonType.Success,
                async (_, _) => await FinalizePayrollAsync(), this);
            UiKit.ConfigButton(_btnRecalculate, "Tính lại lương", ReaLTaiizor.Util.HopeButtonType.Primary,
                async (_, _) => await RecalculatePayrollAsync(), this);
            UiKit.ConfigButton(_btnViewDetail, "Xem chi tiết", ReaLTaiizor.Util.HopeButtonType.Primary,
                (_, _) => ViewPayrollDetail(), this);
            UiKit.ConfigButton(_btnDelete, "Xóa nháp", ReaLTaiizor.Util.HopeButtonType.Danger,
                async (_, _) => await DeletePayrollAsync(), this);
            UiKit.ConfigButton(_btnRefresh, "Làm mới", ReaLTaiizor.Util.HopeButtonType.Default,
                async (_, _) => await LoadDataAsync(), this);

            actionTable.Controls.Add(_btnFinalize, 0, 0);
            actionTable.Controls.Add(_btnRecalculate, 1, 0);
            actionTable.Controls.Add(_btnViewDetail, 2, 0);
            actionTable.Controls.Add(_btnDelete, 3, 0);
            actionTable.Controls.Add(_btnRefresh, 4, 0);

            toolbar.Controls.Add(filterFlow, 0, 0);
            toolbar.Controls.Add(actionTable, 1, 0);

            // Grid
            BuildGrid();

            // Record count
            _lblCount.Dock = DockStyle.Fill;
            _lblCount.Margin = Padding.Empty;
            _lblCount.AutoSize = false;
            _lblCount.TextAlign = ContentAlignment.MiddleLeft;
            _lblCount.ForeColor = AppTheme.TextMuted;
            _lblCount.Font = new Font("Segoe UI", 9F);

            contentTable.Controls.Add(toolbar, 0, 0);
            contentTable.Controls.Add(_grid, 0, 1);
            contentTable.Controls.Add(_lblCount, 0, 2);
            contentCard.Controls.Add(contentTable);

            page.Controls.Add(header, 0, 0);
            page.Controls.Add(kpiCard, 0, 1);
            page.Controls.Add(contentCard, 0, 2);
            Controls.Add(page);
        }

        private Control CreateKpiItem(string title, Label lblValue, string defaultValue, Color accent)
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Margin = new Padding(S(6), S(2), S(6), S(2)),
                Padding = new Padding(S(12), S(4), S(4), S(4))
            };
            pnl.Paint += (s, e) =>
            {
                using var b = new SolidBrush(accent);
                e.Graphics.FillRectangle(b, 0, S(4), S(4), pnl.Height - S(8));
            };

            var lblT = new Label
            {
                Text = title,
                Font = new Font("Segoe UI Semibold", 8F),
                ForeColor = AppTheme.TextMuted,
                Dock = DockStyle.Top,
                Height = S(20),
                TextAlign = ContentAlignment.BottomLeft
            };

            lblValue.Text = defaultValue;
            lblValue.Font = new Font("Segoe UI", 13.5F, FontStyle.Bold);
            lblValue.ForeColor = accent;
            lblValue.Dock = DockStyle.Fill;
            lblValue.TextAlign = ContentAlignment.MiddleLeft;

            pnl.Controls.Add(lblValue);
            pnl.Controls.Add(lblT);
            return pnl;
        }

        private void BuildGrid()
        {
            UiKit.StyleGrid(_grid, this, rowHeight: 44);

            _grid.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "#", Width = S(50), Visible = false },
                new DataGridViewTextBoxColumn { Name = "Period", HeaderText = "Kỳ lương", Width = S(130) },
                new DataGridViewTextBoxColumn { Name = "TotalEmployees", HeaderText = "Số nhân viên", Width = S(115) },
                new DataGridViewTextBoxColumn { Name = "TotalGrossSalary", HeaderText = "Tổng lương gộp", Width = S(140) },
                new DataGridViewTextBoxColumn { Name = "TotalDeductions", HeaderText = "Tổng giảm trừ", Width = S(130) },
                new DataGridViewTextBoxColumn { Name = "TotalNetSalary", HeaderText = "Thực lĩnh", Width = S(150) },
                new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Trạng thái", Width = S(120) },
                new DataGridViewTextBoxColumn { Name = "CreatedAt", HeaderText = "Ngày lập", Width = S(120) },
                new DataGridViewTextBoxColumn { Name = "FinalizedAt", HeaderText = "Ngày chốt", Width = S(120) },
                new DataGridViewTextBoxColumn { Name = "Note", HeaderText = "Ghi chú", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill }
            });

            _grid.Columns["TotalEmployees"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns["TotalGrossSalary"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns["TotalDeductions"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns["TotalNetSalary"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns["TotalNetSalary"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);

            _grid.CellPainting += Grid_CellPainting;
            _grid.CellDoubleClick += (_, _) => ViewPayrollDetail();
            _grid.SelectionChanged += (_, _) => UpdateButtonStates();
        }

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            if (_grid.Columns[e.ColumnIndex].Name == "Status" && e.Value != null)
            {
                e.PaintBackground(e.CellBounds, true);

                string statusText = e.Value.ToString() ?? "";
                bool isFinalized = statusText.Contains("Đã chốt");

                Color pillBg = isFinalized ? Color.FromArgb(209, 250, 229) : Color.FromArgb(254, 243, 199);
                Color pillText = isFinalized ? Color.FromArgb(6, 95, 70) : Color.FromArgb(146, 64, 14);

                var badgeRect = new Rectangle(e.CellBounds.X + S(8), e.CellBounds.Y + S(8), e.CellBounds.Width - S(16), e.CellBounds.Height - S(16));
                using var path = GetRoundedRect(badgeRect, S(6));
                using var bgBrush = new SolidBrush(pillBg);
                using var textBrush = new SolidBrush(pillText);

                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(bgBrush, path);

                using var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                using var font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                e.Graphics.DrawString(statusText, font, textBrush, badgeRect, sf);

                e.Handled = true;
            }
        }

        private GraphicsPath GetRoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private async Task LoadDataAsync()
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                using var scope = _scopeFactory.CreateScope();
                var payrollService = scope.ServiceProvider.GetRequiredService<IPayrollService>();

                int selectedYear = _cboYear.SelectedItem is int y ? y : DateTime.Now.Year;
                _payrolls = (await payrollService.GetPayrollsAsync(selectedYear)).ToList();

                UpdateKpis();
                FilterData();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi tải danh sách bảng lương: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void UpdateKpis()
        {
            decimal totalAnnual = _payrolls.Sum(p => p.TotalNetAmount);
            var latest = _payrolls.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).FirstOrDefault();
            int totalCount = _payrolls.Count;
            int draftCount = _payrolls.Count(p => p.Status == PayrollStatus.Draft);

            _lblTotalAnnualExpense.Text = $"{totalAnnual:N0} đ";
            _lblLatestPayrollExpense.Text = latest != null ? $"{latest.TotalNetAmount:N0} đ" : "0 đ";
            _lblTotalPayrolls.Text = $"{totalCount} kỳ";
            _lblDraftPayrolls.Text = $"{draftCount} kỳ";

            if (draftCount > 0)
            {
                _lblDraftPayrolls.ForeColor = Color.FromArgb(220, 38, 38);
            }
            else
            {
                _lblDraftPayrolls.ForeColor = Color.FromArgb(16, 185, 129);
            }
        }

        private void FilterData()
        {
            var list = _payrolls.AsEnumerable();

            if (_cboStatus.SelectedIndex == 1) // Bản nháp
                list = list.Where(p => p.Status == PayrollStatus.Draft);
            else if (_cboStatus.SelectedIndex == 2) // Đã chốt
                list = list.Where(p => p.Status == PayrollStatus.Finalized);

            var filtered = list.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).ToList();

            _grid.Rows.Clear();
            foreach (var item in filtered)
            {
                decimal totalDeduct = item.TotalGrossAmount - item.TotalNetAmount;
                int rowIndex = _grid.Rows.Add(
                    item.Id,
                    item.PeriodText,
                    $"{item.TotalEmployees} người",
                    $"{item.TotalGrossAmount:N0} đ",
                    $"{totalDeduct:N0} đ",
                    $"{item.TotalNetAmount:N0} đ",
                    item.Status == PayrollStatus.Finalized ? "Đã chốt" : "Bản nháp",
                    item.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                    item.FinalizedAt?.ToString("dd/MM/yyyy HH:mm") ?? "—",
                    item.Note ?? ""
                );

                _grid.Rows[rowIndex].Tag = item;
            }

            _lblCount.Text = $"Hiển thị {filtered.Count} kỳ lương";
            UpdateButtonStates();
        }

        private PayrollSummaryDto? GetSelectedPayroll()
        {
            if (_grid.CurrentRow?.Tag is PayrollSummaryDto payroll)
                return payroll;
            return null;
        }

        private void UpdateButtonStates()
        {
            var selected = GetSelectedPayroll();
            bool hasSelection = selected != null;
            bool isDraft = selected?.Status == PayrollStatus.Draft;

            _btnRecalculate.Enabled = hasSelection && isDraft;
            _btnFinalize.Enabled = hasSelection && isDraft;
            _btnDelete.Enabled = hasSelection && isDraft;
            _btnViewDetail.Enabled = hasSelection;
            _btnExportExcel.Enabled = hasSelection;
            _btnExportPdf.Enabled = hasSelection;
        }

        private async Task PromptCreatePayrollAsync()
        {
            using var dlg = new Form
            {
                Text = "Tạo Bảng Lương Mới",
                Font = new Font("Segoe UI", 9.5F),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                ClientSize = new Size(S(420), S(310)),
                BackColor = Color.White
            };

            var lblT = new Label
            {
                Text = "THIẾT LẬP KỲ LƯƠNG",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = AppTheme.Primary,
                Location = new Point(S(24), S(16)),
                AutoSize = true
            };

            var lblMonth = new Label { Text = "Tháng:", Location = new Point(S(24), S(58)), AutoSize = true };
            var numMonth = new NumericUpDown
            {
                Location = new Point(S(24), S(82)),
                Size = new Size(S(170), S(30)),
                Minimum = 1,
                Maximum = 12,
                Value = DateTime.Now.Month
            };

            var lblYear = new Label { Text = "Năm:", Location = new Point(S(210), S(58)), AutoSize = true };
            var numYear = new NumericUpDown
            {
                Location = new Point(S(210), S(82)),
                Size = new Size(S(170), S(30)),
                Minimum = 2020,
                Maximum = 2030,
                Value = DateTime.Now.Year
            };

            var lblStandardDays = new Label { Text = "Số ngày công chuẩn:", Location = new Point(S(24), S(125)), AutoSize = true };
            var numStandardDays = new NumericUpDown
            {
                Location = new Point(S(24), S(149)),
                Size = new Size(S(356), S(30)),
                Minimum = 20,
                Maximum = 31,
                Value = 26
            };

            var lblNote = new Label { Text = "Ghi chú kỳ lương:", Location = new Point(S(24), S(190)), AutoSize = true };
            var txtNote = new TextBox
            {
                Location = new Point(S(24), S(214)),
                Size = new Size(S(356), S(30)),
                Text = $"Bảng lương tháng {DateTime.Now.Month}/{DateTime.Now.Year}"
            };

            var btnSubmit = new HopeRoundButton
            {
                Text = "Tạo Bảng Lương",
                Size = new Size(S(150), S(38)),
                Location = new Point(S(230), S(258)),
                TextColor = Color.White,
                PrimaryColor = AppTheme.Primary,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };

            var btnCancel = new HopeRoundButton
            {
                Text = "Hủy bỏ",
                Size = new Size(S(100), S(38)),
                Location = new Point(S(120), S(258)),
                TextColor = Color.White,
                PrimaryColor = Color.FromArgb(156, 163, 175),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };

            btnCancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
            btnSubmit.Click += (_, _) =>
            {
                dlg.DialogResult = DialogResult.OK;
            };

            dlg.Controls.AddRange(new Control[] { lblT, lblMonth, numMonth, lblYear, numYear, lblStandardDays, numStandardDays, lblNote, txtNote, btnSubmit, btnCancel });

            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    Cursor = Cursors.WaitCursor;
                    using var scope = _scopeFactory.CreateScope();
                    var payrollService = scope.ServiceProvider.GetRequiredService<IPayrollService>();

                    var request = new GeneratePayrollRequestDto
                    {
                        Month = (int)numMonth.Value,
                        Year = (int)numYear.Value,
                        StandardWorkDays = (int)numStandardDays.Value,
                        Note = txtNote.Text.Trim()
                    };

                    int currentUserId = AppSession.CurrentUserId ?? 1;
                    await payrollService.GeneratePayrollAsync(request, currentUserId);
                    MessageBox.Show($"Đã tạo thành công bảng lương Tháng {request.Month}/{request.Year}!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await LoadDataAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi tạo bảng lương: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    Cursor = Cursors.Default;
                }
            }
        }

        private async Task RecalculatePayrollAsync()
        {
            var selected = GetSelectedPayroll();
            if (selected == null) return;

            var confirm = MessageBox.Show(
                $"Bạn có chắc chắn muốn tính toán lại công và lương cho kỳ lương {selected.PeriodText}?\n(Dữ liệu ngày công và lương tạm tính sẽ được đồng bộ từ chấm công mới nhất)",
                "Xác nhận tính lại",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            try
            {
                Cursor = Cursors.WaitCursor;
                using var scope = _scopeFactory.CreateScope();
                var payrollService = scope.ServiceProvider.GetRequiredService<IPayrollService>();

                await payrollService.RecalculatePayrollAsync(selected.Id);
                MessageBox.Show("Đã tính toán lại công và lương thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadDataAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi tính lại bảng lương: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private async Task FinalizePayrollAsync()
        {
            var selected = GetSelectedPayroll();
            if (selected == null) return;

            var confirm = MessageBox.Show(
                $"CHÚ Ý: Sau khi chốt, bảng lương {selected.PeriodText} sẽ bị KHÓA hoàn toàn và không thể điều chỉnh hoặc xóa.\n\nBạn có chắc chắn muốn CHỐT kỳ lương này?",
                "Xác nhận chốt bảng lương",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            try
            {
                Cursor = Cursors.WaitCursor;
                using var scope = _scopeFactory.CreateScope();
                var payrollService = scope.ServiceProvider.GetRequiredService<IPayrollService>();

                int currentUserId = AppSession.CurrentUserId ?? 1;
                await payrollService.FinalizePayrollAsync(selected.Id, currentUserId);
                MessageBox.Show("Bảng lương đã được chốt thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadDataAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi chốt bảng lương: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private async Task DeletePayrollAsync()
        {
            var selected = GetSelectedPayroll();
            if (selected == null) return;

            if (selected.Status == PayrollStatus.Finalized)
            {
                MessageBox.Show("Không thể xóa bảng lương đã chốt!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Bạn có chắc chắn muốn xóa bản nháp bảng lương {selected.PeriodText}?",
                "Xác nhận xóa",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            try
            {
                Cursor = Cursors.WaitCursor;
                using var scope = _scopeFactory.CreateScope();
                var payrollService = scope.ServiceProvider.GetRequiredService<IPayrollService>();

                await payrollService.DeletePayrollAsync(selected.Id);
                MessageBox.Show("Đã xóa bản nháp bảng lương thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadDataAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi xóa bảng lương: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void ViewPayrollDetail()
        {
            var selected = GetSelectedPayroll();
            if (selected == null) return;

            using var dlg = new PayrollDetailForm(_scopeFactory, selected.Id);
            dlg.ShowDialog(this);
            _ = LoadDataAsync();
        }

        private async Task ExportExcelAsync()
        {
            var selected = GetSelectedPayroll();
            if (selected == null) return;

            using var sfd = new SaveFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"BangLuong_Thang_{selected.Month:D2}_{selected.Year}.xlsx",
                Title = "Xuất Bảng Lương Ra Excel"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    Cursor = Cursors.WaitCursor;
                    using var scope = _scopeFactory.CreateScope();
                    var payrollService = scope.ServiceProvider.GetRequiredService<IPayrollService>();
                    var exportService = scope.ServiceProvider.GetRequiredService<IReportExportService>();

                    var details = await payrollService.GetPayrollDetailsAsync(selected.Id);
                    exportService.ExportPayrollReportToExcel(sfd.FileName, selected, details);

                    MessageBox.Show("Xuất file Excel thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi xuất Excel: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    Cursor = Cursors.Default;
                }
            }
        }

        private async Task ExportPdfAsync()
        {
            var selected = GetSelectedPayroll();
            if (selected == null) return;

            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Document (*.pdf)|*.pdf",
                FileName = $"BangLuong_Thang_{selected.Month:D2}_{selected.Year}.pdf",
                Title = "Xuất Bảng Lương Ra PDF"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    Cursor = Cursors.WaitCursor;
                    using var scope = _scopeFactory.CreateScope();
                    var payrollService = scope.ServiceProvider.GetRequiredService<IPayrollService>();
                    var exportService = scope.ServiceProvider.GetRequiredService<IReportExportService>();

                    var details = await payrollService.GetPayrollDetailsAsync(selected.Id);
                    exportService.ExportPayrollReportToPdf(sfd.FileName, selected, details);

                    MessageBox.Show("Xuất file PDF thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi xuất PDF: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    Cursor = Cursors.Default;
                }
            }
        }
    }
}
