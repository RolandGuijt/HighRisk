namespace Test.Pages.Admin.Clients;

/// <summary>
/// The persistence contract the Clients admin pages depend on; the app's configured store
/// provides the implementation. Exposes exactly the methods the Index/New/Edit/Delete/EditSecret
/// PageModels call (no speculative surface).
/// </summary>
public interface IClientStore
{
    Task<IEnumerable<ClientSummaryModel>> GetAllAsync(string? filter, CancellationToken ct);

    Task<EditClientModel?> GetByIdAsync(string id, CancellationToken ct);

    /// <summary>Throws <see cref="System.ComponentModel.DataAnnotations.ValidationException"/> on a duplicate client id.</summary>
    Task CreateAsync(CreateClientModel model, CancellationToken ct);

    /// <summary>Throws <see cref="System.ComponentModel.DataAnnotations.ValidationException"/> on a conflict/save error.</summary>
    Task UpdateAsync(EditClientModel model, CancellationToken ct);

    Task DeleteAsync(string clientId, CancellationToken ct);

    Task SetClientSecretAsync(string clientId, string secret, string? description, CancellationToken ct);

    Task ClearClientSecretAsync(string clientId, CancellationToken ct);
}
