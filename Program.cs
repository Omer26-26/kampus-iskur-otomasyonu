using IskurOtomasyonu.Services;
using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
// Optional hosted cohort settings are kept outside wwwroot and do not contain SQL credentials.
builder.Configuration.AddJsonFile(
    Path.Combine(builder.Environment.ContentRootPath, "App_Data", "placement-cohort-settings.json"),
    optional: true, reloadOnChange: false);
// The local tunnel/reverse proxy terminates HTTPS. Trust only a loopback proxy's scheme header.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
});
var keyDirectory = builder.Configuration["DataProtection:KeyDirectory"];
if (!string.IsNullOrWhiteSpace(keyDirectory))
{
    var protection = builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(Path.GetFullPath(keyDirectory, builder.Environment.ContentRootPath)))
        .SetApplicationName("IskurOtomasyonu");
    if (OperatingSystem.IsWindows())
        protection.ProtectKeysWithDpapi(protectToLocalMachine: builder.Configuration.GetValue<bool>("DataProtection:ProtectKeysToLocalMachine"));
}

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<IskurOtomasyonu.Services.LegacyRoleFilter>();
    options.Filters.Add<RegistrationModeFilter>();
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.ResponseCacheAttribute
    {
        NoStore = true,
        Location = Microsoft.AspNetCore.Mvc.ResponseCacheLocation.None
    });
}).AddRazorRuntimeCompilation();
// Keep the development contract focused on the versioned program API.
builder.Services.AddOpenApi("v1", options =>
{
    options.ShouldInclude = description => description.RelativePath?.StartsWith(
        "api/v1/", StringComparison.OrdinalIgnoreCase) == true;
});

// MSSQL Entity Framework Core DbContext
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (!string.IsNullOrEmpty(connectionString))
{
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlServer(connectionString));
    builder.Services.AddDbContext<ProgramDbContext>(options => options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("ProgramMigrationHistory")));
}
builder.Services.AddDbContextFactory<LegacyDbContext>(options=>options.UseSqlServer(connectionString,sql=>sql.MigrationsHistoryTable("LegacyMigrationHistory")));
builder.Services.AddSingleton<RelationalAttendanceStore>();
builder.Services.AddScoped<ProgramIdentityService>();
builder.Services.AddScoped<PilotCohortProvisioningService>();
builder.Services.AddScoped<ProgramLegacyBridge>();
builder.Services.AddScoped<ProgramAccess>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<IskurOtomasyonu.Models.ProgramPublicInfoOptions>(builder.Configuration.GetSection("ProgramPublicInfo"));
builder.Services.AddRateLimiter(options => {
    options.RejectionStatusCode=429;
    options.AddPolicy("login",context=>RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString()??"local",_=>new FixedWindowRateLimiterOptions { PermitLimit=20,Window=TimeSpan.FromMinutes(1),QueueLimit=0 }));
});

// Session desteği
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.Name = ".IskurAdmin.Session";
});

// Register application services
builder.Services.AddHttpClient();
var dataMode=builder.Configuration["DataBackend:Mode"]??"SqlServer";
if(dataMode is not ("SqlServer" or "Supabase"))throw new InvalidOperationException("DataBackend:Mode SqlServer veya Supabase olmalıdır.");
builder.Services.AddSingleton<SupabaseService>();
builder.Services.AddScoped<SqlApplicationStore>();
builder.Services.AddScoped<ISupabaseService>(sp=>dataMode=="SqlServer"?sp.GetRequiredService<SqlApplicationStore>():sp.GetRequiredService<SupabaseService>());
builder.Services.AddSingleton<MemberService>();
builder.Services.AddSingleton<AttendanceService>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<RegistrationModeService>();
builder.Services.AddScoped<StaffService>();
builder.Services.AddScoped<DemoLoginService>();
builder.Services.AddScoped<HostedDemoAccountRetirementService>();
builder.Services.AddHostedService<OneTimeDemoLibraryRetirement>();
builder.Services.AddHostedService<OneTimeDepartmentLeadershipMigration>();
builder.Services.AddScoped<ITaahhutnameService, TaahhutnameService>();

var app = builder.Build();
if (app.Configuration.GetValue<bool>("PilotEnvironment:Enabled") ||
    app.Configuration.GetValue<bool>("PlacementCohort:SharedDatabaseStagingEnabled"))
{
    using var pilotScope = app.Services.CreateScope();
    PilotEnvironmentGuard.EnsureAllowed(app.Configuration,
        pilotScope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
}
await OneTimeProgramMigration.ApplyIfRequestedAsync(app);
await OneTimePlacementCohortImport.ApplyIfRequestedAsync(app);
await OneTimeRealSuperBootstrap.ApplyIfRequestedAsync(app);
await OneTimeSyntheticAccountsBootstrap.ApplyIfRequestedAsync(app);
app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.Use(async (context,next) => {context.Response.Headers["Referrer-Policy"]="no-referrer";context.Response.Headers["X-Content-Type-Options"]="nosniff";await next();});
// Geçmiş wwwroot yüklemeleri de doğrudan statik URL ile sunulmaz.
app.Use(async (context,next) => { if(context.Request.Path.StartsWithSegments("/uploads")) { context.Response.StatusCode=404; return; } await next(); });
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseSession();

app.UseAuthorization();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

