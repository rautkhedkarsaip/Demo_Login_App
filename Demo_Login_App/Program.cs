using Demo_Login_App.Data;
using Demo_Login_App.Filters;
using Demo_Login_App.Middleware;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.MSSqlServer;
using StackExchange.Redis;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using Demo_Login_App.Services;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = true)
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Enable Razor Pages (project is Razor Pages first)
builder.Services.AddRazorPages();
builder.Services.AddControllersWithViews();

builder.Services.AddSignalR();
builder.Services.AddSingleton<ISessionTracker, SessionTracker>();
builder.Services.AddSingleton<INotificationService, NotificationService>();
builder.Services.AddHostedService<SessionMonitorService>();

builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var configuration = ConfigurationOptions.Parse("localhost:6379", true);
    configuration.AbortOnConnectFail = false;
    return ConnectionMultiplexer.Connect(configuration);
});

// Configure Identity cookie (forms) behavior and paths
builder.Services.ConfigureApplicationCookie(options =>
{
        options.Cookie.Name = "AuthCookie";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(15);
        options.SlidingExpiration = false;
        options.LoginPath = "/Account/Login";

        options.Events = new CookieAuthenticationEvents
        {
            OnSignedIn = context =>
            {
                // Set a non-HttpOnly cookie so client JS can detect expiry and show a popup
                var expiry = DateTimeOffset.UtcNow.AddMinutes(15);
                context.Response.Cookies.Append("AuthExpiry", expiry.ToString("o"), new CookieOptions
                {
                    HttpOnly = false,
                    Expires = expiry,
                    Secure = context.Request.IsHttps,
                    Path = "/"
                });

                return Task.CompletedTask;
            },
            OnSigningOut = context =>
            {
                // Remove client-side expiry cookie on sign-out
                context.Response.Cookies.Delete("AuthExpiry");
                return Task.CompletedTask;
            }
        };
    });

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new ArgumentException("Connection string 'SqlDBConnection' not found or empty.");
}

var columnOptions = new ColumnOptions();
columnOptions.AdditionalColumns = new Collection<SqlColumn>
{
    new SqlColumn { ColumnName = "RequestPath", DataType = SqlDbType.NVarChar, DataLength = 200 },
    new SqlColumn { ColumnName = "Method", DataType = SqlDbType.NVarChar, DataLength = 20 },
    new SqlColumn { ColumnName = "StatusCode", DataType = SqlDbType.Int },
    new SqlColumn { ColumnName = "UserName", DataType = SqlDbType.NVarChar, DataLength = 200 },
    new SqlColumn { ColumnName = "DurationMs", DataType = SqlDbType.Float }
};

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)  
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("Logs/log-.txt", rollingInterval: RollingInterval.Day)
    .CreateBootstrapLogger();
 
builder.Host.UseSerilog();

// Enable Serilog SelfLog to capture any sink errors during startup (table creation, permissions)
Serilog.Debugging.SelfLog.Enable(msg => File.AppendAllText("serilog-selflog.txt", msg + System.Environment.NewLine));

// Register a dedicated SQL logger instance for middleware to write login/logout and exception events
var dbColumnOptions = new ColumnOptions
{
    AdditionalColumns = new Collection<SqlColumn>
    {
        new SqlColumn { ColumnName = "RequestPath", PropertyName = "RequestPath", DataType = SqlDbType.NVarChar, DataLength = 200 },
        new SqlColumn { ColumnName = "Method", PropertyName = "Method", DataType = SqlDbType.NVarChar, DataLength = 20 },
        new SqlColumn { ColumnName = "StatusCode", PropertyName = "StatusCode", DataType = SqlDbType.Int },
        new SqlColumn { ColumnName = "UserName", PropertyName = "UserName", DataType = SqlDbType.NVarChar, DataLength = 200, AllowNull = true },
        new SqlColumn { ColumnName = "DurationMs", PropertyName = "DurationMs", DataType = SqlDbType.Float }
    }
};

builder.Services.AddSingleton(new Demo_Login_App.Logging.RequestSqlLogger(connectionString, dbColumnOptions));
// SignalR for session notifications
builder.Services.AddSignalR();
builder.Services.AddSingleton<Demo_Login_App.Services.SessionNotifier>();

var app = builder.Build();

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
//builder.Services.AddStackExchangeRedisCache(options =>
//{
//    options.Configuration = "localhost:6379";
//    options.InstanceName = "LoginProject_";
//});

app.UseHttpsRedirection();


// Global exception middleware needs to be registered early so it can catch exceptions from downstream middleware.
app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseRouting();

app.UseAuthentication();

app.UseMiddleware<Demo_Login_App.Middleware.AuthExpiryMiddleware>();
app.UseMiddleware<RedisSessionMiddleware>();

app.UseAuthorization();

// Serilog request logging middleware should run after authentication so `HttpContext.User` is populated
// and after routing so `StatusCode` reflects endpoint execution. Register it here to ensure the
// middleware sees authenticated requests and accurate response status codes.
app.UseMiddleware<SerilogLoggingMiddleware>();

// Map SignalR hub
app.MapHub<Demo_Login_App.Hubs.SessionHub>("/sessionhub");




app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.MapHub<Demo_Login_App.Hubs.NotificationHub>("/notificationHub");

app.Run();
