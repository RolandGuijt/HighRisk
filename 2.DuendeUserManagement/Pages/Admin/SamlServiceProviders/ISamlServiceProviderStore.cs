namespace Test.Pages.Admin.SamlServiceProviders;

/// <summary>
/// The persistence contract the SAML Service Provider admin pages depend on; the app's
/// configured store provides the implementation. Exposes exactly the methods the
/// Index/New/Edit/Delete PageModels call, with no speculative surface.
/// </summary>
public interface ISamlServiceProviderStore
{
    Task<IEnumerable<SamlServiceProviderSummaryModel>> GetAllAsync(string? filter, CancellationToken cancellationToken);

    Task<SamlServiceProviderEditModel?> GetByIdAsync(string id, CancellationToken cancellationToken);

    /// <summary>
    /// Throws <see cref="System.ComponentModel.DataAnnotations.ValidationException"/> on a duplicate
    /// entity id or other validation failure. Returns the new store-local id.
    /// </summary>
    Task<string> CreateAsync(SamlServiceProviderEditModel model, CancellationToken cancellationToken);

    /// <summary>
    /// Throws <see cref="System.ComponentModel.DataAnnotations.ValidationException"/> on a
    /// conflict/save error, including a stale <see cref="SamlServiceProviderEditModel"/> concurrency token.
    /// </summary>
    Task UpdateAsync(string id, SamlServiceProviderEditModel model, CancellationToken cancellationToken);

    Task DeleteAsync(string id, CancellationToken cancellationToken);
}
