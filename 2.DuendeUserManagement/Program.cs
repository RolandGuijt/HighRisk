using System.Globalization;
using System.Text;
using Duende.IdentityServer.Licensing;
using Test;
using Test.Extensions;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

Log.Information("Starting up");

try
{
    var builder = WebApplication.CreateBuilder(args);

    var app = builder
        .ConfigureLogging()
        .ConfigureServices()
        .ConfigurePipeline();

    // Bootstraps the DB schema and any demo/seed data at startup. Consider a different approach
    // for production (e.g. running migrations as a separate deployment step).
    Log.Information("Seeding database...");
    await SeedData.EnsureSeedDataAsync(app);
    Log.Information("Done seeding database.");

    // Example, opt-in admin bootstrap (see AdminBootstrap.cs): does nothing unless
    // AdminBootstrap:Email is configured. Never grants admin from self-signup; only promotes a
    // configured, locally-verified email address. Safe and idempotent to run on every startup.
    using (var adminBootstrapScope = app.Services.CreateScope())
    {
        await AdminBootstrap.EnsureConfiguredAdminAsync(
            adminBootstrapScope.ServiceProvider,
            app.Configuration,
            app.Lifetime.ApplicationStopping);
    }

    if (app.Environment.IsDevelopment())
    {
        _ = app.Lifetime.ApplicationStopping.Register(() =>
        {
            var usage = app.Services.GetRequiredService<LicenseUsageSummary>();
            Console.Write(Summary(usage));
        });
    }

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Unhandled exception");

    // Without this, the catch above silently swallows the exception and the process exits 0 -
    // e.g. an invalid Smtp startup configuration (see SmtpOptionsValidator) would be logged as
    // fatal but still report success to any process supervisor/orchestrator/CI step checking the
    // exit code.
    Environment.ExitCode = 1;
}
finally
{
    Log.Information("Shut down complete");
    Log.CloseAndFlush();
}

static string Summary(LicenseUsageSummary usage)
{
    var sb = new StringBuilder();
    _ = sb.AppendLine("IdentityServer Usage Summary:");
    _ = sb.AppendLine(CultureInfo.InvariantCulture, $"  License: {string.Join(", ", usage.EntitledSkus)}");
    var features = usage.FeaturesUsed.Count > 0 ? string.Join(", ", usage.FeaturesUsed) : "None";
    _ = sb.AppendLine(CultureInfo.InvariantCulture, $"  Business and Enterprise Edition Features Used: {features}");
    _ = sb.AppendLine(CultureInfo.InvariantCulture, $"  {usage.ClientsUsed.Count} Client Id(s) Used");
    _ = sb.AppendLine(CultureInfo.InvariantCulture, $"  {usage.IssuersUsed.Count} Issuer(s) Used");

    return sb.ToString();
}
