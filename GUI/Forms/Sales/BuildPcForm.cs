using BLL.DTOs;
using BLL.DTOs.BuildPc;
using BLL.Services.Implementations;
using BLL.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using HopeRoundButton = ReaLTaiizor.Controls.HopeRoundButton;
using ReaLTaiizor.Util;
using System.ComponentModel;
using System.Globalization;

namespace GUI.Forms.Sales
{
    /// <summary>
    /// Màn hình Tư vấn Build PC / Cấu hình máy tính (phong cách Kho chuẩn AppTheme & UiKit).
    /// Cho phép chọn từng linh kiện, tự kiểm tra tương thích & công suất, gợi ý theo ngân sách và đẩy cả bộ vào giỏ POS.
    /// </summary>
    [DesignerCategory("Code")]
    public class BuildPcForm : Form
    {
        private static readonly CultureInfo Vi = new("vi-VN");
        private static readonly PcSlot[] AllSlots =
        {
            PcSlot.CPU, PcSlot.Mainboard, PcSlot.RAM, PcSlot.Storage,
            PcSlot.GPU, PcSlot.PSU, PcSlot.Case, PcSlot.Cooling
        };
        private static readonly HashSet<PcSlot> RequiredSlots = new()
        {
            PcSlot.CPU, PcSlot.Mainboard, PcSlot.RAM, PcSlot.Storage, PcSlot.PSU
        };

        private readonly IServiceScopeFactory _scopeFactory;

        // Header actions
        private readonly HopeRoundButton _btnReload = new();
        private readonly HopeRoundButton _btnClear = new();

        // Slot controls
        private readonly Dictionary<PcSlot, FlatComboBox> _slotCombos = new();
        private readonly Dictionary<PcSlot, Label> _slotPriceLabels = new();

        // Budget suggestion
        private readonly TextBox _txtBudget = new();
        private readonly CheckBox _chkIncludeGpu = new();
        private readonly HopeRoundButton _btnSuggest = new();

        // Right summary & compatibility
        private readonly Label _lblTotalPrice = new();
        private readonly Label _lblWattInfo = new();
        private readonly DataGridView _gridSelected = new();
        private readonly RoundedPanel _statusBanner = new();
        private readonly Label _lblStatusBanner = new();
        private readonly TextBox _txtMessages = new();
        private readonly HopeRoundButton _btnCheck = new();
        private readonly HopeRoundButton _btnSendPos = new();

        private BuildPcCatalogDTO _catalog = new();
        private BuildPcCheckResult _lastCheck = new();
        private bool _suppressEvents;

        /// <summary>Kích hoạt khi người dùng nhấn "Đưa cả bộ vào POS".</summary>
        public event Action<IReadOnlyList<CartItemDTO>>? SendToPosRequested;

        private sealed class SlotChoice
        {
            public BuildPcItemDTO? Item { get; }
            public string Display { get; }

            public SlotChoice(BuildPcItemDTO? item, string display)
            {
                Item = item;
                Display = display;
            }

            public override string ToString() => Display;
        }

        public BuildPcForm(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;

            Text = "Tư vấn Build PC";
            Font = new Font("Segoe UI", 10F);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(1240), S(740));
            MinimumSize = new Size(S(1020), S(620));
            BackColor = AppTheme.Background;

            BuildUi();
            Load += async (_, _) => await LoadCatalogAsync();
        }

        private int S(int px) => UiKit.S(this, px);

        // ===================================================================== UI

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
            titles.RowStyles.Add(new RowStyle(SizeType.Absolute, S(44)));
            titles.RowStyles.Add(new RowStyle(SizeType.Absolute, S(26)));
            titles.Controls.Add(UiKit.MakeLabel("Tư vấn Build PC & Cấu hình máy tính",
                new Font("Segoe UI Semibold", 17F), AppTheme.TextDark, ContentAlignment.BottomLeft), 0, 0);
            titles.Controls.Add(UiKit.MakeLabel("Chọn linh kiện theo nhóm, kiểm tra tương thích tự động, gợi ý theo ngân sách và chuyển sang POS",
                new Font("Segoe UI", 9.5F), AppTheme.TextMuted, ContentAlignment.TopLeft), 0, 1);

            var topActions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Background,
                Margin = Padding.Empty,
                Padding = new Padding(0, S(22), 0, S(4))
            };
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            topActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            topActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            UiKit.ConfigButton(_btnReload, "Tải lại kho", HopeButtonType.Primary, async (_, _) => await LoadCatalogAsync(), this);
            UiKit.ConfigButton(_btnClear, "Xóa chọn", HopeButtonType.Danger, (_, _) => ClearSelection(), this);
            topActions.Controls.Add(_btnReload, 0, 0);
            topActions.Controls.Add(_btnClear, 1, 0);

            header.Controls.Add(titles, 0, 0);
            header.Controls.Add(topActions, 1, 0);

            // 2. Main 2-column content
            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Background,
                Margin = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            content.Controls.Add(BuildLeftCard(), 0, 0);
            content.Controls.Add(BuildRightCard(), 1, 0);

            page.Controls.Add(header, 0, 0);
            page.Controls.Add(content, 0, 1);
            Controls.Add(page);
        }

        private Control BuildLeftCard()
        {
            var card = new RoundedPanel
            {
                Radius = S(14),
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Padding = new Padding(S(18)),
                Margin = new Padding(0, 0, S(16), 0)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34)));  // Section title
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));     // Scrollable slots
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(104))); // Budget suggestion box

            var lblTitle = UiKit.MakeLabel("1. Chọn linh kiện theo nhóm",
                new Font("Segoe UI Semibold", 12F), AppTheme.TextDark, ContentAlignment.MiddleLeft);

            // Scrollable slots area
            var scrollHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = AppTheme.Surface,
                Margin = new Padding(0, S(6), 0, S(10)),
                Padding = new Padding(0, 0, S(6), 0)
            };

            var slotsTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            slotsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            foreach (var slot in AllSlots)
            {
                slotsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, S(76)));
                slotsTable.Controls.Add(CreateSlotRow(slot), 0, slotsTable.RowStyles.Count - 1);
            }
            scrollHost.Controls.Add(slotsTable);

            // Budget Suggestion Strip
            var budgetCard = new RoundedPanel
            {
                Radius = S(12),
                Dock = DockStyle.Fill,
                BackColor = UiKit.InputBg,
                Padding = new Padding(S(14), S(10), S(14), S(10)),
                Margin = Padding.Empty
            };

            var budgetLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 2,
                BackColor = UiKit.InputBg,
                Margin = Padding.Empty
            };
            budgetLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
            budgetLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
            budgetLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            budgetLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(26)));
            budgetLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(46)));

            budgetLayout.Controls.Add(UiKit.MakeLabel("Ngân sách dự kiến (VNĐ) — Gợi ý cấu hình tự động",
                new Font("Segoe UI Semibold", 9F), UiKit.LabelGray, ContentAlignment.MiddleLeft), 0, 0);
            budgetLayout.SetColumnSpan(budgetLayout.Controls[0], 3);

            _txtBudget.Text = "20000000";
            _txtBudget.PlaceholderText = "VD: 15000000";
            _txtBudget.Font = new Font("Segoe UI", 10F);
            _txtBudget.KeyPress += (_, e) => UiKit.FilterKey(e, "");
            var budgetWrap = UiKit.WrapInput(_txtBudget, this);
            budgetWrap.BackColor = AppTheme.Surface;
            _txtBudget.BackColor = AppTheme.Surface;
            _txtBudget.Enter += (_, _) => { budgetWrap.BackColor = UiKit.InputFocusBg; _txtBudget.BackColor = UiKit.InputFocusBg; };
            _txtBudget.Leave += (_, _) => { budgetWrap.BackColor = AppTheme.Surface; _txtBudget.BackColor = AppTheme.Surface; };
            budgetWrap.Margin = new Padding(0, S(4), S(10), S(2));

            _chkIncludeGpu.Text = "Có VGA rời";
            _chkIncludeGpu.Checked = true;
            _chkIncludeGpu.Font = new Font("Segoe UI", 9.5F);
            _chkIncludeGpu.ForeColor = AppTheme.TextDark;
            _chkIncludeGpu.BackColor = UiKit.InputBg;
            _chkIncludeGpu.Dock = DockStyle.Fill;
            _chkIncludeGpu.CheckAlign = ContentAlignment.MiddleLeft;
            _chkIncludeGpu.Margin = new Padding(S(4), S(4), S(6), S(2));

            UiKit.ConfigButton(_btnSuggest, "Gợi ý cấu hình", HopeButtonType.Primary,
                async (_, _) => await SuggestByBudgetAsync(), this);

            budgetLayout.Controls.Add(budgetWrap, 0, 1);
            budgetLayout.Controls.Add(_chkIncludeGpu, 1, 1);
            budgetLayout.Controls.Add(_btnSuggest, 2, 1);
            budgetCard.Controls.Add(budgetLayout);

            layout.Controls.Add(lblTitle, 0, 0);
            layout.Controls.Add(scrollHost, 0, 1);
            layout.Controls.Add(budgetCard, 0, 2);
            card.Controls.Add(layout);
            return card;
        }

        private Control CreateSlotRow(PcSlot slot)
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = AppTheme.Surface,
                Margin = new Padding(0, 0, 0, S(6))
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            row.RowStyles.Add(new RowStyle(SizeType.Absolute, S(24)));
            row.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));

            bool required = RequiredSlots.Contains(slot);
            string tag = required ? " *" : " (Tùy chọn)";
            var lblSlot = UiKit.MakeLabel(
                $"{BuildPcService.SlotLabel(slot)}{tag}",
                new Font("Segoe UI Semibold", 9.5F),
                required ? AppTheme.TextDark : UiKit.LabelGray,
                ContentAlignment.BottomLeft);

            var lblPrice = UiKit.MakeLabel(
                "—",
                new Font("Segoe UI Semibold", 9.5F),
                AppTheme.Primary,
                ContentAlignment.BottomRight);
            _slotPriceLabels[slot] = lblPrice;

            var cbo = new FlatComboBox { Font = new Font("Segoe UI", 9.5F) };
            cbo.SelectedIndexChanged += (_, _) =>
            {
                if (_suppressEvents) return;
                UpdateSlotLabel(slot);
                RunCompatibilityCheck();
            };
            _slotCombos[slot] = cbo;

            var cboWrap = UiKit.WrapInput(cbo, this);

            row.Controls.Add(lblSlot, 0, 0);
            row.Controls.Add(lblPrice, 1, 0);
            row.Controls.Add(cboWrap, 0, 1);
            row.SetColumnSpan(cboWrap, 2);

            return row;
        }

        private Control BuildRightCard()
        {
            var card = new RoundedPanel
            {
                Radius = S(14),
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Surface,
                Padding = new Padding(S(18)),
                Margin = Padding.Empty
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34))); // Title
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(74))); // KPI strip
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));  // Selected grid
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(38))); // Status banner
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));  // Errors/warnings box
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(48))); // Action buttons

            var lblTitle = UiKit.MakeLabel("2. Tóm tắt & Kiểm tra tương thích",
                new Font("Segoe UI Semibold", 12F), AppTheme.TextDark, ContentAlignment.MiddleLeft);

            // KPI strip
            var kpiPanel = new RoundedPanel
            {
                Radius = S(10),
                Dock = DockStyle.Fill,
                BackColor = UiKit.InputBg,
                Padding = new Padding(S(12), S(8), S(12), S(8)),
                Margin = new Padding(0, S(4), 0, S(10))
            };
            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = UiKit.InputBg,
                Margin = Padding.Empty
            };
            kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            kpiGrid.Controls.Add(MakeKpiBox("TỔNG GIÁ TRỊ CẤU HÌNH", _lblTotalPrice, "0 đ", AppTheme.Primary), 0, 0);
            kpiGrid.Controls.Add(MakeKpiBox("CÔNG SUẤT HỆ THỐNG", _lblWattInfo, "0 W", Color.FromArgb(16, 185, 129)), 1, 0);
            kpiPanel.Controls.Add(kpiGrid);

            // Grid of selected items
            UiKit.StyleGrid(_gridSelected, this, 36);
            _gridSelected.Margin = new Padding(0, 0, 0, S(10));
            _gridSelected.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Nhóm",
                Name = "SlotName",
                Width = S(96)
            });
            _gridSelected.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Linh kiện đã chọn",
                Name = "ProductName",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
            });
            _gridSelected.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Đơn giá",
                Name = "PriceText",
                Width = S(110),
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
            });

            // Compatibility status banner
            _statusBanner.Radius = S(8);
            _statusBanner.Dock = DockStyle.Fill;
            _statusBanner.BackColor = Color.FromArgb(241, 245, 249);
            _statusBanner.Margin = new Padding(0, 0, 0, S(6));
            _statusBanner.Padding = new Padding(S(12), 0, S(12), 0);

            _lblStatusBanner.Dock = DockStyle.Fill;
            _lblStatusBanner.Font = new Font("Segoe UI Semibold", 9.5F);
            _lblStatusBanner.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatusBanner.ForeColor = UiKit.LabelGray;
            _lblStatusBanner.Text = "Chưa có linh kiện nào được chọn";
            _statusBanner.Controls.Add(_lblStatusBanner);

            // Compatibility messages box
            var msgWrap = new RoundedPanel
            {
                Radius = S(10),
                Dock = DockStyle.Fill,
                BackColor = UiKit.InputBg,
                Padding = new Padding(S(10)),
                Margin = new Padding(0, 0, 0, S(10))
            };
            _txtMessages.Multiline = true;
            _txtMessages.ReadOnly = true;
            _txtMessages.BorderStyle = BorderStyle.None;
            _txtMessages.ScrollBars = ScrollBars.Vertical;
            _txtMessages.BackColor = UiKit.InputBg;
            _txtMessages.ForeColor = AppTheme.TextDark;
            _txtMessages.Font = new Font("Segoe UI", 9F);
            _txtMessages.Dock = DockStyle.Fill;
            msgWrap.Controls.Add(_txtMessages);

            // Bottom action buttons
            var actions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Surface,
                Margin = Padding.Empty
            };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            UiKit.ConfigButton(_btnCheck, "Kiểm tra lại", HopeButtonType.Warning, (_, _) => RunCompatibilityCheck(), this);
            UiKit.ConfigButton(_btnSendPos, "Đưa cả bộ vào POS", HopeButtonType.Success, (_, _) => SendToPos(), this);
            actions.Controls.Add(_btnCheck, 0, 0);
            actions.Controls.Add(_btnSendPos, 1, 0);

            layout.Controls.Add(lblTitle, 0, 0);
            layout.Controls.Add(kpiPanel, 0, 1);
            layout.Controls.Add(_gridSelected, 0, 2);
            layout.Controls.Add(_statusBanner, 0, 3);
            layout.Controls.Add(msgWrap, 0, 4);
            layout.Controls.Add(actions, 0, 5);

            card.Controls.Add(layout);
            return card;
        }

        private Control MakeKpiBox(string title, Label valueLabel, string initialValue, Color accentColor)
        {
            var box = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = UiKit.InputBg,
                Margin = Padding.Empty
            };
            box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
            box.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblTitle = UiKit.MakeLabel(title, new Font("Segoe UI Semibold", 8F), UiKit.LabelGray, ContentAlignment.BottomLeft);
            valueLabel.Text = initialValue;
            // Watt hiển thị đủ 3 số (tiêu thụ / đề nghị / PSU) nên dùng font nhỏ hơn.
            valueLabel.Font = ReferenceEquals(valueLabel, _lblWattInfo)
                ? new Font("Segoe UI", 10.5F, FontStyle.Bold)
                : new Font("Segoe UI", 13.5F, FontStyle.Bold);
            valueLabel.ForeColor = accentColor;
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.TextAlign = ContentAlignment.MiddleLeft;
            valueLabel.AutoEllipsis = true;

            box.Controls.Add(lblTitle, 0, 0);
            box.Controls.Add(valueLabel, 0, 1);
            return box;
        }

        // ===================================================================== Logic

        private async Task LoadCatalogAsync()
        {
            try
            {
                _btnReload.Enabled = false;
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IBuildPcService>();
                _catalog = await service.GetCatalogAsync();

                BindCatalogToCombos();
                RunCompatibilityCheck();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể tải danh sách linh kiện từ kho:\n{ex.Message}",
                    "Lỗi tải dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnReload.Enabled = true;
            }
        }

        private void BindCatalogToCombos()
        {
            _suppressEvents = true;
            try
            {
                foreach (var slot in AllSlots)
                {
                    var combo = _slotCombos[slot];
                    var previousId = (combo.SelectedItem as SlotChoice)?.Item?.ProductId;
                    var items = _catalog.GetBySlot(slot);

                    combo.BeginUpdate();
                    combo.Items.Clear();

                    string emptyText = items.Count == 0
                        ? $"-- Kho chưa có {BuildPcService.SlotLabel(slot)} --"
                        : $"-- Chọn {BuildPcService.SlotLabel(slot)} ({items.Count} SP) --";
                    combo.Items.Add(new SlotChoice(null, emptyText));

                    int restoreIdx = 0;
                    for (int i = 0; i < items.Count; i++)
                    {
                        var it = items[i];
                        var notePart = string.IsNullOrEmpty(it.Note) ? "" : $" [{it.Note}]";
                        string text = $"{it.Name}{notePart}  •  {it.Price.ToString("N0", Vi)} đ  (Tồn: {it.Stock})";
                        combo.Items.Add(new SlotChoice(it, text));
                        if (previousId.HasValue && it.ProductId == previousId.Value)
                            restoreIdx = i + 1;
                    }

                    combo.SelectedIndex = restoreIdx;
                    combo.EndUpdate();
                    UpdateSlotLabel(slot);
                }
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void UpdateSlotLabel(PcSlot slot)
        {
            var choice = _slotCombos[slot].SelectedItem as SlotChoice;
            var lbl = _slotPriceLabels[slot];
            if (choice?.Item is { } item)
            {
                var note = string.IsNullOrEmpty(item.Note) ? "" : $"{item.Note} • ";
                lbl.Text = $"{note}{item.Price.ToString("N0", Vi)} đ";
                lbl.ForeColor = AppTheme.Primary;
            }
            else
            {
                lbl.Text = "Chưa chọn";
                lbl.ForeColor = AppTheme.TextMuted;
            }
        }

        private Dictionary<PcSlot, BuildPcItemDTO?> CollectSelected()
        {
            var dict = new Dictionary<PcSlot, BuildPcItemDTO?>();
            foreach (var slot in AllSlots)
            {
                dict[slot] = (_slotCombos[slot].SelectedItem as SlotChoice)?.Item;
            }
            return dict;
        }

        private void RunCompatibilityCheck()
        {
            var selected = CollectSelected();

            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IBuildPcService>();
            _lastCheck = service.CheckConfig(selected);

            // KPIs
            _lblTotalPrice.Text = $"{_lastCheck.TotalPrice.ToString("N0", Vi)} đ";
            int recommended = Math.Max(_lastCheck.RecommendedPsuWatt, _lastCheck.EstimatedWatt);
            _lblWattInfo.Text = _lastCheck.PsuWatt.HasValue
                ? $"~{_lastCheck.EstimatedWatt}W / đề nghị {recommended}W / PSU {_lastCheck.PsuWatt}W"
                : $"~{_lastCheck.EstimatedWatt}W / đề nghị {recommended}W";
            // Cùng ngưỡng với CheckConfig: so với công suất đề nghị, không chỉ tiêu thụ ước tính.
            _lblWattInfo.ForeColor = _lastCheck.PsuWatt.HasValue && _lastCheck.PsuWatt < recommended
                ? Color.FromArgb(220, 38, 38)
                : Color.FromArgb(16, 185, 129);

            // Grid
            _gridSelected.Rows.Clear();
            foreach (var item in _lastCheck.SelectedItems)
            {
                _gridSelected.Rows.Add(
                    ShortSlotName(item.Slot),
                    item.Name,
                    $"{item.Price.ToString("N0", Vi)} đ");
            }

            // Status Banner & Messages
            if (_lastCheck.SelectedItems.Count == 0)
            {
                _statusBanner.BackColor = Color.FromArgb(241, 245, 249);
                _lblStatusBanner.ForeColor = UiKit.LabelGray;
                _lblStatusBanner.Text = "Hãy chọn linh kiện bên trái hoặc bấm Gợi ý cấu hình.";
            }
            else if (!_lastCheck.IsValid)
            {
                _statusBanner.BackColor = Color.FromArgb(254, 226, 226);
                _lblStatusBanner.ForeColor = Color.FromArgb(153, 27, 27);
                _lblStatusBanner.Text = $"✖ Chưa hợp lệ ({_lastCheck.Errors.Count} lỗi cần xử lý)";
            }
            else if (_lastCheck.Warnings.Count > 0)
            {
                _statusBanner.BackColor = Color.FromArgb(254, 243, 199);
                _lblStatusBanner.ForeColor = Color.FromArgb(146, 64, 14);
                _lblStatusBanner.Text = $"✔ Hợp lệ — có {_lastCheck.Warnings.Count} lưu ý nhỏ";
            }
            else
            {
                _statusBanner.BackColor = Color.FromArgb(220, 252, 231);
                _lblStatusBanner.ForeColor = Color.FromArgb(22, 101, 52);
                _lblStatusBanner.Text = "✔ Cấu hình hoàn chỉnh & tương thích tốt!";
            }

            var lines = new List<string>();
            foreach (var err in _lastCheck.Errors) lines.Add($"[LỖI] {err}");
            foreach (var warn in _lastCheck.Warnings) lines.Add($"[LƯU Ý] {warn}");
            if (lines.Count == 0 && _lastCheck.SelectedItems.Count > 0)
                lines.Add("Tất cả linh kiện đều tương thích và còn hàng sẵn sàng bán.");

            _txtMessages.Text = string.Join(Environment.NewLine, lines);
        }

        private async Task SuggestByBudgetAsync()
        {
            if (!decimal.TryParse(_txtBudget.Text.Trim(), out var budget) || budget <= 0)
            {
                MessageBox.Show("Vui lòng nhập ngân sách hợp lệ (số tiền VNĐ lớn hơn 0).",
                    "Gợi ý cấu hình", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtBudget.Focus();
                return;
            }

            try
            {
                _btnSuggest.Enabled = false;
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IBuildPcService>();
                var response = await service.SuggestAsync(new BuildPcSuggestRequest(budget, _chkIncludeGpu.Checked));

                if (!response.Success || response.Plans.Count == 0)
                {
                    MessageBox.Show(response.Message, "Gợi ý cấu hình", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using var dlg = new SuggestPlanDialog(response.Plans, budget);
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedPlan != null)
                {
                    ApplyPlan(dlg.SelectedPlan);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi gợi ý cấu hình:\n{ex.Message}",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnSuggest.Enabled = true;
            }
        }

        private void ApplyPlan(BuildPcSuggestPlan plan)
        {
            _suppressEvents = true;
            try
            {
                foreach (var slot in AllSlots)
                {
                    var combo = _slotCombos[slot];
                    var target = plan.Items.FirstOrDefault(i => i.Slot == slot);
                    int idx = 0;

                    if (target != null)
                    {
                        for (int i = 1; i < combo.Items.Count; i++)
                        {
                            if (combo.Items[i] is SlotChoice ch && ch.Item?.ProductId == target.ProductId)
                            {
                                idx = i;
                                break;
                            }
                        }
                    }

                    combo.SelectedIndex = idx;
                    UpdateSlotLabel(slot);
                }
            }
            finally
            {
                _suppressEvents = false;
            }

            RunCompatibilityCheck();
        }

        private void ClearSelection()
        {
            _suppressEvents = true;
            try
            {
                foreach (var slot in AllSlots)
                {
                    var combo = _slotCombos[slot];
                    if (combo.Items.Count > 0) combo.SelectedIndex = 0;
                    UpdateSlotLabel(slot);
                }
            }
            finally
            {
                _suppressEvents = false;
            }

            RunCompatibilityCheck();
        }

        private void SendToPos()
        {
            if (_lastCheck.SelectedItems.Count == 0)
            {
                MessageBox.Show("Chưa chọn linh kiện nào để đưa vào hóa đơn POS.",
                    "Build PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!_lastCheck.IsValid)
            {
                var confirm = MessageBox.Show(
                    "Cấu hình hiện đang có lỗi hoặc thiếu linh kiện bắt buộc:\n\n" +
                    string.Join("\n", _lastCheck.Errors.Select(e => "• " + e)) +
                    "\n\nBạn vẫn muốn đưa các món đã chọn vào giỏ POS chứ?",
                    "Xác nhận đưa vào POS",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm != DialogResult.Yes) return;
            }

            var cartItems = _lastCheck.SelectedItems.Select(item => new CartItemDTO
            {
                ProductId = item.ProductId,
                Name = item.Name,
                UnitPrice = item.Price,
                Quantity = 1,
                Stock = item.Stock,
                ImagePath = string.IsNullOrWhiteSpace(item.ImageUrl)
                    ? null
                    : Path.Combine(Application.StartupPath, "Images", "Products", item.ImageUrl)
            }).ToList();

            if (SendToPosRequested != null)
            {
                SendToPosRequested.Invoke(cartItems);
            }
            else
            {
                MessageBox.Show(
                    $"Đã chuẩn bị {cartItems.Count} linh kiện ({_lastCheck.TotalPrice.ToString("N0", Vi)} đ).\n" +
                    "Vui lòng mở từ màn hình chính để tự động chuyển sang giỏ POS.",
                    "Build PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private static string ShortSlotName(PcSlot slot) => slot switch
        {
            PcSlot.CPU       => "CPU",
            PcSlot.Mainboard => "Mainboard",
            PcSlot.RAM       => "RAM",
            PcSlot.Storage   => "Ổ cứng",
            PcSlot.GPU       => "VGA",
            PcSlot.PSU       => "Nguồn",
            PcSlot.Case      => "Vỏ case",
            PcSlot.Cooling   => "Tản nhiệt",
            _                => slot.ToString()
        };

        // ===================================================================== Dialog chọn phương án gợi ý
        private sealed class SuggestPlanDialog : Form
        {
            public BuildPcSuggestPlan? SelectedPlan { get; private set; }

            public SuggestPlanDialog(IReadOnlyList<BuildPcSuggestPlan> plans, decimal budget)
            {
                Text = "Chọn phương án cấu hình gợi ý";
                Font = new Font("Segoe UI", 10F);
                StartPosition = FormStartPosition.CenterParent;
                ClientSize = new Size(this.S(980), this.S(580));
                MinimumSize = new Size(this.S(780), this.S(480));
                BackColor = AppTheme.Background;
                ShowInTaskbar = false;

                var root = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 2,
                    Padding = new Padding(this.S(20)),
                    BackColor = AppTheme.Background
                };
                root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, this.S(54)));
                root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                root.Controls.Add(UiKit.MakeLabel(
                    $"Các cấu hình gợi ý trong ngân sách {budget.ToString("N0", Vi)} đ",
                    new Font("Segoe UI Semibold", 13.5F),
                    AppTheme.TextDark,
                    ContentAlignment.MiddleLeft), 0, 0);

                var cards = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = plans.Count,
                    RowCount = 1,
                    BackColor = AppTheme.Background,
                    Margin = Padding.Empty
                };
                float pct = 100f / plans.Count;
                for (int i = 0; i < plans.Count; i++)
                    cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, pct));
                cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                for (int i = 0; i < plans.Count; i++)
                {
                    var plan = plans[i];
                    var card = new RoundedPanel
                    {
                        Radius = this.S(14),
                        Dock = DockStyle.Fill,
                        BackColor = AppTheme.Surface,
                        Padding = new Padding(this.S(16)),
                        Margin = new Padding(i == 0 ? 0 : this.S(8), 0, i == plans.Count - 1 ? 0 : this.S(8), 0)
                    };

                    var inner = new TableLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        ColumnCount = 1,
                        RowCount = 5,
                        BackColor = AppTheme.Surface
                    };
                    inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    inner.RowStyles.Add(new RowStyle(SizeType.Absolute, this.S(30)));
                    inner.RowStyles.Add(new RowStyle(SizeType.Absolute, this.S(36)));
                    inner.RowStyles.Add(new RowStyle(SizeType.Absolute, this.S(34)));
                    inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                    inner.RowStyles.Add(new RowStyle(SizeType.Absolute, this.S(44)));

                    inner.Controls.Add(UiKit.MakeLabel(plan.PlanName,
                        new Font("Segoe UI Semibold", 12F), AppTheme.TextDark, ContentAlignment.MiddleLeft), 0, 0);
                    inner.Controls.Add(UiKit.MakeLabel(plan.Description,
                        new Font("Segoe UI", 8.5F), AppTheme.TextMuted, ContentAlignment.TopLeft), 0, 1);
                    inner.Controls.Add(UiKit.MakeLabel(
                        $"{plan.TotalPrice.ToString("N0", Vi)} đ  (Dư: {plan.Remaining.ToString("N0", Vi)} đ)",
                        new Font("Segoe UI", 11F, FontStyle.Bold), AppTheme.Primary, ContentAlignment.MiddleLeft), 0, 2);

                    var list = new ListBox
                    {
                        Dock = DockStyle.Fill,
                        BorderStyle = BorderStyle.None,
                        BackColor = UiKit.InputBg,
                        ForeColor = AppTheme.TextDark,
                        Font = new Font("Segoe UI", 9F),
                        IntegralHeight = false
                    };
                    foreach (var it in plan.Items)
                        list.Items.Add($"• {ShortSlotName(it.Slot)}: {it.Name} ({it.Price.ToString("N0", Vi)} đ)");
                    foreach (var w in plan.Warnings)
                        list.Items.Add($"⚠ {w}");

                    var btnApply = new HopeRoundButton();
                    UiKit.ConfigButton(btnApply, "Áp dụng cấu hình này", HopeButtonType.Primary, (_, _) =>
                    {
                        SelectedPlan = plan;
                        DialogResult = DialogResult.OK;
                        Close();
                    }, this);

                    inner.Controls.Add(list, 0, 3);
                    inner.Controls.Add(btnApply, 0, 4);
                    card.Controls.Add(inner);
                    cards.Controls.Add(card, i, 0);
                }

                root.Controls.Add(cards, 0, 1);
                Controls.Add(root);
            }
        }
    }
}
