using Livumile.Services;
using Livumile.Models;
using Livumile.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Configure PayFast settings
builder.Services.Configure<PayFastSettings>(
    builder.Configuration.GetSection("PayFast"));

// Register PayFast service
builder.Services.AddScoped<PayFastService>();

// Register HTTP client for PayFast server communication
builder.Services.AddHttpClient();

// Configure trusted forwarded headers for ngrok.
// Only one trusted proxy hop is processed.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;

    options.ForwardLimit = 1;

    // Accept only the current ngrok hostname.
    options.AllowedHosts.Add(
        "overarch-squeezing-earmuff.ngrok-free.dev");
});

// Retrieve PostgreSQL connection string
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string was not found.");

// Register database context
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

// Configure Identity
builder.Services.AddIdentity<IdentityUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
// Configure Identity security settings
builder.Services.Configure<IdentityOptions>(options =>
{
    // Require unique email addresses
    options.User.RequireUniqueEmail = true;

    // Account lockout protection
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

    // Email verification will be enabled later
    options.SignIn.RequireConfirmedEmail = false;
});

// Register MVC
builder.Services.AddControllersWithViews();

var app = builder.Build();
// Create the Admin role and assign it to the configured administrator.
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = services.GetRequiredService<UserManager<IdentityUser>>();

    const string adminRole = "Admin";

    if (!await roleManager.RoleExistsAsync(adminRole))
    {
        var roleResult = await roleManager.CreateAsync(
            new IdentityRole(adminRole));

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join("; ", roleResult.Errors.Select(e => e.Description)));
        }
    }

    var adminEmail = builder.Configuration["Admin:Email"];

    if (string.IsNullOrWhiteSpace(adminEmail))
    {
        throw new InvalidOperationException(
            "Admin email is missing from User Secrets.");
    }

    var adminUser = await userManager.FindByEmailAsync(adminEmail);

    if (adminUser != null &&
     !await userManager.IsInRoleAsync(adminUser, adminRole))
    {
        await userManager.AddToRoleAsync(adminUser, adminRole);
    }

    if (!await userManager.IsInRoleAsync(adminUser, adminRole))
    {
        var assignmentResult = await userManager.AddToRoleAsync(
            adminUser, adminRole);

        if (!assignmentResult.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join("; ", assignmentResult.Errors.Select(e => e.Description)));
        }
    }
}
// Process forwarded headers before HTTPS redirection and HSTS.
app.UseForwardedHeaders();

// Configure HTTP request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();