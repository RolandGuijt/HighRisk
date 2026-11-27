using Test.Authentication;
using Serilog;

namespace Test;

public static partial class SeedData
{
    /// <summary>
    /// Migrates the UserManagement schema, then registers/updates the user-profile attribute
    /// schema (see Authentication/UserAttributes.cs). Users themselves are never seeded here;
    /// they self-signup via the OTP login flow.
    /// </summary>
    private static async partial Task EnsureIdentityStoreSeedDataAsync(WebApplication app)
    {
        Log.Information("Bootstrapping user management schema...");
        using (var scope = app.Services.CreateScope())
        {
            var schema = await scope.ServiceProvider.GetRequiredService<Duende.Storage.Schema.IStorageInstanceSchemaFactory>()
                .GetStorageInstanceSchema(Duende.Storage.StorageInstanceId.Default, app.Lifetime.ApplicationStopping);
            await schema.MigrateAsync(app.Lifetime.ApplicationStopping);
            await scope.ServiceProvider.GetRequiredService<Duende.Storage.EntityAttributeValue.ISchemaAdmin>()
                .BootstrapAsync(app.Lifetime.ApplicationStopping);
        }
        Log.Information("Done bootstrapping user management schema.");

        if (app.Services.GetRequiredService<OtpDeliveryInfo>().IsConsole)
        {
            Log.Warning("OTP codes are written to the console. Configure the Smtp section before going live.");
        }
    }
}
