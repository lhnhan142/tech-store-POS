using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace GUI.Services
{
    /// <summary>
    /// Chuẩn bị CSDL khi mở ứng dụng, để bản publish chạy được trên máy mới chỉ cài SQL Server:
    /// 1) dò SQL Server theo appsettings.json, nếu không được thì thử .\SQLEXPRESS rồi LocalDB;
    /// 2) chưa có CSDL hoặc còn thiếu bảng thì chạy Database/database.sql (nhúng trong exe);
    /// 3) chưa có thông số linh kiện thì chạy Database/seed_web_linhkien.sql (nhúng trong exe).
    /// Hai script đều chạy lại an toàn (kiểm tra trước khi tạo / chèn) nên không phá dữ liệu đang có.
    /// Máy đã có CSDL đầy đủ thì chỉ tốn một lần kết nối kiểm tra.
    /// </summary>
    internal static class DatabaseBootstrapper
    {
        private const string SchemaResource = "TechStorePOS.Database.database.sql";
        private const string SeedResource = "TechStorePOS.Database.seed_web_linhkien.sql";
        private const string ScriptDbName = "PhuKienMayTinhDB"; // tên CSDL viết trong 2 script
        private const string DefaultConnection =
            "Server=localhost;Database=PhuKienMayTinhDB;Trusted_Connection=True;TrustServerCertificate=True;";

        private static readonly string[] FallbackServers = { @".\SQLEXPRESS", @"(localdb)\MSSQLLocalDB" };
        private static readonly string[] RequiredTables =
            { "Users", "Products", "Customers", "Invoices", "InvoiceItems", "ReturnRequests", "Employees", "Payrolls", "PayrollDetails" };

        /// <summary>Chuỗi kết nối đã kiểm tra được, AppDbContext dùng chuỗi này (null nếu chưa chạy bước kiểm tra).</summary>
        public static string? ConnectionString { get; private set; }

        public static string LogPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TechStorePOS", "db-setup.log");

        private sealed record DbState(bool Exists, bool NeedSchema, bool NeedSeed);

        /// <summary>Trả về false nếu không thể chuẩn bị CSDL (đã báo lỗi cho người dùng) - khi đó thoát ứng dụng.</summary>
        public static bool EnsureDatabase(string? configured)
        {
            SqlConnectionStringBuilder target;
            try
            {
                target = new SqlConnectionStringBuilder(string.IsNullOrWhiteSpace(configured) ? DefaultConnection : configured);
            }
            catch (Exception ex)
            {
                ShowError("Chuỗi kết nối DefaultConnection trong appsettings.json không hợp lệ.\n\n" + ex.Message);
                return false;
            }

            if (string.IsNullOrWhiteSpace(target.InitialCatalog)) target.InitialCatalog = ScriptDbName;
            string dbName = target.InitialCatalog;
            if (!Regex.IsMatch(dbName, "^[A-Za-z_][A-Za-z0-9_]*$"))
            {
                ShowError($"Tên CSDL \"{dbName}\" trong appsettings.json chỉ được gồm chữ không dấu, số và dấu gạch dưới.");
                return false;
            }

            string configuredServer = target.DataSource;
            string? server = FindServer(target);
            if (server == null)
            {
                ShowError(
                    $"Không kết nối được SQL Server \"{configuredServer}\" (đã thử thêm .\\SQLEXPRESS và LocalDB).\n\n" +
                    "Cách khắc phục:\n" +
                    "• Cài SQL Server Express (bản miễn phí) hoặc SQL Server LocalDB rồi mở lại ứng dụng.\n" +
                    "• Nếu đã cài: mở Services, kiểm tra dịch vụ SQL Server đang Running.\n" +
                    "• Nếu SQL Server có tên khác: sửa Server=... trong appsettings.json cạnh GUI.exe.");
                return false;
            }
            target.DataSource = server;

            DbState state;
            try
            {
                state = ReadState(target, dbName);
            }
            catch (Exception ex)
            {
                ShowError($"Kết nối được SQL Server \"{server}\" nhưng không đọc được CSDL {dbName}.\n\n" +
                          ex.GetBaseException().Message);
                return false;
            }

            if (state.NeedSchema || state.NeedSeed)
            {
                var errors = new List<string>();
                Exception? fatal = RunWithProgress(target, dbName, state, errors);
                WriteLog(server, dbName, state, errors, fatal);

                DbState after;
                try { after = ReadState(target, dbName); }
                catch (Exception ex) { fatal ??= ex; after = state; }

                if (fatal != null || after.NeedSchema)
                {
                    string detail = fatal?.GetBaseException().Message
                                    ?? string.Join("\n", errors.Take(5));
                    ShowError($"Không tạo được CSDL {dbName} trên \"{server}\".\n\n{detail}\n\nChi tiết lỗi: {LogPath}");
                    return false;
                }

                if (errors.Count > 0)
                {
                    MessageBox.Show(
                        $"Đã tạo CSDL {dbName}, nhưng có {errors.Count} câu lệnh trong script bị lỗi " +
                        $"(ứng dụng vẫn chạy được).\n\nChi tiết: {LogPath}",
                        "Khởi tạo cơ sở dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            ConnectionString = target.ConnectionString;

            // Tìm được SQL Server khác với cấu hình (vd. máy chỉ có SQLEXPRESS): ghi lại vào appsettings.json
            // để những lần mở sau kết nối ngay, không phải thử lại.
            if (!string.Equals(server, configuredServer, StringComparison.OrdinalIgnoreCase))
                TrySaveConnectionString(target.ConnectionString);

            return true;
        }

        // ------------------------------------------------------------------ dò SQL Server
        private static string? FindServer(SqlConnectionStringBuilder target)
        {
            var candidates = new List<string> { target.DataSource };
            foreach (var s in FallbackServers)
                if (!candidates.Contains(s, StringComparer.OrdinalIgnoreCase)) candidates.Add(s);

            foreach (var server in candidates)
            {
                if (string.IsNullOrWhiteSpace(server)) continue;
                try
                {
                    var b = new SqlConnectionStringBuilder(target.ConnectionString)
                    {
                        DataSource = server,
                        InitialCatalog = "master",
                        Pooling = false,
                        // LocalDB lần đầu phải khởi động instance nên cần chờ lâu hơn
                        ConnectTimeout = server.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase) ? 30 : 5
                    };
                    using var conn = new SqlConnection(b.ConnectionString);
                    conn.Open();
                    return server;
                }
                catch (SqlException)
                {
                    // thử server tiếp theo
                }
            }
            return null;
        }

        // ------------------------------------------------------------------ kiểm tra CSDL
        private static DbState ReadState(SqlConnectionStringBuilder target, string dbName)
        {
            using var conn = OpenMaster(target);

            using (var cmd = new SqlCommand("SELECT DB_ID(@n)", conn))
            {
                cmd.Parameters.AddWithValue("@n", dbName);
                if (cmd.ExecuteScalar() is null or DBNull) return new DbState(false, true, true);
            }

            conn.ChangeDatabase(dbName);

            bool needSchema = RequiredTables.Any(t => !TableExists(conn, t));
            bool needSeed = !TableExists(conn, "ProductSpecifications");
            if (!needSeed)
            {
                using var cmd = new SqlCommand("SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.ProductSpecifications) THEN 1 ELSE 0 END", conn);
                needSeed = Convert.ToInt32(cmd.ExecuteScalar()) == 0;
            }
            return new DbState(true, needSchema, needSeed);
        }

        private static bool TableExists(SqlConnection conn, string table)
        {
            using var cmd = new SqlCommand("SELECT OBJECT_ID(@t, N'U')", conn);
            cmd.Parameters.AddWithValue("@t", "dbo." + table);
            return cmd.ExecuteScalar() is not (null or DBNull);
        }

        private static SqlConnection OpenMaster(SqlConnectionStringBuilder target)
        {
            var b = new SqlConnectionStringBuilder(target.ConnectionString)
            {
                InitialCatalog = "master",
                Pooling = false
            };
            var conn = new SqlConnection(b.ConnectionString);
            conn.Open();
            return conn;
        }

        // ------------------------------------------------------------------ chạy script
        private static Exception? RunWithProgress(SqlConnectionStringBuilder target, string dbName,
            DbState state, List<string> errors)
        {
            Exception? fatal = null;
            bool running = true;

            using var form = new Form
            {
                Text = "Tech Store POS",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                ControlBox = false,
                ShowInTaskbar = true,
                BackColor = AppTheme.Surface,
                Font = AppTheme.FontRegular
            };
            form.ClientSize = new Size(form.S(460), form.S(150));

            var lblTitle = UiKit.MakeLabel(
                state.Exists ? "Đang cập nhật cơ sở dữ liệu…" : "Đang tạo cơ sở dữ liệu lần đầu…",
                new Font("Segoe UI Semibold", 12F), AppTheme.TextDark, ContentAlignment.MiddleLeft);
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = form.S(36);

            var lblStep = UiKit.MakeLabel("Chuẩn bị…", AppTheme.FontSmall, AppTheme.TextMuted, ContentAlignment.MiddleLeft);
            lblStep.Dock = DockStyle.Top;
            lblStep.Height = form.S(28);

            var bar = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = form.S(18),
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 30
            };

            var lblNote = UiKit.MakeLabel("Việc này chỉ diễn ra một lần, mất khoảng vài chục giây.",
                AppTheme.FontSmall, AppTheme.TextMuted, ContentAlignment.MiddleLeft);
            lblNote.Dock = DockStyle.Top;
            lblNote.Height = form.S(30);

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(form.S(20), form.S(14), form.S(20), form.S(10)) };
            body.Controls.Add(lblNote);
            body.Controls.Add(bar);
            body.Controls.Add(lblStep);
            body.Controls.Add(lblTitle);
            form.Controls.Add(body);

            form.FormClosing += (_, e) => { if (running) e.Cancel = true; }; // không cho đóng giữa chừng
            form.Shown += async (_, _) =>
            {
                var progress = new Progress<string>(text => lblStep.Text = text);
                try
                {
                    await Task.Run(() => RunScripts(target, dbName, state, errors, progress));
                }
                catch (Exception ex)
                {
                    fatal = ex;
                }
                running = false;
                form.Close();
            };

            form.ShowDialog();
            return fatal;
        }

        private static void RunScripts(SqlConnectionStringBuilder target, string dbName, DbState state,
            List<string> errors, IProgress<string> progress)
        {
            using var conn = OpenMaster(target);

            // database.sql tự CREATE DATABASE (nếu chưa có) rồi USE <tên CSDL>, nên chạy từ master.
            // Chạy cả khi chỉ thiếu dữ liệu mẫu: script kiểm tra trước khi tạo/chèn nên không nhân đôi.
            if (state.NeedSchema || state.NeedSeed)
                RunScript(conn, ReadResource(SchemaResource, dbName), "database.sql", errors, progress);

            if (state.NeedSeed)
            {
                conn.ChangeDatabase(dbName);
                RunScript(conn, ReadResource(SeedResource, dbName), "seed_web_linhkien.sql", errors, progress);
            }
        }

        private static void RunScript(SqlConnection conn, string script, string fileName,
            List<string> errors, IProgress<string> progress)
        {
            // Tách theo dòng "GO" giống SSMS; mỗi khối lỗi thì ghi lại rồi chạy tiếp khối sau (như SSMS).
            var batches = Regex.Split(script, @"^[ \t]*GO[ \t]*(?:--[^\r\n]*)?\r?$",
                    RegexOptions.Multiline | RegexOptions.IgnoreCase)
                .Select(b => b.Trim())
                .Where(b => b.Length > 0)
                .ToList();

            for (int i = 0; i < batches.Count; i++)
            {
                progress.Report($"{fileName}: khối lệnh {i + 1}/{batches.Count}");
                using var cmd = new SqlCommand(batches[i], conn) { CommandTimeout = 600 };
                try
                {
                    cmd.ExecuteNonQuery();
                }
                catch (SqlException ex)
                {
                    errors.Add($"{fileName}, khối {i + 1}: {ex.Message}");
                }
            }
        }

        private static string ReadResource(string name, string dbName)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Không tìm thấy script {name} nhúng trong ứng dụng.");
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            string text = reader.ReadToEnd();
            return dbName == ScriptDbName ? text : text.Replace(ScriptDbName, dbName);
        }

        // ------------------------------------------------------------------ tiện ích
        private static void TrySaveConnectionString(string connectionString)
        {
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
                if (!File.Exists(path)) return;
                var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
                if (root == null) return;
                if (root["ConnectionStrings"] is not JsonObject cs)
                {
                    cs = new JsonObject();
                    root["ConnectionStrings"] = cs;
                }
                cs["DefaultConnection"] = connectionString;
                File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                }));
            }
            catch
            {
                // Thư mục không cho ghi (vd. Program Files): bỏ qua, lần sau vẫn tự dò lại được.
            }
        }

        private static void WriteLog(string server, string dbName, DbState state, List<string> errors, Exception? fatal)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                var sb = new StringBuilder();
                sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Server={server}; Database={dbName}; " +
                              $"Exists={state.Exists}; NeedSchema={state.NeedSchema}; NeedSeed={state.NeedSeed}");
                foreach (var e in errors) sb.AppendLine("  " + e);
                if (fatal != null) sb.AppendLine("  FATAL: " + fatal);
                if (errors.Count == 0 && fatal == null) sb.AppendLine("  OK");
                File.AppendAllText(LogPath, sb.ToString());
            }
            catch
            {
                // không ghi được log thì thôi
            }
        }

        private static void ShowError(string message) =>
            MessageBox.Show(message, "Lỗi khởi động cơ sở dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
