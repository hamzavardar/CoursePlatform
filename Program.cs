using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using CoursePlatform.Data;
using CoursePlatform.Models;
using CoursePlatform.Services;

var builder = WebApplication.CreateBuilder(args);

// DbContext ve SQL Server Bağlantısı
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Identity Yapılandırması
builder.Services.AddDefaultIdentity<ApplicationUser>(options => {
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequiredLength = 8;              // En az 8 karakter (ideal olanı 8-10 arasıdır)
    options.Password.RequiredUniqueChars = 4;         // En az 4 farklı karakter içermeli ("11111111" veya "aaaaaaaa" gibi şifreleri engeller)
    options.Password.RequireDigit = true;             // En az 1 rakam zorunlu
    options.Password.RequireLowercase = true;         // En az 1 küçük harf zorunlu
    options.Password.RequireUppercase = false;        // Büyük harf zorunluluğu yok (kullanıcıyı yormamak için)
    options.Password.RequireNonAlphanumeric = false; 
    
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

// Cookie Ayarları (HTTPS Zorunlu)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(60);
    options.SlidingExpiration = true;
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});

// Özel Servis Kayıtları
builder.Services.AddScoped<IFileService, FileService>();

// Anti-Forgery (CSRF) Çerez Ayarı (HTTPS Zorunlu)
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

builder.Services.AddControllersWithViews();

var app = builder.Build();

// Veritabanı Rollerini Otomatik Yükleme
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await DbSeeder.SeedRolesAndAdminAsync(services);
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// HTTP üzerinden gelen tüm istekleri otomatik olarak HTTPS'e yönlendirir
app.UseHttpsRedirection();

// Security Headers
app.Use(async (context, next) =>
{
    context.Response.Headers.Append("X-Frame-Options", "DENY");
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");
    await next();
});

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Rota Tanımlaması
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

    app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value ?? "";
        string[] blocked = [
            "/Identity/Account/Manage/TwoFactorAuthentication",
            "/Identity/Account/Manage/EnableAuthenticator",
            "/Identity/Account/Manage/Disable2fa",
            "/Identity/Account/Manage/ResetAuthenticator",
            "/Identity/Account/Manage/GenerateRecoveryCodes",
            "/Identity/Account/Manage/ShowRecoveryCodes"
        ];

    if (blocked.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
    {
        context.Response.StatusCode = 404;
        return;
    }

    await next();
});


app.MapRazorPages();

app.Run();