namespace Test;

/// <summary>
/// Seeds the configuration/operational store and, where the active identity store needs it, the
/// identity store itself, at application startup.
/// </summary>
public static partial class SeedData
{
    public static async Task EnsureSeedDataAsync(WebApplication app)
    {
        using var scope = app.Services.GetRequiredService<IServiceScopeFactory>().CreateScope();

        await EnsureConfigurationStoreSeedDataAsync(scope.ServiceProvider);

        await EnsureIdentityStoreSeedDataAsync(app);
    }

    /// <summary>
    /// Migrates and seeds the configuration/operational store.
    /// </summary>
    private static partial Task EnsureConfigurationStoreSeedDataAsync(IServiceProvider serviceProvider);

    /// <summary>
    /// Prepares the identity store at startup: migrates and seeds users, or bootstraps the
    /// user-management schema.
    /// </summary>
    private static partial Task EnsureIdentityStoreSeedDataAsync(WebApplication app);
}
