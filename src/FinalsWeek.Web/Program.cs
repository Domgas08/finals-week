using Microsoft.AspNetCore.Mvc;
using FinalsWeek.Application;
using FinalsWeek.Web.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using FinalsWeek.Web;
using OpenTelemetry.Metrics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton(sp => new UploadGuard(
    builder.Configuration.GetValue<long>("Upload:MaxSizeInBytes", 10 * 1024 * 1024)));
builder.Services.AddScoped<IDeckStore, SqlDeckStore>();

builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<ISessionStore, SqlSessionStore>();
builder.Services.AddTransient<IQuestionImporter, JsonImporter>();
builder.Services.AddSingleton<RoomRegistry>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<FinalsWeekMetrics>();

builder.Services.AddTransient<IQuestionImporter, CsvImporter>();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// Configure AppDbContext with retry logic
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorCodesToAdd: null);
    }));

builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.User.RequireUniqueEmail = true;
})
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.LogoutPath = "/logout";
    options.AccessDeniedPath = "/login";
});

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<DemoDeckSeeder>();
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter(FinalsWeekMetrics.MeterName)
        .AddPrometheusExporter());
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>();

var app = builder.Build();

// Refactor database migrations to async
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // 5 attempts to migrate with a 5 second delay
    for (int i = 0; i < 5; i++)
    {
        try
        {
            await context.Database.MigrateAsync();
            break;
        }
        catch
        {
            if (i == 4)
            {
                throw;
            }

            await Task.Delay(TimeSpan.FromSeconds(5));
        }
    }

    var seeder = scope.ServiceProvider.GetRequiredService<DemoDeckSeeder>();
    await seeder.SeedAsync();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapPrometheusScrapingEndpoint()
    .RequireHost("localhost", "web");

app.MapPost("/logout", async (SignInManager<AppUser> signInManager, [FromForm] string? returnUrl) =>
{
    await signInManager.SignOutAsync();
    return Results.LocalRedirect(string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl);
});

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
});

app.Run();

public partial class Program
{
}