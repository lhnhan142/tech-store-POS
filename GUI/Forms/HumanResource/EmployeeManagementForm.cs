using BLL.DTOs.Employee;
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
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GUI.Forms.HumanResource
{
    [DesignerCategory("Code")]
    public class EmployeeManagementForm : Form
    {
        private readonly IServiceScopeFactory _scopeFactory;

        // Controls lọc & tìm kiếm
        private readonly TextBox _txtSearch = new();
        private readonly ComboBox _cboPosition = new();
        private readonly ComboBox _cboStatus = new();
        private readonly HopeRoundButton _btnSearch = new();
        private readonly HopeRoundButton _btnReload = new();
        private readonly HopeRoundButton _btnAdd = new();
        private readonly HopeRoundButton _btnEdit = new();
        private readonly HopeRoundButton _btnToggleStatus = new();
        private readonly HopeRoundButton _btnExportExcel = new();
        private readonly HopeRoundButton _btnExportPdf = new();

        private readonly DataGridView _grid = new();
        private readonly Label _lblSummary = new();

        private List<EmployeeListItemDto> _currentEmployees = new();

        public EmployeeManagementForm(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;

            Text = "Quản lý Hồ sơ Nhân viên";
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
                RowCount = 2,
                Padding = new Padding(S(24), S(16), S(24), S(22)),
                BackColor = AppTheme.Background
            };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, S(78)));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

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
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(430)));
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
            titles.Controls.Add(UiKit.MakeLabel("Quản lý hồ sơ nhân viên", new Font("Segoe UI Semibold", 17F),
                AppTheme.TextDark, ContentAlignment.BottomLeft), 0, 0);
            titles.Controls.Add(UiKit.MakeLabel("Thêm mới, cập nhật hồ sơ nhân sự, chức vụ và trạng thái công tác",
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
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
            topActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            UiKit.ConfigButton(_btnAdd, "+ Thêm nhân viên", ReaLTaiizor.Util.HopeButtonType.Primary,
                async (_, _) => await AddEmployeeAsync(), this);
            UiKit.ConfigButton(_btnExportExcel, "Xuất Excel", ReaLTaiizor.Util.HopeButtonType.Success,
                (_, _) => ExportExcel(), this);
            UiKit.ConfigButton(_btnExportPdf, "Xuất PDF", ReaLTaiizor.Util.HopeButtonType.Danger,
                (_, _) => ExportPdf(), this);

            topActions.Controls.Add(_btnAdd, 0, 0);
            topActions.Controls.Add(_btnExportExcel, 1, 0);
            topActions.Controls.Add(_btnExportPdf, 2, 0);

            header.Controls.Add(titles, 0, 0);
            header.Controls.Add(topActions, 1, 0);

            // 2. Main Card (Kho RoundedPanel)
            var card = new RoundedPanel
            {
                Radius = S(14),
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Padding = new Padding(S(18)),
                Margin = Padding.Empty
            };

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, S(52)));  // Filter
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));     // Grid
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, S(46)));  // Bottom actions

            // Filters
            var pnlFilter = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = AppTheme.Surface,
                Margin = new Padding(0, 0, 0, S(8)),
                Padding = new Padding(0, S(2), 0, 0)
            };

            _txtSearch.PlaceholderText = "Tìm theo mã NV, họ tên, SĐT...";
            _txtSearch.Size = new Size(S(240), S(32));
            _txtSearch.Font = new Font("Segoe UI", 9.5F);
            _txtSearch.Margin = new Padding(0, S(4), S(8), 0);
            _txtSearch.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) await LoadDataAsync(); };

            _cboPosition.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboPosition.Font = new Font("Segoe UI", 9.5F);
            _cboPosition.Size = new Size(S(160), S(32));
            _cboPosition.Margin = new Padding(0, S(4), S(8), 0);
            _cboPosition.Items.Clear();
            _cboPosition.Items.Add("Tất cả chức vụ");
            _cboPosition.SelectedIndex = 0;
            _cboPosition.SelectedIndexChanged += async (_, _) => await LoadDataAsync();

            _cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboStatus.Font = new Font("Segoe UI", 9.5F);
            _cboStatus.Size = new Size(S(150), S(32));
            _cboStatus.Margin = new Padding(0, S(4), S(8), 0);
            _cboStatus.Items.Clear();
            _cboStatus.Items.AddRange(new object[] { "Tất cả trạng thái", "Đang làm việc", "Tạm nghỉ", "Đã thôi việc" });
            _cboStatus.SelectedIndex = 0;
            _cboStatus.SelectedIndexChanged += async (_, _) => await LoadDataAsync();

            _btnSearch.Text = "Tìm kiếm";
            _btnSearch.Size = new Size(S(90), S(34));
            _btnSearch.Font = new Font("Segoe UI Semibold", 9F);
            _btnSearch.Margin = new Padding(0, S(3), S(6), 0);
            _btnSearch.PrimaryColor = Color.FromArgb(75, 85, 99);
            _btnSearch.TextColor = Color.White;
            _btnSearch.Click += async (_, _) => await LoadDataAsync();

            _btnReload.Text = "Làm mới";
            _btnReload.Size = new Size(S(90), S(34));
            _btnReload.Font = new Font("Segoe UI Semibold", 9F);
            _btnReload.Margin = new Padding(0, S(3), S(6), 0);
            _btnReload.PrimaryColor = Color.FromArgb(229, 231, 235);
            _btnReload.TextColor = Color.FromArgb(55, 65, 81);
            _btnReload.Click += async (_, _) =>
            {
                _txtSearch.Clear();
                _cboPosition.SelectedIndex = 0;
                _cboStatus.SelectedIndex = 0;
                await LoadDataAsync();
            };

            pnlFilter.Controls.AddRange(new Control[] { _txtSearch, _cboPosition, _cboStatus, _btnSearch, _btnReload });

            // Grid
            UiKit.StyleGrid(_grid, this, 42);
            _grid.AllowUserToResizeColumns = true;
            _grid.DoubleClick += async (_, _) => await EditEmployeeAsync();
            ConfigureGridColumns();

            // Bottom bar
            var bottomTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Surface,
                Margin = new Padding(0, S(6), 0, 0)
            };
            bottomTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottomTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(280)));
            bottomTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _lblSummary.Font = new Font("Segoe UI", 9F);
            _lblSummary.ForeColor = AppTheme.TextMuted;
            _lblSummary.Dock = DockStyle.Fill;
            _lblSummary.TextAlign = ContentAlignment.MiddleLeft;
            _lblSummary.UseMnemonic = false;

            var bottomActions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            bottomActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            bottomActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            bottomActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            UiKit.ConfigButton(_btnToggleStatus, "Đổi trạng thái", ReaLTaiizor.Util.HopeButtonType.Warning,
                async (_, _) => await ToggleStatusAsync(), this);
            UiKit.ConfigButton(_btnEdit, "Sửa hồ sơ", ReaLTaiizor.Util.HopeButtonType.Primary,
                async (_, _) => await EditEmployeeAsync(), this);

            bottomActions.Controls.Add(_btnToggleStatus, 0, 0);
            bottomActions.Controls.Add(_btnEdit, 1, 0);

            bottomTable.Controls.Add(_lblSummary, 0, 0);
            bottomTable.Controls.Add(bottomActions, 1, 0);

            body.Controls.Add(pnlFilter, 0, 0);
            body.Controls.Add(_grid, 0, 1);
            body.Controls.Add(bottomTable, 0, 2);
            card.Controls.Add(body);

            page.Controls.Add(header, 0, 0);
            page.Controls.Add(card, 0, 1);
            Controls.Add(page);
        }

        private void ConfigureGridColumns()
        {
            _grid.Columns.Clear();

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColId",
                HeaderText = "ID",
                DataPropertyName = nameof(EmployeeListItemDto.Id),
                Visible = false
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColCode",
                HeaderText = "MÃ NV",
                DataPropertyName = nameof(EmployeeListItemDto.EmployeeCode),
                Width = S(85)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColName",
                HeaderText = "HỌ VÀ TÊN",
                DataPropertyName = nameof(EmployeeListItemDto.FullName),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = S(160)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColPos",
                HeaderText = "CHỨC VỤ",
                DataPropertyName = nameof(EmployeeListItemDto.Position),
                Width = S(140)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColPhone",
                HeaderText = "SỐ ĐIỆN THOẠI",
                DataPropertyName = nameof(EmployeeListItemDto.PhoneNumber),
                Width = S(120)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColEmail",
                HeaderText = "EMAIL",
                DataPropertyName = nameof(EmployeeListItemDto.Email),
                Width = S(160)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColSalary",
                HeaderText = "LƯƠNG CƠ BẢN",
                DataPropertyName = nameof(EmployeeListItemDto.BaseSalary),
                Width = S(120),
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Format = "N0",
                    Alignment = DataGridViewContentAlignment.MiddleRight
                }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColAllowance",
                HeaderText = "PHỤ CẤP",
                DataPropertyName = nameof(EmployeeListItemDto.Allowance),
                Width = S(100),
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Format = "N0",
                    Alignment = DataGridViewContentAlignment.MiddleRight
                }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColStatus",
                HeaderText = "TRẠNG THÁI",
                DataPropertyName = nameof(EmployeeListItemDto.StatusText),
                Width = S(120)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColHireDate",
                HeaderText = "NGÀY VÀO LÀM",
                DataPropertyName = nameof(EmployeeListItemDto.HireDate),
                Width = S(110),
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Format = "dd/MM/yyyy",
                    Alignment = DataGridViewContentAlignment.MiddleCenter
                }
            });

            // Vẽ viền pill cho ô trạng thái
            _grid.CellPainting += Grid_CellPainting;
        }

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == _grid.Columns["ColStatus"].Index)
            {
                e.PaintBackground(e.ClipBounds, true);

                string statusText = e.Value?.ToString() ?? string.Empty;
                var (bg, fg) = statusText switch
                {
                    "Đang làm việc" => (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 101, 52)), // Xanh lá
                    "Tạm nghỉ" => (Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14)),     // Vàng cam
                    "Đã thôi việc" => (Color.FromArgb(243, 244, 246), Color.FromArgb(107, 114, 128)), // Xám
                    _ => (Color.FromArgb(243, 244, 246), Color.Black)
                };

                using var brush = new SolidBrush(bg);
                var bounds = new Rectangle(e.CellBounds.X + S(6), e.CellBounds.Y + S(8), e.CellBounds.Width - S(12), e.CellBounds.Height - S(16));
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                using var path = new System.Drawing.Drawing2D.GraphicsPath();
                int r = bounds.Height;
                path.AddArc(bounds.X, bounds.Y, r, r, 90, 180);
                path.AddArc(bounds.Right - r, bounds.Y, r, r, 270, 180);
                path.CloseFigure();
                e.Graphics.FillPath(brush, path);

                using var textBrush = new SolidBrush(fg);
                using var font = new Font("Segoe UI Semibold", 8.5F);
                var size = e.Graphics.MeasureString(statusText, font);
                e.Graphics.DrawString(statusText, font, textBrush,
                    bounds.X + (bounds.Width - size.Width) / 2,
                    bounds.Y + (bounds.Height - size.Height) / 2);

                e.Handled = true;
            }
        }

        private async Task LoadDataAsync()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<IEmployeeService>();

                // Nạp danh mục chức vụ nếu chưa có
                if (_cboPosition.Items.Count <= 1)
                {
                    var positions = await svc.GetPositionsAsync();
                    foreach (var p in positions) _cboPosition.Items.Add(p);
                }

                string? keyword = string.IsNullOrWhiteSpace(_txtSearch.Text) ? null : _txtSearch.Text.Trim();
                string? position = _cboPosition.SelectedIndex > 0 ? _cboPosition.Text : null;
                EmployeeStatus? status = _cboStatus.SelectedIndex > 0 ? (EmployeeStatus)(_cboStatus.SelectedIndex - 1) : null;

                var list = await svc.GetAllAsync(keyword, position, status);
                _currentEmployees = list.ToList();

                _grid.DataSource = _currentEmployees;

                int total = _currentEmployees.Count;
                int active = _currentEmployees.Count(e => e.Status == EmployeeStatus.Active);
                _lblSummary.Text = $"Hiển thị: {total} nhân viên  |  Đang làm việc: {active}  |  Tạm nghỉ/Thôi việc: {total - active}";
            }
            catch (Exception ex)
            {
                UiHelper.HandleException(ex);
            }
        }

        private async Task AddEmployeeAsync()
        {
            using var dlg = new EmployeeDetailForm(_scopeFactory);
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                await LoadDataAsync();
            }
        }

        private async Task EditEmployeeAsync()
        {
            if (_grid.CurrentRow?.DataBoundItem is not EmployeeListItemDto item)
            {
                MessageBox.Show("Vui lòng chọn nhân viên cần chỉnh sửa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new EmployeeDetailForm(_scopeFactory, item.Id);
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                await LoadDataAsync();
            }
        }

        private async Task ToggleStatusAsync()
        {
            if (_grid.CurrentRow?.DataBoundItem is not EmployeeListItemDto item)
            {
                MessageBox.Show("Vui lòng chọn nhân viên.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var nextStatus = item.Status == EmployeeStatus.Active ? EmployeeStatus.Resigned : EmployeeStatus.Active;
            string actionName = nextStatus == EmployeeStatus.Resigned ? "chuyển sang trạng thái [ĐÃ THÔI VIỆC]" : "kích hoạt lại trạng thái [ĐANG LÀM VIỆC]";

            var ask = MessageBox.Show($"Bạn có chắc chắn muốn {actionName} cho nhân viên: {item.FullName} ({item.EmployeeCode})?",
                "Xác nhận đổi trạng thái", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (ask != DialogResult.Yes) return;

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<IEmployeeService>();
                await svc.UpdateStatusAsync(item.Id, nextStatus);
                await LoadDataAsync();
            }
            catch (Exception ex)
            {
                UiHelper.HandleException(ex);
            }
        }

        private void ExportExcel()
        {
            if (_currentEmployees.Count == 0)
            {
                MessageBox.Show("Không có dữ liệu nhân viên để xuất file.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "Excel Files (*.xlsx)|*.xlsx",
                FileName = $"DanhSachNhanVien_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
            };

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var exp = scope.ServiceProvider.GetRequiredService<IReportExportService>();
                    exp.ExportEmployeeListToExcel(sfd.FileName, _currentEmployees);
                    MessageBox.Show("Xuất báo cáo Excel thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    UiHelper.HandleException(ex);
                }
            }
        }

        private void ExportPdf()
        {
            if (_currentEmployees.Count == 0)
            {
                MessageBox.Show("Không có dữ liệu nhân viên để xuất file.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = $"DanhSachNhanVien_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
            };

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var exp = scope.ServiceProvider.GetRequiredService<IReportExportService>();
                    exp.ExportEmployeeListToPdf(sfd.FileName, _currentEmployees);
                    MessageBox.Show("Xuất báo cáo PDF thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    UiHelper.HandleException(ex);
                }
            }
        }
    }
}
