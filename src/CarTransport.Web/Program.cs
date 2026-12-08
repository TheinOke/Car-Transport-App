using CarTransport.Web;
using CarTransport.Web.Data;
using CarTransport.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<IPasswordHasher<CustomerAccount>, PasswordHasher<CustomerAccount>>();
builder.Services.AddAuthentication(PortalAuthentication.PortalScheme)
    .AddPolicyScheme(PortalAuthentication.PortalScheme, null, options =>
    {
        options.ForwardDefaultSelector = context => PortalAuthentication.IsStaffPath(context.Request.Path)
            ? CookieAuthenticationDefaults.AuthenticationScheme
            : PortalAuthentication.CustomerScheme;
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.LoginPath = "/Admin/Account/Login";
        options.AccessDeniedPath = "/Admin/Account/Login";
        options.Cookie.Name = "CarTransport.Admin";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    })
    .AddCookie(PortalAuthentication.CustomerScheme, options =>
    {
        options.LoginPath = "/Account/Login";
        options.Cookie.Name = "CarTransport.CustomerAccount";
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
    });
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("admin-login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("customer-account", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddDbContext<CarTransportDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("CarTransport")
        ?? throw new InvalidOperationException("Configure the CarTransport connection string before using booking pages.");

    options.UseSqlServer(connectionString);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (PortalAuthentication.IsStaffPath(context.Request.Path)
        && (await context.AuthenticateAsync(PortalAuthentication.CustomerScheme)).Succeeded)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsync("The staff portal is only available in a staff session.");
        return;
    }

    await next();
});
app.UseAuthorization();

app.MapStaticAssets();

app.MapAreaControllerRoute(
    name: "admin",
    areaName: "Admin",
    pattern: "Admin/{controller=Bookings}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
