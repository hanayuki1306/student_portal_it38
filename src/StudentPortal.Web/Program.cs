using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Threading.RateLimiting;
using Microsoft.Extensions.WebEncoders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Data;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;
using StudentPortal.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- CSDL: SQLite (chạy giống nhau trên macOS ARM64 và Windows) ----------
// Đường dẫn file .db trong appsettings là tương đối; ghép với ContentRoot bằng Path.Combine
// để không phụ thuộc dấu "/" hay "\" của từng hệ điều hành.
var connectionString = SqlitePath.Resolve(
    builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=App_Data/studentportal.db",
    builder.Environment.ContentRootPath);

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));

// ---------- Identity: đăng nhập, vai trò, khóa tài khoản ----------
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;              // sai 5 lần thì khóa
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<VietnameseIdentityErrorDescriber>();

// ---------- Cookie xác thực ----------
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "StudentPortal.Auth";
    options.Cookie.HttpOnly = true;                               // JS không đọc được cookie (chống XSS đánh cắp phiên)
    options.Cookie.SameSite = SameSiteMode.Lax;                   // hạn chế gửi cookie từ site khác (CSRF)
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromHours(2);
    options.SlidingExpiration = true;
});

// Khi Admin khóa tài khoản / đổi mật khẩu, phiên đăng nhập cũ bị vô hiệu sau tối đa 1 phút
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

// ---------- Giới hạn tần suất đăng nhập / đăng ký (chống dò mật khẩu, dò mã SV + ngày sinh) ----------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitPolicies.Auth, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// ---------- Session: ghi nhớ bộ lọc gần nhất của người dùng ----------
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "StudentPortal.Session";
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// ---------- Cache ----------
builder.Services.AddMemoryCache();
builder.Services.AddResponseCaching();
var redis = builder.Configuration["Cache:RedisConnection"];
if (!string.IsNullOrWhiteSpace(redis))
{
    // Bật Redis: đặt Cache:RedisConnection = "localhost:6379" (chạy Redis bằng Docker)
    builder.Services.AddStackExchangeRedisCache(o =>
    {
        o.Configuration = redis;
        o.InstanceName = "StudentPortal:";
    });
}
else
{
    // Mặc định: IDistributedCache lưu trong bộ nhớ, không cần cài thêm gì
    builder.Services.AddDistributedMemoryCache();
}

// ---------- Anti-forgery: AJAX gửi token qua header ----------
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    options.Cookie.Name = "StudentPortal.Antiforgery";
    options.Cookie.HttpOnly = true;
});

builder.Services.AddControllersWithViews(options =>
{
    // Mọi request POST/PUT/DELETE đều phải có anti-forgery token
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    // Thông báo lỗi binding mặc định bằng tiếng Việt
    var m = options.ModelBindingMessageProvider;
    m.SetValueMustBeANumberAccessor(f => $"{f} phải là số.");
    m.SetAttemptedValueIsInvalidAccessor((v, f) => $"Giá trị '{v}' không hợp lệ cho {f}.");
    m.SetValueIsInvalidAccessor(v => $"Giá trị '{v}' không hợp lệ.");
    m.SetValueMustNotBeNullAccessor(f => $"Vui lòng nhập {f}.");
    m.SetMissingBindRequiredValueAccessor(f => $"Thiếu giá trị cho {f}.");
    m.SetUnknownValueIsInvalidAccessor(f => $"Giá trị của {f} không hợp lệ.");
    m.SetNonPropertyAttemptedValueIsInvalidAccessor(v => $"Giá trị '{v}' không hợp lệ.");
    m.SetNonPropertyValueMustBeANumberAccessor(() => "Giá trị phải là số.");
});

// Razor mặc định mã hóa ký tự tiếng Việt thành &#x1EC5;... Cho phép giữ nguyên Unicode
// (vẫn mã hóa < > " ' & nên không ảnh hưởng chống XSS), HTML gọn và dễ đọc hơn.
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

builder.Services.AddScoped<ICatalogService, CatalogService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<ICacheInvalidator, CacheInvalidator>();

var app = builder.Build();

// ---------- Tạo CSDL + dữ liệu mẫu ----------
await DbSeeder.InitializeAsync(app.Services, app.Configuration, app.Logger);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");
app.UseSecurityHeaders();
if (app.Configuration.GetValue("UseHttpsRedirection", false))
{
    app.UseHttpsRedirection();
}

// Cố định culture cho cả Mac và Windows: máy cài locale vi-VN dùng dấu phẩy thập phân
// nên "3.25" từ <input type="number"> sẽ không parse được. Ngày tháng hiển thị dùng format riêng (dd/MM/yyyy).
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture),
    SupportedCultures = [CultureInfo.InvariantCulture],
    SupportedUICultures = [CultureInfo.InvariantCulture]
});

app.UseRouting();
app.UseRateLimiter();
app.UseResponseCaching();
app.UseAuthentication();
app.UseAuthorization();
app.UseSession();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// Cho phép test tích hợp (WebApplicationFactory) truy cập
public partial class Program;
