namespace GUI.Forms.Sales
{
    partial class POSControl
    {
        /// <summary> 
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            pnlRight = new Panel();
            flpCart = new FlowLayoutPanel();
            pnlSummary = new Panel();
            tlpSummary = new TableLayoutPanel();
            lblTax = new Label();
            lblDiscount = new Label();
            lblTaxText = new Label();
            lblDiscountText = new Label();
            lblSubtotal = new Label();
            lblSubtotalText = new Label();
            pnlTotal = new Panel();
            lblTotal = new Label();
            lblTotalText = new Label();
            btnPay = new Button();
            lblTitle = new Label();
            pnlLeft = new Panel();
            flpProducts = new FlowLayoutPanel();
            flpCategory = new FlowLayoutPanel();
            pnlTop = new Panel();
            pnlSearchBox = new Panel();
            txtSearch = new TextBox();
            btnSearch = new Button();
            pnlRight.SuspendLayout();
            pnlSummary.SuspendLayout();
            tlpSummary.SuspendLayout();
            pnlTotal.SuspendLayout();
            pnlLeft.SuspendLayout();
            flpCategory.SuspendLayout();
            pnlTop.SuspendLayout();
            pnlSearchBox.SuspendLayout();
            SuspendLayout();
            // 
            // pnlRight
            // 
            pnlRight.BackColor = AppTheme.Surface;
            pnlRight.Controls.Add(flpCart);
            pnlRight.Controls.Add(pnlSummary);
            pnlRight.Controls.Add(lblTitle);
            pnlRight.Dock = DockStyle.Right;
            pnlRight.Location = new Point(this.S(820), this.S(0));
            pnlRight.Name = "pnlRight";
            pnlRight.Size = new Size(this.S(380), this.S(750));
            pnlRight.TabIndex = 0;
            pnlRight.Paint += panel1_Paint;
            // 
            // flpCart
            // 
            flpCart.AutoScroll = true;
            flpCart.Dock = DockStyle.Fill;
            flpCart.FlowDirection = FlowDirection.TopDown;
            flpCart.Location = new Point(this.S(0), this.S(60));
            flpCart.Name = "flpCart";
            flpCart.Padding = new Padding(this.S(12), this.S(8), this.S(12), this.S(8));
            flpCart.Size = new Size(this.S(380), this.S(440));
            flpCart.TabIndex = 2;
            flpCart.WrapContents = false;
            // 
            // pnlSummary
            // 
            pnlSummary.Controls.Add(tlpSummary);
            pnlSummary.Controls.Add(pnlTotal);
            pnlSummary.Controls.Add(btnPay);
            pnlSummary.Dock = DockStyle.Bottom;
            pnlSummary.Location = new Point(this.S(0), this.S(500));
            pnlSummary.Name = "pnlSummary";
            pnlSummary.Size = new Size(this.S(380), this.S(250));
            pnlSummary.TabIndex = 1;
            pnlSummary.Paint += pnlSummary_Paint;
            // 
            // tlpSummary
            // 
            tlpSummary.ColumnCount = 2;
            tlpSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpSummary.Controls.Add(lblTax, 1, 2);
            tlpSummary.Controls.Add(lblDiscount, 1, 1);
            tlpSummary.Controls.Add(lblTaxText, 0, 2);
            tlpSummary.Controls.Add(lblDiscountText, 0, 1);
            tlpSummary.Controls.Add(lblSubtotal, 1, 0);
            tlpSummary.Controls.Add(lblSubtotalText, 0, 0);
            tlpSummary.Dock = DockStyle.Fill;
            tlpSummary.Location = new Point(this.S(0), this.S(0));
            tlpSummary.Name = "tlpSummary";
            tlpSummary.Padding = new Padding(this.S(16), this.S(8), this.S(16), this.S(0));
            tlpSummary.RowCount = 3;
            tlpSummary.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3333321F));
            tlpSummary.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3333321F));
            tlpSummary.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3333321F));
            tlpSummary.Size = new Size(this.S(380), this.S(125));
            tlpSummary.TabIndex = 2;
            // 
            // lblTax
            // 
            lblTax.Dock = DockStyle.Fill;
            lblTax.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblTax.ForeColor = AppTheme.Primary;
            lblTax.Location = new Point(this.S(193), this.S(84));
            lblTax.Name = "lblTax";
            lblTax.Size = new Size(this.S(168), this.S(41));
            lblTax.TabIndex = 14;
            lblTax.Text = "0đ";
            lblTax.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblDiscount
            // 
            lblDiscount.Dock = DockStyle.Fill;
            lblDiscount.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblDiscount.ForeColor = AppTheme.Primary;
            lblDiscount.Location = new Point(this.S(193), this.S(46));
            lblDiscount.Name = "lblDiscount";
            lblDiscount.Size = new Size(this.S(168), this.S(38));
            lblDiscount.TabIndex = 13;
            lblDiscount.Text = "0đ";
            lblDiscount.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblTaxText
            // 
            lblTaxText.Dock = DockStyle.Fill;
            lblTaxText.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblTaxText.ForeColor = AppTheme.TextMuted;
            lblTaxText.Location = new Point(this.S(19), this.S(84));
            lblTaxText.Name = "lblTaxText";
            lblTaxText.Size = new Size(this.S(168), this.S(41));
            lblTaxText.TabIndex = 12;
            lblTaxText.Text = "Thuế VAT";
            lblTaxText.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblDiscountText
            // 
            lblDiscountText.Dock = DockStyle.Fill;
            lblDiscountText.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblDiscountText.ForeColor = AppTheme.TextMuted;
            lblDiscountText.Location = new Point(this.S(19), this.S(46));
            lblDiscountText.Name = "lblDiscountText";
            lblDiscountText.Size = new Size(this.S(168), this.S(38));
            lblDiscountText.TabIndex = 11;
            lblDiscountText.Text = "Giảm giá";
            lblDiscountText.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSubtotal
            // 
            lblSubtotal.Dock = DockStyle.Fill;
            lblSubtotal.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblSubtotal.ForeColor = AppTheme.Primary;
            lblSubtotal.Location = new Point(this.S(193), this.S(8));
            lblSubtotal.Name = "lblSubtotal";
            lblSubtotal.Size = new Size(this.S(168), this.S(38));
            lblSubtotal.TabIndex = 8;
            lblSubtotal.Text = "0đ";
            lblSubtotal.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblSubtotalText
            // 
            lblSubtotalText.Dock = DockStyle.Fill;
            lblSubtotalText.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblSubtotalText.ForeColor = AppTheme.TextMuted;
            lblSubtotalText.Location = new Point(this.S(19), this.S(8));
            lblSubtotalText.Name = "lblSubtotalText";
            lblSubtotalText.Size = new Size(this.S(168), this.S(38));
            lblSubtotalText.TabIndex = 0;
            lblSubtotalText.Text = "Tạm tính";
            lblSubtotalText.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlTotal
            // 
            pnlTotal.Controls.Add(lblTotal);
            pnlTotal.Controls.Add(lblTotalText);
            pnlTotal.Dock = DockStyle.Bottom;
            pnlTotal.Location = new Point(this.S(0), this.S(125));
            pnlTotal.Name = "pnlTotal";
            pnlTotal.Size = new Size(this.S(380), this.S(69));
            pnlTotal.TabIndex = 1;
            pnlTotal.Paint += pnlTotal_Paint;
            // 
            // lblTotal
            // 
            lblTotal.AllowDrop = true;
            lblTotal.Dock = DockStyle.Right;
            lblTotal.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            lblTotal.ForeColor = AppTheme.Primary;
            lblTotal.Location = new Point(this.S(160), this.S(0));
            lblTotal.Name = "lblTotal";
            lblTotal.Padding = new Padding(this.S(0), this.S(0), this.S(16), this.S(0));
            lblTotal.Size = new Size(this.S(220), this.S(69));
            lblTotal.TabIndex = 1;
            lblTotal.Text = "0đ";
            lblTotal.TextAlign = ContentAlignment.MiddleRight;
            lblTotal.Click += label1_Click;
            // 
            // lblTotalText
            // 
            lblTotalText.Dock = DockStyle.Left;
            lblTotalText.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            lblTotalText.ForeColor = AppTheme.TextMuted;
            lblTotalText.Location = new Point(this.S(0), this.S(0));
            lblTotalText.Name = "lblTotalText";
            lblTotalText.Size = new Size(this.S(150), this.S(69));
            lblTotalText.TabIndex = 0;
            lblTotalText.Text = "Tổng cộng";
            lblTotalText.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // btnPay
            // 
            btnPay.BackColor = AppTheme.Primary;
            btnPay.Cursor = Cursors.Hand;
            btnPay.Dock = DockStyle.Bottom;
            btnPay.FlatAppearance.BorderSize = 0;
            btnPay.FlatStyle = FlatStyle.Flat;
            btnPay.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            btnPay.ForeColor = Color.White;
            btnPay.Location = new Point(this.S(0), this.S(194));
            btnPay.Name = "btnPay";
            btnPay.Size = new Size(this.S(380), this.S(56));
            btnPay.TabIndex = 0;
            btnPay.Text = "Thanh toán";
            btnPay.UseVisualStyleBackColor = false;
            // 
            // lblTitle
            // 
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            lblTitle.ForeColor = AppTheme.TextDark;
            lblTitle.Location = new Point(this.S(0), this.S(0));
            lblTitle.Name = "lblTitle";
            lblTitle.Padding = new Padding(this.S(16), this.S(0), this.S(0), this.S(0));
            lblTitle.Size = new Size(this.S(380), this.S(60));
            lblTitle.TabIndex = 0;
            lblTitle.Text = "Chi tiết đơn hàng";
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlLeft
            // 
            pnlLeft.BackColor = AppTheme.Background;
            pnlLeft.Controls.Add(flpProducts);
            pnlLeft.Controls.Add(flpCategory);
            pnlLeft.Controls.Add(pnlTop);
            pnlLeft.Dock = DockStyle.Fill;
            pnlLeft.Location = new Point(this.S(0), this.S(0));
            pnlLeft.Name = "pnlLeft";
            pnlLeft.Padding = new Padding(this.S(24));
            pnlLeft.Size = new Size(this.S(820), this.S(750));
            pnlLeft.TabIndex = 1;
            // 
            // flpProducts
            // 
            flpProducts.AutoScroll = true;
            flpProducts.Dock = DockStyle.Fill;
            flpProducts.Location = new Point(this.S(24), this.S(172));
            flpProducts.Name = "flpProducts";
            flpProducts.Padding = new Padding(this.S(0), this.S(16), this.S(0), this.S(16));
            flpProducts.Size = new Size(this.S(772), this.S(554));
            flpProducts.TabIndex = 2;
            // 
            // flpCategory - các chip danh mục được tạo động trong POSControl.cs
            // 
            flpCategory.AutoSize = true;
            flpCategory.AutoSizeMode = AutoSizeMode.GrowOnly;
            flpCategory.BackColor = Color.Transparent;
            flpCategory.Dock = DockStyle.Top;
            flpCategory.Location = new Point(this.S(24), this.S(86));
            flpCategory.Margin = new Padding(this.S(0), this.S(0), this.S(14), this.S(0));
            flpCategory.Name = "flpCategory";
            flpCategory.Padding = new Padding(this.S(0), this.S(4), this.S(0), this.S(0));
            flpCategory.Size = new Size(this.S(772), this.S(86));
            flpCategory.TabIndex = 1;
            flpCategory.WrapContents = true;
            // 
            // pnlTop
            // 
            pnlTop.Controls.Add(pnlSearchBox);
            pnlTop.Dock = DockStyle.Top;
            pnlTop.Location = new Point(this.S(24), this.S(24));
            pnlTop.Name = "pnlTop";
            pnlTop.Size = new Size(this.S(772), this.S(62));
            pnlTop.TabIndex = 0;
            // 
            // pnlSearchBox
            // 
            pnlSearchBox.BackColor = AppTheme.Surface;
            pnlSearchBox.Controls.Add(txtSearch);
            pnlSearchBox.Controls.Add(btnSearch);
            pnlSearchBox.Dock = DockStyle.Left;
            pnlSearchBox.Location = new Point(this.S(0), this.S(0));
            pnlSearchBox.Name = "pnlSearchBox";
            pnlSearchBox.Padding = new Padding(this.S(0), this.S(8), this.S(8), this.S(8));
            pnlSearchBox.Size = new Size(this.S(650), this.S(62));
            pnlSearchBox.TabIndex = 0;
            // 
            // txtSearch
            // 
            txtSearch.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtSearch.BorderStyle = BorderStyle.None;
            txtSearch.Font = new Font("Segoe UI", 12F);
            txtSearch.Location = new Point(this.S(26), this.S(14));
            txtSearch.Name = "txtSearch";
            txtSearch.PlaceholderText = "Tìm sản phẩm hoặc quét mã vạch...";
            txtSearch.Size = new Size(this.S(472), this.S(32));
            txtSearch.TabIndex = 2;
            // 
            // btnSearch
            // 
            btnSearch.BackColor = AppTheme.Primary;
            btnSearch.Dock = DockStyle.Right;
            btnSearch.FlatAppearance.BorderSize = 0;
            btnSearch.FlatStyle = FlatStyle.Flat;
            btnSearch.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            btnSearch.ForeColor = Color.White;
            btnSearch.Location = new Point(this.S(515), this.S(8));
            btnSearch.Name = "btnSearch";
            btnSearch.Padding = Padding.Empty;
            btnSearch.Size = new Size(this.S(127), this.S(46));
            btnSearch.TabIndex = 1;
            btnSearch.TextAlign = ContentAlignment.MiddleCenter;
            btnSearch.Text = "Tìm kiếm";
            btnSearch.UseVisualStyleBackColor = false;
            btnSearch.Click += btnSearch_Click;
            // 
            // POSControl
            // 
            AutoScaleDimensions = new SizeF(10F, 25F);
            AutoScaleMode = AutoScaleMode.None;
            Controls.Add(pnlLeft);
            Controls.Add(pnlRight);
            Name = "POSControl";
            Size = new Size(this.S(1200), this.S(750));
            pnlRight.ResumeLayout(false);
            pnlSummary.ResumeLayout(false);
            tlpSummary.ResumeLayout(false);
            pnlTotal.ResumeLayout(false);
            pnlLeft.ResumeLayout(false);
            flpCategory.ResumeLayout(false);
            pnlTop.ResumeLayout(false);
            pnlSearchBox.ResumeLayout(false);
            pnlSearchBox.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Panel pnlRight;
        private Panel pnlLeft;
        private Panel pnlTop;
        private Panel pnlSearchBox;
        private Button btnSearch;
        private TextBox txtSearch;
        private FlowLayoutPanel flpCategory;
        private FlowLayoutPanel flpProducts;
        private Panel pnlSummary;
        private Label lblTitle;
        private Panel pnlTotal;
        private Button btnPay;
        private Label lblTotalText;
        private Label lblTotal;
        private TableLayoutPanel tlpSummary;
        private Label lblSubtotalText;
        private Label lblTaxText;
        private Label lblDiscountText;
        private Label lblSubtotal;
        private Label lblTax;
        private Label lblDiscount;
        private FlowLayoutPanel flpCart;
    }
}
