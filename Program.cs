using QuanLyKTX.Data;
using QuanLyKTX.Hubs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<QuanLyKTX.Services.SePayOptions>(builder.Configuration.GetSection("SePay"));
builder.Services.AddScoped<QuanLyKTX.Services.SePayPayments>();

builder.Services.Configure<QuanLyKTX.Services.GeminiOptions>(builder.Configuration.GetSection("Gemini"));
builder.Services.AddSingleton<QuanLyKTX.Services.GeminiBudget>();
builder.Services.AddSingleton<QuanLyKTX.Services.GeminiConnectionHealth>();
builder.Services.AddHttpClient<QuanLyKTX.Services.GeminiAssistant>()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

builder.Services.AddScoped<QuanLyKTX.Services.AuditActionFilter>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<QuanLyKTX.Services.AuditActionFilter>();
    options.Filters.Add<QuanLyKTX.Services.WorkflowConflictFilter>();
});
builder.Services.AddRazorPages();
builder.Services.AddSignalR();
builder.Services.AddHostedService<QuanLyKTX.Services.RoomHoldExpiryWorker>();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services
    .AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;

        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredUniqueChars = 0;

        options.User.RequireUniqueEmail = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Auth/Login";
    options.AccessDeniedPath = "/Auth/AccessDenied";
});

builder.Services.AddDistributedMemoryCache(); // Đăng ký bộ nhớ đệm để lưu session
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30); // Thời gian session tồn tại
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// Keep the original bytes for SePay HMAC verification after MVC JSON binding.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/payments/sepay"))
        context.Request.EnableBuffering(bufferThreshold: 16384, bufferLimit: 16384);
    await next();
});

app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapHub<NotificationHub>("/notificationHub");

app.MapRazorPages();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");


app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Landing}/{id?}");

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var database = services.GetRequiredService<ApplicationDbContext>();
    if ((await database.Database.GetPendingMigrationsAsync()).Any())
        throw new InvalidOperationException("Database chưa tương thích phiên bản báo cáo tuần 6. Hãy kiểm tra migration trên database kiểm thử riêng trước; ứng dụng không tự cập nhật database.");
    await SeedData.InitializeAsync(services);
}

app.Run();
