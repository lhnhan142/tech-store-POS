using BLL.Helpers;
using BLL.Services;
using BLL.Services.Implementations;
using BLL.Services.Interfaces;
using DAL.Context;
using DAL.Repositories.Implementations;
using DAL.Repositories.Interfaces;
using GUI.Forms.Products;
using GUI.Forms.Warehouse;
using GUI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GUI
{
    internal static class Program
    {
        public static IServiceProvider ServiceProvider { get; private set; } = null!;

        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();

            var host = Host.CreateDefaultBuilder()
                .UseContentRoot(AppContext.BaseDirectory)
                .ConfigureAppConfiguration((_, builder) =>
                    builder.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true))
                .ConfigureServices((context, services) =>
                {
                    // 1. Database
                    var cs = context.Configuration.GetConnectionString("DefaultConnection");
                    // Dùng chuỗi kết nối đã được DatabaseBootstrapper kiểm tra (có thể đã đổi sang
                    // .\SQLEXPRESS hoặc LocalDB trên máy mới); chưa có thì dùng chuỗi trong appsettings.json
                    services.AddDbContext<AppDbContext>(o => o.UseSqlServer(DatabaseBootstrapper.ConnectionString ?? cs));

                    // 2. Repositories (DAL)
                    services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
                    services.AddScoped<IUserRepository, UserRepository>();
                    services.AddScoped<IProductRepository, ProductRepository>();
                    services.AddScoped<IOrderRepository, OrderRepository>();
                    services.AddScoped<ISupplierRepository, SupplierRepository>();
                    services.AddScoped<IInventoryRepository, InventoryRepository>();
                    services.AddScoped<ICategoryRepository, CategoryRepository>();
                    services.AddScoped<IBrandRepository, BrandRepository>();
                    services.AddScoped<IInvoiceRepository, InvoiceRepository>();
                    services.AddScoped<ICustomerRepository, CustomerRepository>();
                    services.AddScoped<IReturnRepository, ReturnRepository>();
                    services.AddScoped<IReturnPolicyRepository, ReturnPolicyRepository>();
                    services.AddScoped<IStockMovementRepository, StockMovementRepository>();
                    services.AddScoped<IEmployeeRepository, EmployeeRepository>();
                    services.AddScoped<IAttendanceRepository, AttendanceRepository>();
                    services.AddScoped<IPayrollRepository, PayrollRepository>();
                    services.AddScoped<IUnitOfWork, UnitOfWork>();

                    // 3. Services (BLL)
                    services.AddScoped(typeof(IService<>), typeof(BaseService<>));
                    services.AddScoped<ISupplierService, SupplierService>();
                    services.AddScoped<IAuthService, AuthService>();
                    services.AddScoped<IInventoryService, InventoryService>();
                    services.AddScoped<IStockAlertService, StockAlertService>();
                    services.AddScoped<IProductService, ProductService>();
                    services.AddScoped<ICategoryService, CategoryService>();
                    services.AddScoped<IBrandService, BrandService>();
                    services.AddScoped<IProductExcelService, ProductExcelService>();
                    services.AddScoped<IInvoiceService, InvoiceService>();
                    services.AddScoped<ICustomerService, CustomerService>();
                    services.AddScoped<IReturnService, ReturnService>();
                    services.AddScoped<IReturnReportService, ReturnReportService>();
                    services.AddScoped<IEmployeeService, EmployeeService>();
                    services.AddScoped<IAttendanceService, AttendanceService>();
                    services.AddScoped<IPayrollService, PayrollService>();
                    services.AddScoped<IDashboardService, DashboardService>();
                    services.AddScoped<IReportExportService, ReportExportService>();
                    services.AddScoped<IBuildPcService, BuildPcService>();
                    services.AddSingleton<UserSession>();
                    services.AddSingleton<ICurrentUserService>(sp => sp.GetRequiredService<UserSession>());
                    services.AddSingleton(new ProductImageSettings
                    {
                        // Cùng thư mục mà POS đọc ảnh (Images\Products cạnh file .exe)
                        Folder = Path.Combine(AppContext.BaseDirectory, "Images", "Products")
                    });
                    services.AddSingleton(new InventorySettings
                    {
                        LowStockThreshold = context.Configuration.GetValue("Inventory:LowStockThreshold", 10)
                    });

                    // Chương trình thành viên: đọc một lần, dùng chung cho BLL và GUI.
                    var loyaltySettings = context.Configuration.GetSection("Loyalty").Get<LoyaltySettings>()
                                          ?? new LoyaltySettings();
                    services.AddSingleton(loyaltySettings);
                    LoyaltyRules.Configure(loyaltySettings);

                    // 4. Forms (Transient, mỗi lần mở là một instance mới)
                    services.AddTransient<ProductForm>();
                    services.AddTransient<CategoryForm>();
                    services.AddTransient<BrandForm>();
                    services.AddTransient<SupplierForm>();
                    services.AddTransient<ReceiptForm>();
                    services.AddTransient<IssueForm>();
                    services.AddTransient<StockTakeForm>();
                    services.AddTransient<StockAlertForm>();
                    services.AddTransient<GUI.Forms.Auth.LoginForm>();
                    services.AddTransient<GUI.Forms.Main.MainForm>();
                    services.AddTransient<GUI.Forms.InvoiceAndReturn.frmDanhSachHoaDon>();
                    services.AddTransient<GUI.Forms.InvoiceAndReturn.frmYeuCauDoiTra>();
                    services.AddTransient<GUI.Forms.InvoiceAndReturn.frmNhanHang>();
                    services.AddTransient<GUI.Forms.InvoiceAndReturn.frmBaoCaoDoiTra>();
                    services.AddTransient<GUI.Forms.Customers.CustomerManagementForm>();

                    // 5. Member 5 Modules: HR, Attendance, Payroll, Dashboard, Reports
                    services.AddTransient<GUI.Forms.HumanResource.EmployeeManagementForm>();
                    services.AddTransient<GUI.Forms.HumanResource.AttendanceManagementForm>();
                    services.AddTransient<GUI.Forms.HumanResource.PayrollManagementForm>();
                    services.AddTransient<GUI.Forms.Dashboard.DashboardForm>();
                    services.AddTransient<GUI.Forms.Reports.ReportManagementForm>();
                    services.AddTransient<GUI.Forms.Sales.BuildPcForm>();
                })
                .Build();

            ServiceProvider = host.Services;

            // Máy mới: tự dò SQL Server và tạo CSDL lần đầu từ database.sql + seed_web_linhkien.sql
            // nhúng trong exe. Máy đã có CSDL đầy đủ thì chỉ kiểm tra nhanh rồi chạy tiếp.
            var configuredCs = host.Services.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection");
            if (!DatabaseBootstrapper.EnsureDatabase(configuredCs))
                return;

            // Chạy riêng từng màn hình nếu truyền tham số dòng lệnh (tiện lợi cho việc test nhanh)
            if (args.Contains("--supplier"))
            {
                Application.Run(ServiceProvider.GetRequiredService<SupplierForm>());
                return;
            }
            if (args.Contains("--pos"))
            {
                Application.Run(new GUI.Forms.Sales.POSTestForm());
                return;
            }

            if (args.Contains("--don-hang") || args.Contains("--invoice"))
            {
                Application.Run(ServiceProvider.GetRequiredService<GUI.Forms.InvoiceAndReturn.frmDanhSachHoaDon>());
                return;
            }

            if (args.Contains("--customer") || args.Contains("--khach-hang"))
            {
                Application.Run(ServiceProvider.GetRequiredService<GUI.Forms.Customers.CustomerManagementForm>());
                return;
            }

            if (args.Contains("--print-invoice") || args.Contains("--in-hoa-don"))
            {
                var scopeFactory = ServiceProvider.GetRequiredService<IServiceScopeFactory>();
                int idIdx = Array.IndexOf(args, "--invoice-id");
                int paperIdx = Array.IndexOf(args, "--paper");
                int pdfIdx = Array.IndexOf(args, "--export-pdf");

                GUI.Forms.InvoiceAndReturn.PrintInvoiceForm frm =
                    idIdx >= 0 && idIdx + 1 < args.Length && int.TryParse(args[idIdx + 1], out int invId)
                        ? new GUI.Forms.InvoiceAndReturn.PrintInvoiceForm(scopeFactory, invId)
                        : new GUI.Forms.InvoiceAndReturn.PrintInvoiceForm(scopeFactory, string.Empty);

                if (paperIdx >= 0 && paperIdx + 1 < args.Length)
                    frm.SelectPaperSizeForPreview(args[paperIdx + 1]);

                if (pdfIdx >= 0 && pdfIdx + 1 < args.Length)
                {
                    string outPath = args[pdfIdx + 1];
                    frm.Shown += (_, _) =>
                    {
                        var timer = new System.Windows.Forms.Timer { Interval = 250 };
                        int tries = 0;
                        timer.Tick += (_, _) =>
                        {
                            tries++;
                            if (frm.IsInvoiceLoaded || tries > 40)
                            {
                                timer.Stop();
                                timer.Dispose();
                                if (frm.IsInvoiceLoaded)
                                    frm.ExportReceiptToPdfFile(outPath);
                                frm.Close();
                            }
                        };
                        timer.Start();
                    };
                }

                Application.Run(frm);
                return;
            }

            // Mặc định: Đăng nhập -> Màn hình chính -> (Đăng xuất thì quay lại Đăng nhập)
            while (true)
            {
                using (var login = ServiceProvider.GetRequiredService<GUI.Forms.Auth.LoginForm>())
                {
                    if (login.ShowDialog() != DialogResult.OK) break;   // đóng form đăng nhập = thoát
                }

                var main = ServiceProvider.GetRequiredService<GUI.Forms.Main.MainForm>();
                Application.Run(main);
                if (!main.LoggedOut) break;                             // bấm X ở MainForm = thoát hẳn
            }
        }
    }
}
