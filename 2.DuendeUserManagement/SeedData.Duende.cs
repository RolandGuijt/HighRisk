using Duende.IdentityServer.Admin;
using Duende.IdentityServer.Admin.IdentityResources;
using Duende.Storage.Schema;
using Serilog;

namespace Test;

public static partial class SeedData
{
    private static async partial Task EnsureConfigurationStoreSeedDataAsync(IServiceProvider serviceProvider)
    {
        // Creates the SQLite schema (tables/indexes) if it does not exist yet, and upgrades it if
        // behind. No-op if already current. See Duende.Storage.Schema.IStorageInstanceSchema.
        var schema = await serviceProvider.GetRequiredService<IStorageInstanceSchemaFactory>()
            .GetStorageInstanceSchema(CancellationToken.None);
        await schema.MigrateAsync(CancellationToken.None);

        await EnsureSeedDataAsync(serviceProvider.GetRequiredService<IIdentityResourceAdmin>());
    }

    private static async Task EnsureSeedDataAsync(IIdentityResourceAdmin identityResourceAdmin)
    {
        foreach (var resource in Config.IdentityResources)
        {
            var existing = await identityResourceAdmin.GetByNameAsync(resource.Name, CancellationToken.None);
            if (existing.Found)
            {
                Log.Debug("Identity resource {Name} already populated", resource.Name);
                continue;
            }

            Log.Debug("Identity resource {Name} being populated", resource.Name);

            var create = new CreateIdentityResource
            {
                Name = resource.Name,
                DisplayName = resource.DisplayName,
                Description = resource.Description,
                Enabled = resource.Enabled,
                ShowInDiscoveryDocument = resource.ShowInDiscoveryDocument,
                Required = resource.Required,
                Emphasize = resource.Emphasize,
                UserClaims = [.. resource.UserClaims],
            };

            var result = await identityResourceAdmin.CreateAsync(create, CancellationToken.None);
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException(
                    $"Failed to seed identity resource '{resource.Name}': {string.Join(", ", result.Errors!)}");
            }
        }
    }
}
