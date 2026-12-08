using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Services;

var builder = WebApplication.CreateBuilder(args);

// Use US format for prices ($) and numbers throughout the site
var culture = new CultureInfo("en-US");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddUserManager<ShopUserManager>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Secure authentication cookie
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;                              // JavaScript cannot read it
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;     // sent over HTTPS only
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

builder.Services.AddControllersWithViews();

// Session (used for the guest shopping cart)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CartService>();

// AI assistant (settings: appsettings.json + User Secrets for the API key)
builder.Services.Configure<AiAssistantOptions>(builder.Configuration.GetSection("AiAssistant"));
builder.Services.AddHttpClient<GeminiAiService>();

// Rate limiting: max 10 AI questions per minute per user (or per IP for guests)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("ai", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.Identity?.Name
                          ?? httpContext.Connection.RemoteIpAddress?.ToString()
                          ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Too many questions in a short time. Please wait a minute and try again." },
            cancellationToken);
    };
});

var app = builder.Build();
await DbSeeder.SeedAsync(app.Services);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/HttpStatus", "?code={0}");

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseSession();

// Identity's built-in account pages: keep only what the shop uses
// (Register, Login, Logout, Access denied, Change password).
// The other pages need an email server or are not part of the project, so they redirect.
var blockedAccountPages = new HashSet<string>
{
    "/identity/account/forgotpassword",
    "/identity/account/forgotpasswordconfirmation",
    "/identity/account/resetpassword",
    "/identity/account/resetpasswordconfirmation",
    "/identity/account/resendemailconfirmation",
    "/identity/account/confirmemail",
    "/identity/account/confirmemailchange",
    "/identity/account/registerconfirmation",
    "/identity/account/externallogin",
    "/identity/account/loginwith2fa",
    "/identity/account/loginwithrecoverycode"
};

app.Use(async (context, next) =>
{
    var path = (context.Request.Path.Value ?? "").TrimEnd('/').ToLowerInvariant();

    if (path.StartsWith("/identity/account/manage") && path != "/identity/account/manage/changepassword")
    {
        context.Response.Redirect("/Identity/Account/Manage/ChangePassword");
        return;
    }

    if (blockedAccountPages.Contains(path))
    {
        context.Response.Redirect("/Identity/Account/Login");
        return;
    }

    await next();
});

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();