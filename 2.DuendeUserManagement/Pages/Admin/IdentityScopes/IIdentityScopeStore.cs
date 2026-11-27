namespace Test.Pages.Admin.IdentityScopes;

/// <summary>
/// The persistence contract the IdentityScopes admin pages depend on; the app's configured store
/// provides the implementation. Exposes exactly the methods the Index/New/Edit/Delete PageModels
/// call (no speculative surface).
/// </summary>
public interface IIdentityScopeStore
{
    Task<IEnumerable<IdentityScopeSummaryModel>> GetAllAsync(string? filter, CancellationToken ct);

    Task<IdentityScopeModel?> GetByIdAsync(string id, CancellationToken ct);

    /// <summary>Throws <see cref="System.ComponentModel.DataAnnotations.ValidationException"/> on a duplicate name.</summary>
    Task CreateAsync(IdentityScopeModel model, CancellationToken ct);

    Task UpdateAsync(IdentityScopeModel model, CancellationToken ct);

    Task DeleteAsync(string id, CancellationToken ct);
}
