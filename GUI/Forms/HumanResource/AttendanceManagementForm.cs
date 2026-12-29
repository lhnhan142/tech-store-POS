using BLL.DTOs.Attendance;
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
    public class AttendanceManagementForm : Form
    {
        private readonly IServiceScopeFactory _scopeFactory;

        // Chấm công nhanh
        private readonly ComboBox _cboQuickEmployee = new();
        private readonly HopeRoundButton _btnCheckIn = new();
        private readonly HopeRoundButton _btnCheckOut = new();
        private readonly Label _lblClock = new();
        private readonly System.Windows.Forms.Timer _clockTimer = new();

        // Thẻ KPI
        private readonly Label _lblKpiTotal = new();
        private readonly Label _lblKpiPresent = new();
        private readonly Label _lblKpiLate = new();
        private readonly Label _lblKpiOvertime = new();

        // Bộ lọc lịch sử
        private readonly DateTimePicker _dtpFrom = new();
        private readonly DateTimePicker _dtpTo = new();
        private readonly ComboBox _cboFilterEmployee = new();
        private readonly CheckBox _chkAbnormalOnly = new();
        private readonly HopeRoundButton _btnFilter = new();
        private readonly HopeRoundButton _btnAdjust = new();
        private readonly HopeRoundButton _btnExportExcel = new();
        private readonly HopeRoundButton _btnExportPdf = new();

        private readonly DataGridView _grid = new();
        private List<AttendanceRecordDto> _currentRecords = new();
        private List<EmployeeListItemDto> _employees = new();

        public AttendanceManagementForm(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;

            Text = "Quản lý Chấm công & Ca làm việc";
            Font = new Font("Segoe UI", 10F);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(this.S(1200), this.S(720));
            MinimumSize = new Size(this.S(1000), this.S(600));
            BackColor = AppTheme.Background;

            BuildUi();
            InitClock();
            Load += async (_, _) =>
            {
                await LoadEmployeesAsync();
                await LoadHistoryAsync();
            };
        }

        private int S(int px) => (int)Math.Round(px * DeviceDpi / 96.0);

        private void InitClock()
        {
            _clockTimer.Interval = 1000;
            _clockTimer.Tick += (_, _) =>
            {
                _lblClock.Text = DateTime.Now.ToString("HH:mm:ss - dd/MM/yyyy");
            };
            _clockTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _clockTimer.Stop();
            _clockTimer.Dispose();
            base.OnFormClosed(e);
        }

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
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, S(105)));  // Quick Check-in & KPI
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));      // Grid Card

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
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(280)));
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
            titles.Controls.Add(UiKit.MakeLabel("Quản lý chấm công & ca làm việc", new Font("Segoe UI Semibold", 17F),
                AppTheme.TextDark, ContentAlignment.BottomLeft), 0, 0);
            titles.Controls.Add(UiKit.MakeLabel("Theo dõi lịch sử vào/ra, điểm danh và tổng hợp công của nhân viên",
                new Font("Segoe UI", 9.5F), AppTheme.TextMuted, ContentAlignment.TopLeft), 0, 1);

            var topActions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Background,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(24), 0, S(4))
            };
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            topActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            UiKit.ConfigButton(_btnExportExcel, "Xuất Excel", ReaLTaiizor.Util.HopeButtonType.Success,
                (_, _) => ExportExcel(), this);
            UiKit.ConfigButton(_btnExportPdf, "Xuất PDF", ReaLTaiizor.Util.HopeButtonType.Danger,
                (_, _) => ExportPdf(), this);

            topActions.Controls.Add(_btnExportExcel, 0, 0);
            topActions.Controls.Add(_btnExportPdf, 1, 0);

            header.Controls.Add(titles, 0, 0);
            header.Controls.Add(topActions, 1, 0);

            // 2. Quick Check-in & KPI Dashboard (Kho RoundedPanel)
            var pnlTopDashboard = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Background,
                Margin = new Padding(0, 0, 0, S(14))
            };
            pnlTopDashboard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(510)));
            pnlTopDashboard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pnlTopDashboard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Card Chấm công nhanh bên trái
            var pnlQuick = new RoundedPanel
            {
                Radius = S(14),
                BackColor = AppTheme.Surface,
                Dock = DockStyle.Fill,
                Padding = new Padding(S(16), S(10), S(16), S(10)),
                Margin = new Padding(0, 0, S(14), 0)
            };
            var quickTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            quickTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            quickTable.RowStyles.Add(new RowStyle(SizeType.Absolute, S(28)));
            quickTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var quickHeader = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            quickHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            quickHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            quickHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblQuickTitle = new Label
            {
                Text = "CHẤM CÔNG NHANH HÔM NAY",
                Font = new Font("Segoe UI Semibold", 9F),
                ForeColor = AppTheme.TextDark,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            _lblClock.Font = new Font("Segoe UI Semibold", 9.5F);
            _lblClock.ForeColor = AppTheme.Primary;
            _lblClock.Dock = DockStyle.Fill;
            _lblClock.TextAlign = ContentAlignment.MiddleRight;
            _lblClock.Text = DateTime.Now.ToString("HH:mm:ss - dd/MM/yyyy");

            quickHeader.Controls.Add(lblQuickTitle, 0, 0);
            quickHeader.Controls.Add(_lblClock, 1, 0);

            var quickControls = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(4), 0, 0)
            };
            quickControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
            quickControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
            quickControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
            quickControls.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _cboQuickEmployee.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboQuickEmployee.Font = new Font("Segoe UI", 9.5F);
            _cboQuickEmployee.Dock = DockStyle.Fill;
            _cboQuickEmployee.Margin = new Padding(0, S(3), S(6), 0);

            UiKit.ConfigButton(_btnCheckIn, "Vào ca", ReaLTaiizor.Util.HopeButtonType.Success,
                async (_, _) => await DoCheckInAsync(), this);
            UiKit.ConfigButton(_btnCheckOut, "Tan ca", ReaLTaiizor.Util.HopeButtonType.Warning,
                async (_, _) => await DoCheckOutAsync(), this);

            quickControls.Controls.Add(_cboQuickEmployee, 0, 0);
            quickControls.Controls.Add(_btnCheckIn, 1, 0);
            quickControls.Controls.Add(_btnCheckOut, 2, 0);

            quickTable.Controls.Add(quickHeader, 0, 0);
            quickTable.Controls.Add(quickControls, 0, 1);
            pnlQuick.Controls.Add(quickTable);

            // Card 4 KPI bên phải
            var pnlKpi = new RoundedPanel
            {
                Radius = S(14),
                BackColor = AppTheme.Surface,
                Dock = DockStyle.Fill,
                Padding = new Padding(S(14), S(6), S(14), S(6)),
                Margin = Padding.Empty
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

            kpiTable.Controls.Add(CreateKpiItem("TỔNG CÔNG", _lblKpiTotal, Color.FromArgb(59, 130, 246)), 0, 0);
            kpiTable.Controls.Add(CreateKpiItem("ĐÚNG GIỜ", _lblKpiPresent, Color.FromArgb(22, 163, 74)), 1, 0);
            kpiTable.Controls.Add(CreateKpiItem("ĐI MUỘN", _lblKpiLate, Color.FromArgb(234, 88, 12)), 2, 0);
            kpiTable.Controls.Add(CreateKpiItem("TĂNG CA", _lblKpiOvertime, Color.FromArgb(147, 51, 234)), 3, 0);
            pnlKpi.Controls.Add(kpiTable);

            pnlTopDashboard.Controls.Add(pnlQuick, 0, 0);
            pnlTopDashboard.Controls.Add(pnlKpi, 1, 0);

            // 3. Grid Card (Kho RoundedPanel)
            var gridCard = new RoundedPanel
            {
                Radius = S(14),
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Padding = new Padding(S(18)),
                Margin = Padding.Empty
            };

            var gridTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            gridTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            gridTable.RowStyles.Add(new RowStyle(SizeType.Absolute, S(52)));  // Filter
            gridTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));     // Grid

            // Filter Bar
            var filterFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = AppTheme.Surface,
                Margin = new Padding(0, 0, 0, S(8)),
                Padding = new Padding(0, S(2), 0, 0)
            };

            var lblFrom = new Label
            {
                Text = "Từ:",
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, S(8), S(4), 0)
            };
            _dtpFrom.Format = DateTimePickerFormat.Short;
            _dtpFrom.Font = new Font("Segoe UI", 9.5F);
            _dtpFrom.Size = new Size(S(110), S(32));
            _dtpFrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            _dtpFrom.Margin = new Padding(0, S(4), S(12), 0);

            var lblTo = new Label
            {
                Text = "Đến:",
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 9.5F),
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, S(8), S(4), 0)
            };
            _dtpTo.Format = DateTimePickerFormat.Short;
            _dtpTo.Font = new Font("Segoe UI", 9.5F);
            _dtpTo.Size = new Size(S(110), S(32));
            _dtpTo.Value = DateTime.Today;
            _dtpTo.Margin = new Padding(0, S(4), S(12), 0);

            _cboFilterEmployee.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboFilterEmployee.Font = new Font("Segoe UI", 9.5F);
            _cboFilterEmployee.Size = new Size(S(190), S(32));
            _cboFilterEmployee.Margin = new Padding(0, S(4), S(12), 0);

            _chkAbnormalOnly.Text = "Chỉ xem bất thường";
            _chkAbnormalOnly.Font = new Font("Segoe UI", 9F);
            _chkAbnormalOnly.AutoSize = true;
            _chkAbnormalOnly.ForeColor = Color.FromArgb(220, 38, 38);
            _chkAbnormalOnly.Margin = new Padding(0, S(8), S(14), 0);

            _btnFilter.Text = "Lọc dữ liệu";
            _btnFilter.Size = new Size(S(115), S(34));
            _btnFilter.Font = new Font("Segoe UI Semibold", 9F);
            _btnFilter.Margin = new Padding(0, S(3), S(6), 0);
            _btnFilter.PrimaryColor = Color.FromArgb(0, 112, 243);
            _btnFilter.TextColor = Color.White;
            _btnFilter.Click += async (_, _) => await LoadHistoryAsync();

            _btnAdjust.Text = "Điều chỉnh công";
            _btnAdjust.Size = new Size(S(135), S(34));
            _btnAdjust.Font = new Font("Segoe UI Semibold", 9F);
            _btnAdjust.Margin = new Padding(0, S(3), 0, 0);
            _btnAdjust.PrimaryColor = Color.FromArgb(75, 85, 99);
            _btnAdjust.TextColor = Color.White;
            _btnAdjust.Click += async (_, _) => await AdjustRecordAsync();

            filterFlow.Controls.AddRange(new Control[] { lblFrom, _dtpFrom, lblTo, _dtpTo, _cboFilterEmployee, _chkAbnormalOnly, _btnFilter, _btnAdjust });

            // Grid
            UiKit.StyleGrid(_grid, this, 40);
            _grid.AllowUserToResizeColumns = true;
            ConfigureGridColumns();

            gridTable.Controls.Add(filterFlow, 0, 0);
            gridTable.Controls.Add(_grid, 0, 1);
            gridCard.Controls.Add(gridTable);

            page.Controls.Add(header, 0, 0);
            page.Controls.Add(pnlTopDashboard, 0, 1);
            page.Controls.Add(gridCard, 0, 2);
            Controls.Add(page);
        }

        private Control CreateKpiItem(string title, Label lblVal, Color themeColor)
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Margin = new Padding(S(4), S(2), S(4), S(2)),
                Padding = new Padding(S(10), S(4), S(4), S(4))
            };
            pnl.Paint += (s, e) =>
            {
                using var b = new SolidBrush(themeColor);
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

            lblVal.Text = "0";
            lblVal.Font = new Font("Segoe UI", 15F, FontStyle.Bold);
            lblVal.ForeColor = themeColor;
            lblVal.Dock = DockStyle.Fill;
            lblVal.TextAlign = ContentAlignment.MiddleLeft;

            pnl.Controls.Add(lblVal);
            pnl.Controls.Add(lblT);
            return pnl;
        }

        private void ConfigureGridColumns()
        {
            _grid.Columns.Clear();

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColId",
                HeaderText = "ID",
                DataPropertyName = nameof(AttendanceRecordDto.Id),
                Visible = false
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColDate",
                HeaderText = "NGÀY",
                DataPropertyName = nameof(AttendanceRecordDto.Date),
                Width = S(105),
                DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy", Alignment = DataGridViewContentAlignment.MiddleCenter }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColCode",
                HeaderText = "MÃ NV",
                DataPropertyName = nameof(AttendanceRecordDto.EmployeeCode),
                Width = S(90)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColName",
                HeaderText = "HỌ VÀ TÊN",
                DataPropertyName = nameof(AttendanceRecordDto.EmployeeName),
                Width = S(170)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColPosition",
                HeaderText = "CHỨC VỤ",
                DataPropertyName = nameof(AttendanceRecordDto.Position),
                Width = S(130)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColIn",
                HeaderText = "GIỜ VÀO",
                DataPropertyName = nameof(AttendanceRecordDto.CheckIn),
                Width = S(90),
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter, Format = @"hh\:mm\:ss" }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColOut",
                HeaderText = "GIỜ RA",
                DataPropertyName = nameof(AttendanceRecordDto.CheckOut),
                Width = S(90),
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter, Format = @"hh\:mm\:ss" }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColHours",
                HeaderText = "GIỜ LÀM",
                DataPropertyName = nameof(AttendanceRecordDto.HoursWorked),
                Width = S(85),
                DefaultCellStyle = new DataGridViewCellStyle { Format = "0.#", Alignment = DataGridViewContentAlignment.MiddleRight }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColOt",
                HeaderText = "TĂNG CA",
                DataPropertyName = nameof(AttendanceRecordDto.OvertimeHours),
                Width = S(85),
                DefaultCellStyle = new DataGridViewCellStyle { Format = "0.#", Alignment = DataGridViewContentAlignment.MiddleRight }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColStatus",
                HeaderText = "TRẠNG THÁI",
                DataPropertyName = nameof(AttendanceRecordDto.StatusText),
                Width = S(110)
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColNote",
                HeaderText = "GHI CHÚ",
                DataPropertyName = nameof(AttendanceRecordDto.Note),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
            });
        }

        private async Task LoadEmployeesAsync()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var empSvc = scope.ServiceProvider.GetRequiredService<IEmployeeService>();
                var emps = await empSvc.GetAllAsync(status: EmployeeStatus.Active);
                _employees = emps.ToList();

                _cboQuickEmployee.Items.Clear();
                _cboFilterEmployee.Items.Clear();
                _cboFilterEmployee.Items.Add("Tất cả nhân viên");

                foreach (var e in _employees)
                {
                    _cboQuickEmployee.Items.Add($"{e.EmployeeCode} - {e.FullName}");
                    _cboFilterEmployee.Items.Add($"{e.EmployeeCode} - {e.FullName}");
                }

                if (_cboQuickEmployee.Items.Count > 0) _cboQuickEmployee.SelectedIndex = 0;
                _cboFilterEmployee.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                UiHelper.HandleException(ex);
            }
        }

        private async Task LoadHistoryAsync()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var attSvc = scope.ServiceProvider.GetRequiredService<IAttendanceService>();

                int? filterEmpId = null;
                if (_cboFilterEmployee.SelectedIndex > 0 && _cboFilterEmployee.SelectedIndex - 1 < _employees.Count)
                {
                    filterEmpId = _employees[_cboFilterEmployee.SelectedIndex - 1].Id;
                }

                IReadOnlyList<AttendanceRecordDto> records;
                if (_chkAbnormalOnly.Checked)
                {
                    records = await attSvc.GetAbnormalRecordsAsync(_dtpFrom.Value, _dtpTo.Value);
                    if (filterEmpId.HasValue) records = records.Where(r => r.EmployeeId == filterEmpId.Value).ToList();
                }
                else
                {
                    records = await attSvc.GetHistoryAsync(_dtpFrom.Value, _dtpTo.Value, filterEmpId);
                }

                _currentRecords = records.ToList();
                _grid.DataSource = _currentRecords;

                // Thống kê KPI
                var summary = await attSvc.GetSummaryAsync(_dtpFrom.Value, _dtpTo.Value);
                _lblKpiTotal.Text = $"{summary.TotalHoursWorked:0.#}h";
                _lblKpiPresent.Text = summary.TotalPresent.ToString();
                _lblKpiLate.Text = summary.TotalLate.ToString();
                _lblKpiOvertime.Text = $"{summary.TotalOvertimeHours:0.#}h";
            }
            catch (Exception ex)
            {
                UiHelper.HandleException(ex);
            }
        }

        private async Task DoCheckInAsync()
        {
            if (_cboQuickEmployee.SelectedIndex < 0 || _cboQuickEmployee.SelectedIndex >= _employees.Count)
            {
                MessageBox.Show("Vui lòng chọn nhân viên cần check-in.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var emp = _employees[_cboQuickEmployee.SelectedIndex];
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var attSvc = scope.ServiceProvider.GetRequiredService<IAttendanceService>();
                await attSvc.CheckInAsync(new CheckInRequestDto
                {
                    EmployeeId = emp.Id,
                    Date = DateTime.Today,
                    CheckInTime = TimeSpan.FromSeconds(Math.Floor(DateTime.Now.TimeOfDay.TotalSeconds)) // bỏ phần lẻ của giây
                });

                MessageBox.Show($"Check-in thành công cho nhân viên {emp.FullName} lúc {DateTime.Now:HH:mm}!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadHistoryAsync();
            }
            catch (Exception ex)
            {
                UiHelper.HandleException(ex);
            }
        }

        private async Task DoCheckOutAsync()
        {
            if (_cboQuickEmployee.SelectedIndex < 0 || _cboQuickEmployee.SelectedIndex >= _employees.Count)
            {
                MessageBox.Show("Vui lòng chọn nhân viên cần check-out.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var emp = _employees[_cboQuickEmployee.SelectedIndex];
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var attSvc = scope.ServiceProvider.GetRequiredService<IAttendanceService>();
                await attSvc.CheckOutAsync(new CheckOutRequestDto
                {
                    EmployeeId = emp.Id,
                    Date = DateTime.Today,
                    CheckOutTime = TimeSpan.FromSeconds(Math.Floor(DateTime.Now.TimeOfDay.TotalSeconds)) // bỏ phần lẻ của giây
                });

                MessageBox.Show($"Check-out thành công cho nhân viên {emp.FullName} lúc {DateTime.Now:HH:mm}!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadHistoryAsync();
            }
            catch (Exception ex)
            {
                UiHelper.HandleException(ex);
            }
        }

        private async Task AdjustRecordAsync()
        {
            if (_grid.CurrentRow?.DataBoundItem is not AttendanceRecordDto item)
            {
                MessageBox.Show("Vui lòng chọn dòng chấm công cần điều chỉnh.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Mở dialog nhập giờ
            using var adjustForm = new Form
            {
                Text = $"Điều chỉnh công: {item.EmployeeName} ({item.Date:dd/MM/yyyy})",
                Font = new Font("Segoe UI", 9.5F),
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(S(380), S(260)),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White
            };

            var lblIn = new Label { Text = "Giờ vào (HH:mm):", Location = new Point(S(25), S(25)), AutoSize = true };
            var txtIn = new TextBox { Text = item.CheckIn.HasValue ? item.CheckIn.Value.ToString(@"hh\:mm") : "08:00", Location = new Point(S(150), S(22)), Width = S(180) };

            var lblOut = new Label { Text = "Giờ ra (HH:mm):", Location = new Point(S(25), S(65)), AutoSize = true };
            var txtOut = new TextBox { Text = item.CheckOut.HasValue ? item.CheckOut.Value.ToString(@"hh\:mm") : "17:00", Location = new Point(S(150), S(62)), Width = S(180) };

            var lblNote = new Label { Text = "Lý do điều chỉnh:", Location = new Point(S(25), S(105)), AutoSize = true };
            var txtNote = new TextBox { Text = item.Note ?? "Điều chỉnh theo phê duyệt quản lý", Location = new Point(S(150), S(102)), Width = S(180) };

            var btnOk = new HopeRoundButton { Text = "Cập nhật", PrimaryColor = Color.FromArgb(0, 112, 243), Location = new Point(S(150), S(160)), Size = new Size(S(100), S(35)) };
            var btnCancel = new HopeRoundButton { Text = "Đóng", PrimaryColor = Color.FromArgb(229, 231, 235), TextColor = Color.FromArgb(55, 65, 81), Location = new Point(S(260), S(160)), Size = new Size(S(70), S(35)) };

            btnOk.Click += async (_, _) =>
            {
                if (!TimeSpan.TryParse(txtIn.Text.Trim(), out var cin) || !TimeSpan.TryParse(txtOut.Text.Trim(), out var cout))
                {
                    MessageBox.Show("Định dạng giờ không hợp lệ (VD chuẩn: 08:00, 17:30).", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var attSvc = scope.ServiceProvider.GetRequiredService<IAttendanceService>();
                    await attSvc.AdjustAttendanceAsync(new AttendanceAdjustmentDto
                    {
                        Id = item.Id,
                        CheckIn = cin,
                        CheckOut = cout,
                        Status = item.Status,
                        Note = txtNote.Text.Trim()
                    });

                    adjustForm.DialogResult = DialogResult.OK;
                }
                catch (Exception ex)
                {
                    UiHelper.HandleException(ex);
                }
            };

            btnCancel.Click += (_, _) => adjustForm.DialogResult = DialogResult.Cancel;

            adjustForm.Controls.Add(lblIn);
            adjustForm.Controls.Add(txtIn);
            adjustForm.Controls.Add(lblOut);
            adjustForm.Controls.Add(txtOut);
            adjustForm.Controls.Add(lblNote);
            adjustForm.Controls.Add(txtNote);
            adjustForm.Controls.Add(btnOk);
            adjustForm.Controls.Add(btnCancel);

            if (adjustForm.ShowDialog() == DialogResult.OK)
            {
                await LoadHistoryAsync();
            }
        }

        private void ExportExcel()
        {
            if (_currentRecords.Count == 0)
            {
                MessageBox.Show("Không có dữ liệu chấm công để xuất.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "Excel Files (*.xlsx)|*.xlsx",
                FileName = $"BangChamCong_{_dtpFrom.Value:yyyyMMdd}_{_dtpTo.Value:yyyyMMdd}.xlsx"
            };

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var exp = scope.ServiceProvider.GetRequiredService<IReportExportService>();
                    exp.ExportAttendanceReportToExcel(sfd.FileName, _currentRecords, _dtpFrom.Value, _dtpTo.Value);
                    MessageBox.Show("Xuất báo cáo chấm công Excel thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    UiHelper.HandleException(ex);
                }
            }
        }

        private void ExportPdf()
        {
            if (_currentRecords.Count == 0)
            {
                MessageBox.Show("Không có dữ liệu chấm công để xuất.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = $"BangChamCong_{_dtpFrom.Value:yyyyMMdd}_{_dtpTo.Value:yyyyMMdd}.pdf"
            };

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var exp = scope.ServiceProvider.GetRequiredService<IReportExportService>();
                    exp.ExportAttendanceReportToPdf(sfd.FileName, _currentRecords, _dtpFrom.Value, _dtpTo.Value);
                    MessageBox.Show("Xuất báo cáo chấm công PDF thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    UiHelper.HandleException(ex);
                }
            }
        }
    }
}
