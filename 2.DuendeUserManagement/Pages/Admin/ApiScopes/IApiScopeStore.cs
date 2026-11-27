namespace Test.Pages.Admin.ApiScopes;

/// <summary>
/// The persistence contract the ApiScopes admin pages depend on; the app's configured store
/// provides the implementation. Exposes exactly the methods the Index/New/Edit/Delete PageModels
/// call (no speculative surface).
/// </summary>
public interface IApiScopeStore
{
    Task<IEnumerable<ApiScopeSummaryModel>> GetAllAsync(string? filter, CancellationToken ct);

    Task<ApiScopeModel?> GetByIdAsync(string id, CancellationToken ct);

    /// <summary>Throws <see cref="System.ComponentModel.DataAnnotations.ValidationException"/> on a duplicate name.</summary>
    Task CreateAsync(ApiScopeModel model, CancellationToken ct);

    Task UpdateAsync(ApiScopeModel model, CancellationToken ct);

    Task DeleteAsync(string id, CancellationToken ct);
}
