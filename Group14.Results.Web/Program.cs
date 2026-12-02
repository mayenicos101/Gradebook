using System.Threading.RateLimiting;
using Group14.Results.Web.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;

// Handle the one-time teacher setup command separately from web hosting.
bool createTeacher = args.Contains("--create-teacher", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != "--create-teacher").ToArray());
// Read the database connection from the app configuration.
var connectionString = builder.Configuration.GetConnectionString("Results")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Results to the PostgreSQL connection string.");
int curriculumStartYear = builder.Configuration.GetValue("Curriculum:StartYear", 2026);
if (curriculumStartYear is < 1900 or > 9998)
{
    throw new InvalidOperationException("Curriculum__StartYear must be between 1900 and 9998.");
}

// Share one pooled PostgreSQL data source across requests.
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(
    new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = "group14" }.ConnectionString));
builder.Services.AddSingleton<ResultStore>();
builder.Services.AddSingleton<IPasswordHasher<string>, PasswordHasher<string>>();
// Keep signed-in users in a cookie with a four-hour lifetime.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/SignIn";
    options.AccessDeniedPath = "/AccessDenied";
    options.Cookie.Name = "Group14.Results";
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(4);
});
// Require the correct role for each protected section.
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ResultStore.TeacherRole, policy => policy.RequireRole(ResultStore.TeacherRole))
    .AddPolicy(ResultStore.StudentRole, policy => policy.RequireRole(ResultStore.StudentRole));
// Limit repeated sign-in attempts from the same address.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("sign-in", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 24, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddRazorPages(options => options.Conventions
    .AuthorizePage("/Index")
    .AuthorizeFolder("/Teacher", ResultStore.TeacherRole)
    .AuthorizeFolder("/Student", ResultStore.StudentRole));

// Use temporary cookie keys for a local development run.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
}

var app = builder.Build();
var store = app.Services.GetRequiredService<ResultStore>();
// Create the tables and preload the semester courses before serving pages.
await store.InitializeAsync(curriculumStartYear);

if (createTeacher)
{
    string? username = app.Configuration["Group14Bootstrap:Username"]?.Trim();
    string? password = app.Configuration["Group14Bootstrap:Password"];
    if (string.IsNullOrWhiteSpace(username) || username.Length > 80 ||
        string.IsNullOrWhiteSpace(password) || password.Length is < 12 or > 128)
    {
        throw new InvalidOperationException(
            "Set Group14Bootstrap__Username and Group14Bootstrap__Password (12 to 128 characters).");
    }

    // Hash the teacher password before saving the account.
    var hasher = app.Services.GetRequiredService<IPasswordHasher<string>>();
    int created = await store.AddTeacherAsync(username, hasher.HashPassword(username, password));
    Console.WriteLine(created == 1 ? "Teacher account created." : "That username already exists.");
    Environment.ExitCode = created == 1 ? 0 : 1;
    return;
}

// Use HTTPS and a generic error page when hosted outside development.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
// Prevent browser caches from retaining result pages.
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    await next(context);
});
app.UseRouting();
app.UseRateLimiter();
// Read the signed-in identity before checking the route permissions.
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
await app.RunAsync();
