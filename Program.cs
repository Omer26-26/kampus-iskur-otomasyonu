using IskurOtomasyonu.Data;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<IskurDbContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("IskurDatabase"));
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PolicyNames.FacultyManagement, policy =>
        policy.RequireRole(RoleNames.FacultySecretary, RoleNames.DeanOffice, RoleNames.FacultyAdministration, RoleNames.Coordinator));
    options.AddPolicy(PolicyNames.DepartmentManagement, policy =>
        policy.RequireRole(RoleNames.DepartmentHead));
    options.AddPolicy(PolicyNames.AdvisorWork, policy =>
        policy.RequireRole(RoleNames.Advisor));
    options.AddPolicy(PolicyNames.TaskAssignment, policy =>
        policy.RequireRole(RoleNames.Advisor, RoleNames.DepartmentHead, RoleNames.FacultySecretary,
            RoleNames.DeanOffice, RoleNames.FacultyAdministration, RoleNames.Coordinator));
});
builder.Services.AddSingleton<ICourseScheduleProvider, DemoSumobCourseScheduleProvider>();
builder.Services.AddScoped<DemoScheduleService>();
builder.Services.AddScoped<WorkPlanPolicyProvider>();
builder.Services.AddScoped<MonthlyPlanWorkflow>();
builder.Services.AddScoped<LeaveService>();
builder.Services.AddScoped<StudentTaskService>();
builder.Services.Configure<IskurOtomasyonu.Models.PaymentSettings>(builder.Configuration.GetSection("Payments"));
builder.Services.AddScoped<PaymentEstimateService>();
builder.Services.AddScoped<VizeStudentService>();
builder.Services.AddScoped<StaffWorkQueryService>();
builder.Services.AddSingleton<ApplicationService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<IskurDbContext>();
    await db.Database.MigrateAsync();
    await DemoDataSeeder.SeedAsync(db);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();

app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
