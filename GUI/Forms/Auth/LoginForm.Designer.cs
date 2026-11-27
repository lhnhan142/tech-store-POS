namespace GUI.Forms.Auth
{
    partial class LoginForm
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

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            pnlCard = new Panel();
            lblBrand = new Label();
            lblSub = new Label();
            txtUsername = new ReaLTaiizor.Controls.MaterialTextBoxEdit();
            txtPassword = new ReaLTaiizor.Controls.MaterialTextBoxEdit();
            lklblFogotPw = new ReaLTaiizor.Controls.FoxLinkLabel();
            btnLogin = new ReaLTaiizor.Controls.HopeRoundButton();
            lblError = new Label();
            pnlCard.SuspendLayout();
            SuspendLayout();
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(lblBrand);
            pnlCard.Controls.Add(lblSub);
            pnlCard.Controls.Add(txtUsername);
            pnlCard.Controls.Add(txtPassword);
            pnlCard.Controls.Add(lklblFogotPw);
            pnlCard.Controls.Add(btnLogin);
            pnlCard.Controls.Add(lblError);
            pnlCard.Location = new Point(220, 45);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(440, 480);
            pnlCard.TabIndex = 0;
            // 
            // lblBrand
            // 
            lblBrand.Font = new Font("Segoe UI", 18F, FontStyle.Bold, GraphicsUnit.Point);
            lblBrand.ForeColor = Color.FromArgb(0, 112, 243);
            lblBrand.Location = new Point(0, 36);
            lblBrand.Name = "lblBrand";
            lblBrand.Size = new Size(440, 38);
            lblBrand.TabIndex = 0;
            lblBrand.Text = "TECH STORE POS";
            lblBrand.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblSub
            // 
            lblSub.Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
            lblSub.ForeColor = Color.FromArgb(120, 130, 150);
            lblSub.Location = new Point(0, 74);
            lblSub.Name = "lblSub";
            lblSub.Size = new Size(440, 24);
            lblSub.TabIndex = 1;
            lblSub.Text = "Hệ thống quản lý bán phụ kiện máy tính";
            lblSub.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // txtUsername
            // 
            txtUsername.AnimateReadOnly = false;
            txtUsername.AutoCompleteMode = AutoCompleteMode.None;
            txtUsername.AutoCompleteSource = AutoCompleteSource.None;
            txtUsername.BackgroundImageLayout = ImageLayout.None;
            txtUsername.CharacterCasing = CharacterCasing.Normal;
            txtUsername.Depth = 0;
            txtUsername.Font = new Font("Segoe UI", 10.5F);
            txtUsername.HideSelection = true;
            txtUsername.Hint = "Tên đăng nhập";
            txtUsername.LeadingIcon = null;
            txtUsername.Location = new Point(40, 125);
            txtUsername.MaxLength = 32767;
            txtUsername.MouseState = ReaLTaiizor.Helper.MaterialDrawHelper.MaterialMouseState.OUT;
            txtUsername.Name = "txtUsername";
            txtUsername.PasswordChar = '\0';
            txtUsername.PrefixSuffixText = null;
            txtUsername.ReadOnly = false;
            txtUsername.RightToLeft = RightToLeft.No;
            txtUsername.SelectedText = "";
            txtUsername.SelectionLength = 0;
            txtUsername.SelectionStart = 0;
            txtUsername.ShortcutsEnabled = true;
            txtUsername.Size = new Size(360, 48);
            txtUsername.TabIndex = 2;
            txtUsername.TabStop = false;
            txtUsername.TextAlign = HorizontalAlignment.Left;
            txtUsername.TrailingIcon = null;
            txtUsername.UseSystemPasswordChar = false;
            // 
            // txtPassword
            // 
            txtPassword.AnimateReadOnly = false;
            txtPassword.AutoCompleteMode = AutoCompleteMode.None;
            txtPassword.AutoCompleteSource = AutoCompleteSource.None;
            txtPassword.BackgroundImageLayout = ImageLayout.None;
            txtPassword.CharacterCasing = CharacterCasing.Normal;
            txtPassword.Depth = 0;
            txtPassword.Font = new Font("Segoe UI", 10.5F);
            txtPassword.HideSelection = true;
            txtPassword.Hint = "Mật khẩu";
            txtPassword.LeadingIcon = null;
            txtPassword.Location = new Point(40, 195);
            txtPassword.MaxLength = 32767;
            txtPassword.MouseState = ReaLTaiizor.Helper.MaterialDrawHelper.MaterialMouseState.OUT;
            txtPassword.Name = "txtPassword";
            txtPassword.PasswordChar = '●';
            txtPassword.PrefixSuffixText = null;
            txtPassword.ReadOnly = false;
            txtPassword.RightToLeft = RightToLeft.No;
            txtPassword.SelectedText = "";
            txtPassword.SelectionLength = 0;
            txtPassword.SelectionStart = 0;
            txtPassword.ShortcutsEnabled = true;
            txtPassword.Size = new Size(360, 48);
            txtPassword.TabIndex = 3;
            txtPassword.TabStop = false;
            txtPassword.TextAlign = HorizontalAlignment.Left;
            txtPassword.TrailingIcon = null;
            txtPassword.UseSystemPasswordChar = true;
            // 
            // lklblFogotPw
            // 
            lklblFogotPw.BackColor = Color.Transparent;
            lklblFogotPw.DownColor = Color.FromArgb(0, 90, 200);
            lklblFogotPw.EnabledCalc = true;
            lklblFogotPw.Font = new Font("Segoe UI", 9.5F);
            lklblFogotPw.ForeColor = Color.FromArgb(0, 112, 243);
            lklblFogotPw.Location = new Point(40, 255);
            lklblFogotPw.Name = "lklblFogotPw";
            lklblFogotPw.OverColor = Color.FromArgb(0, 90, 200);
            lklblFogotPw.Size = new Size(130, 24);
            lklblFogotPw.TabIndex = 4;
            lklblFogotPw.Text = "Quên mật khẩu?";
            // 
            // btnLogin
            // 
            btnLogin.BorderColor = Color.FromArgb(0, 112, 243);
            btnLogin.ButtonType = ReaLTaiizor.Util.HopeButtonType.Primary;
            btnLogin.Cursor = Cursors.Hand;
            btnLogin.Font = new Font("Segoe UI Semibold", 11F, FontStyle.Bold);
            btnLogin.Location = new Point(40, 295);
            btnLogin.Name = "btnLogin";
            btnLogin.PrimaryColor = Color.FromArgb(0, 112, 243);
            btnLogin.Size = new Size(360, 46);
            btnLogin.TabIndex = 5;
            btnLogin.Text = "ĐĂNG NHẬP";
            btnLogin.TextColor = Color.White;
            // 
            // lblError
            // 
            lblError.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            lblError.ForeColor = Color.FromArgb(220, 38, 38);
            lblError.Location = new Point(40, 355);
            lblError.Name = "lblError";
            lblError.Size = new Size(360, 48);
            lblError.TabIndex = 6;
            lblError.TextAlign = ContentAlignment.TopCenter;
            // 
            // LoginForm
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(240, 244, 250);
            ClientSize = new Size(880, 580);
            Controls.Add(pnlCard);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            KeyPreview = true;
            MaximizeBox = false;
            Name = "LoginForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Đăng nhập hệ thống - Tech Store POS";
            pnlCard.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel pnlCard;
        private Label lblBrand;
        private Label lblSub;
        private ReaLTaiizor.Controls.MaterialTextBoxEdit txtPassword;
        private ReaLTaiizor.Controls.MaterialTextBoxEdit txtUsername;
        private ReaLTaiizor.Controls.HopeRoundButton btnLogin;
        private ReaLTaiizor.Controls.FoxLinkLabel lklblFogotPw;
        private Label lblError;
    }
}