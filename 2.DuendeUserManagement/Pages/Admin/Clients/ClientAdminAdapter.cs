using Duende.IdentityServer.Admin;
using Duende.IdentityServer.Admin.Clients;
using Duende.IdentityServer.Models;
using Duende.Storage;
using Duende.Storage.Querying;
using Test.Extensions;

namespace Test.Pages.Admin.Clients;

/// <summary>
/// Backs the Clients admin pages using the Duende storage <see cref="IClientAdmin"/> API. Works
/// on the shared <see cref="ClientSummaryModel"/>/<see cref="CreateClientModel"/>/
/// <see cref="EditClientModel"/> view models.
/// </summary>
public class ClientAdminAdapter(IClientAdmin admin) : IClientStore
{
    public async Task<IEnumerable<ClientSummaryModel>> GetAllAsync(string? filter, CancellationToken ct)
    {
        IReadOnlyList<ClientListItem> items;
        if (string.IsNullOrWhiteSpace(filter))
        {
            items = await ReadAsync(null, ct);
        }
        else
        {
            // Match ClientId or display name (like the EF store); the API filters one field at a time.
            var byId = await ReadAsync(new ClientFilter { ClientId = filter }, ct);
            var byName = await ReadAsync(new ClientFilter { ClientName = filter }, ct);
            items = [.. byId.Concat(byName).DistinctBy(x => x.ClientId).OrderBy(x => x.ClientId, StringComparer.Ordinal)];
        }

        // The list only surfaces clients with a single authorization_code or
        // client_credentials grant type.
        return items
            .Where(x => IsSupportedGrant(x.AllowedGrantTypes))
            .Select(x => new ClientSummaryModel
            {
                ClientId = x.ClientId,
                Name = x.ClientName,
                Flow = x.AllowedGrantTypes[0] == GrantType.ClientCredentials ? Flow.ClientCredentials : Flow.CodeFlowWithPkce
            });
    }

    private Task<IReadOnlyList<ClientListItem>> ReadAsync(ClientFilter? clientFilter, CancellationToken ct) =>
        StorageQueryPaging.ReadAllAsync(range =>
            admin.QueryAsync(QueryRequest.Create<ClientFilter, ClientSortField>(clientFilter, range), ct));

    private static bool IsSupportedGrant(IReadOnlyList<string> grants) =>
        grants.Count == 1 && grants[0] is GrantType.AuthorizationCode or GrantType.ClientCredentials;

    public async Task<EditClientModel?> GetByIdAsync(string id, CancellationToken ct)
    {
        var result = await admin.GetByClientIdAsync(id, ct);
        if (!result.Found || result.Item is null)
        {
            return null;
        }

        var client = result.Item;

        // Not editable here (same rule as the list): null instead of a crash.
        if (!IsSupportedGrant(client.AllowedGrantTypes))
        {
            return null;
        }

        return new EditClientModel
        {
            ClientId = client.ClientId,
            Name = client.ClientName,
            Flow = client.AllowedGrantTypes[0] == GrantType.ClientCredentials ? Flow.ClientCredentials : Flow.CodeFlowWithPkce,
            AllowedScopes = [.. client.AllowedScopes],
            RedirectUrisText = EditClientModel.JoinList(client.RedirectUris),
            InitiateLoginUri = client.InitiateLoginUri,
            PostLogoutRedirectUrisText = EditClientModel.JoinList(client.PostLogoutRedirectUris),
            FrontChannelLogoutUri = client.FrontChannelLogoutUri,
            BackChannelLogoutUri = client.BackChannelLogoutUri,
            AllowRememberConsent = client.AllowRememberConsent,
            RequireConsent = client.RequireConsent,
            LogoUri = client.LogoUri,
            AccessTokenLifetime = client.AccessTokenLifetime > 0 ? client.AccessTokenLifetime : 3600,
            DataVersion = result.Version.ToString()
        };
    }

    public async Task SetClientSecretAsync(string clientId, string secret, string? description, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(clientId);
        ArgumentNullException.ThrowIfNull(secret);

        var existing = await admin.GetByClientIdAsync(clientId, ct);
        if (!existing.Found || existing.Item is null)
        {
            throw new ArgumentException("Invalid Client Id");
        }

        var clientResult = await FindIdAsync(clientId, ct) ?? throw new ArgumentException("Invalid Client Id");

        // Stop at the first failed delete so the new secret is never created next to old ones.
        foreach (var s in existing.Item.ClientSecrets)
        {
            (await admin.DeleteSecretAsync(clientResult, s.Id, ct)).EnsureDeleted();
        }

        (await admin.CreateSecretAsync(clientResult, new CreateClientSecret
        {
            PlaintextValue = secret,
            Description = description
        }, ct)).EnsureSuccess();
    }

    public async Task ClearClientSecretAsync(string clientId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(clientId);

        var existing = await admin.GetByClientIdAsync(clientId, ct);
        if (!existing.Found || existing.Item is null)
        {
            throw new ArgumentException("Invalid Client Id");
        }

        var clientResult = await FindIdAsync(clientId, ct) ?? throw new ArgumentException("Invalid Client Id");

        foreach (var s in existing.Item.ClientSecrets)
        {
            (await admin.DeleteSecretAsync(clientResult, s.Id, ct)).EnsureDeleted();
        }
    }

    public async Task CreateAsync(CreateClientModel model, CancellationToken ct)
    {
        var defaultInteractiveScopes = new List<string> { "openid" };
        var defaultMachineToMachineScopes = new List<string>();

        ArgumentNullException.ThrowIfNull(model);

        // Pre-check for a friendly duplicate-id error so a create surfaces a validation message
        // instead of a raw persistence failure.
        var existingClient = await admin.GetByClientIdAsync(model.ClientId, ct);
        if (existingClient.Found)
        {
            throw new System.ComponentModel.DataAnnotations.ValidationException(
                $"A Client with the id '{model.ClientId}' already exists.");
        }

        var create = new CreateClient
        {
            ClientId = model.ClientId.Trim(),
            ClientName = model.Name?.Trim(),
            RequireConsent = model.RequireConsent,
            AllowRememberConsent = model.AllowRememberConsent,
            AccessTokenLifetime = 3600,
            AllowedGrantTypes = model.Flow == Flow.ClientCredentials
                ? [GrantType.ClientCredentials]
                : [GrantType.AuthorizationCode],
            AllowedScopes = model.Flow == Flow.CodeFlowWithPkce ? defaultInteractiveScopes : defaultMachineToMachineScopes,
            AllowOfflineAccess = model.Flow != Flow.ClientCredentials
        };

        if (!string.IsNullOrWhiteSpace(model.Secret))
        {
            create.ClientSecrets.Add(new CreateClientSecret { PlaintextValue = model.Secret });
        }

        InferInteractiveClientUrls(create, model.BaseUrl?.Trim() ?? string.Empty);

        var result = await admin.CreateAsync(create, ct);
        if (!result.IsSuccess)
        {
            throw new System.ComponentModel.DataAnnotations.ValidationException(
                string.Join("; ", result.Errors.Select(e => e.Message)));
        }
    }

    public async Task UpdateAsync(EditClientModel model, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(model);

        var existing = await admin.GetByClientIdAsync(model.ClientId, ct);
        if (!existing.Found || existing.Item is null)
        {
            throw new ArgumentException("Invalid Client Id");
        }

        if (!IsSupportedGrant(existing.Item.AllowedGrantTypes))
        {
            throw new ArgumentException("Invalid Client Id");
        }

        var update = existing.Item.ToUpdate();
        update.ClientName = model.Name?.Trim();
        update.RequireConsent = model.RequireConsent;
        update.AllowRememberConsent = model.AllowRememberConsent;
        update.LogoUri = model.LogoUri?.Trim();
        update.AccessTokenLifetime = model.AccessTokenLifetime > 0 ? model.AccessTokenLifetime : 3600;
        update.AllowedScopes = [.. model.AllowedScopes];

        if (existing.Item.AllowedGrantTypes.Contains(GrantType.AuthorizationCode))
        {
            update.RedirectUris = EditClientModel.ParseList(model.RedirectUrisText);
            update.InitiateLoginUri = model.InitiateLoginUri;
            update.PostLogoutRedirectUris = EditClientModel.ParseList(model.PostLogoutRedirectUrisText);
            update.FrontChannelLogoutUri = model.FrontChannelLogoutUri?.Trim();
            update.BackChannelLogoutUri = model.BackChannelLogoutUri?.Trim();
        }

        if (!DataVersion.TryCreate(model.DataVersion, out var expectedVersion))
        {
            throw new System.ComponentModel.DataAnnotations.ValidationException("Missing or invalid concurrency token; please reload and try again.");
        }

        var clientResult = await FindIdAsync(model.ClientId, ct) ?? throw new ArgumentException("Invalid Client Id");

        var result = await admin.UpdateAsync(clientResult, update, expectedVersion, ct);
        if (!result.IsSuccess)
        {
            throw new System.ComponentModel.DataAnnotations.ValidationException(
                string.Join("; ", result.Errors.Select(e => e.Message)));
        }
    }

    public async Task DeleteAsync(string clientId, CancellationToken ct)
    {
        // Already gone (e.g. deleted concurrently) counts as success.
        if (await FindIdAsync(clientId, ct) is not { } id)
        {
            return;
        }

        (await admin.DeleteAsync(id, ct)).EnsureDeleted();
    }

    private async Task<ClientId?> FindIdAsync(string clientId, CancellationToken ct)
    {
        var clientFilter = new ClientFilter { ClientId = clientId };
        var items = await StorageQueryPaging.ReadAllAsync(range =>
            admin.QueryAsync(QueryRequest.Create<ClientFilter, ClientSortField>(clientFilter, range), ct));
        var match = items.FirstOrDefault(x => x.ClientId == clientId);
        return match?.Id;
    }

    private static void InferInteractiveClientUrls(CreateClient client, string baseUrl)
    {
        if (client.AllowedGrantTypes.Contains(GrantType.ClientCredentials) || string.IsNullOrWhiteSpace(baseUrl))
        {
            return;
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
        {
            return;
        }

        var trimmed = baseUrl.TrimEnd('/');
        client.RedirectUris = [$"{trimmed}/signin-oidc"];
        client.InitiateLoginUri = $"{trimmed}/account/login";
        client.PostLogoutRedirectUris = [$"{trimmed}/signout-callback-oidc"];
        client.FrontChannelLogoutUri = $"{trimmed}/signout-oidc";
    }
}
