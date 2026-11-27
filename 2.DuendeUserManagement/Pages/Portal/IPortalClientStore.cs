namespace Test.Pages.Portal;

/// <summary>
/// The persistence contract the Portal's third-party-initiated-login client list depends on; the
/// app's configured store provides the implementation.
/// </summary>
public interface IPortalClientStore
{
    Task<IEnumerable<ThirdPartyInitiatedLoginLink>> GetClientsWithLoginUrisAsync(string? filter, CancellationToken ct);
}
