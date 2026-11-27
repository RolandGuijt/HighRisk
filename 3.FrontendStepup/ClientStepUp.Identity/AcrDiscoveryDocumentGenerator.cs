using Duende.IdentityServer.Configuration;
using Duende.IdentityServer.ResponseHandling;
using Duende.IdentityServer.Services;
using Duende.IdentityServer.Stores;
using Duende.IdentityServer.Validation;

namespace ClientStepUp.Identity;

public class AcrDiscoveryDocumentGenerator(
    IdentityServerOptions options,
    IResourceStore resourceStore,
    IKeyMaterialService keys,
    ExtensionGrantValidator extensionGrants,
    ISecretsListParser secretParsers,
    IResourceOwnerPasswordValidator resourceOwnerValidator,
    ILogger<DiscoveryResponseGenerator> logger)
    : DiscoveryResponseGenerator(options, resourceStore, keys, extensionGrants, secretParsers, resourceOwnerValidator,
        logger)
{
    public override async Task<Dictionary<string, object>> CreateDiscoveryDocumentAsync(string baseUrl, string issuerUri, CancellationToken ct)
    {
        var result = await base.CreateDiscoveryDocumentAsync(baseUrl, issuerUri, ct);
        
        result.TryAdd(Duende.IdentityModel.OidcConstants.Discovery.AcrValuesSupported, new string[] { "1", "nope" });
        
        return result;
    }
}
