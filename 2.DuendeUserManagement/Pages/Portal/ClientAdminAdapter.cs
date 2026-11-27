using Duende.IdentityServer.Admin;
using Duende.IdentityServer.Admin.Clients;
using Duende.Storage.Querying;
using Test.Extensions;

namespace Test.Pages.Portal;

/// <summary>
/// Lists clients that advertise a third-party-initiated login URI, for the Portal's
/// <see cref="GetClientsWithLoginUrisAsync"/> surface.
/// </summary>
/// <remarks>
/// <see cref="ClientListItem"/> (the shape returned by <see cref="IClientAdmin.QueryAsync"/>) does
/// not carry <c>InitiateLoginUri</c>/<c>LogoUri</c>; those only exist on the full
/// <see cref="ClientConfiguration"/> returned by <see cref="IClientAdmin.GetByClientIdAsync"/>. The
/// product's query API has no server-side "has an InitiateLoginUri" filter, so this adapter queries
/// all clients then fetches each one's full configuration and filters/projects in-memory, since the
/// summary API omits the fields this page needs.
/// </remarks>
public class ClientAdminAdapter(IClientAdmin admin) : IPortalClientStore
{
    private const int MaxConcurrentLookups = 4;

    public async Task<IEnumerable<ThirdPartyInitiatedLoginLink>> GetClientsWithLoginUrisAsync(string? filter, CancellationToken ct)
    {
        var summaries = await StorageQueryPaging.ReadAllAsync(range =>
            admin.QueryAsync(QueryRequest.Create<ClientFilter, ClientSortField>(range), ct));

        var configs = new ClientConfiguration?[summaries.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, summaries.Count),
            new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrentLookups, CancellationToken = ct },
            async (i, token) =>
            {
                var result = await admin.GetByClientIdAsync(summaries[i].ClientId, token);
                configs[i] = result.Found ? result.Item : null;
            });

        var candidates = configs
            .Where(c => c is not null && !string.IsNullOrWhiteSpace(c.InitiateLoginUri))
            .Select(c => c!);

        if (!string.IsNullOrWhiteSpace(filter))
        {
            candidates = candidates.Where(c =>
                c.ClientId.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                (c.ClientName?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return candidates.Select(c => new ThirdPartyInitiatedLoginLink
        {
            LinkText = string.IsNullOrWhiteSpace(c.ClientName) ? c.ClientId : c.ClientName,
            InitiateLoginUri = c.InitiateLoginUri,
            LogoUri = c.LogoUri
        });
    }
}
