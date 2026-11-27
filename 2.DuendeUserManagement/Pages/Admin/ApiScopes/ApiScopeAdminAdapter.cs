using System.ComponentModel.DataAnnotations;
using Duende.IdentityServer.Admin;
using Duende.IdentityServer.Admin.ApiScopes;
using Duende.Storage;
using Duende.Storage.Querying;
using Test.Extensions;

namespace Test.Pages.Admin.ApiScopes;

/// <summary>
/// Backs the ApiScopes admin pages using the Duende storage <see cref="IApiScopeAdmin"/> API.
/// Works on the shared <see cref="ApiScopeSummaryModel"/>/<see cref="ApiScopeModel"/> view models.
/// </summary>
public class ApiScopeAdminAdapter(IApiScopeAdmin admin) : IApiScopeStore
{
    private static readonly string[] WellKnownClaims =
    [
        "role", "scope", "email", "name", "given_name", "family_name", "middle_name",
        "nickname", "preferred_username", "profile", "picture", "website"
    ];

    public async Task<IEnumerable<ApiScopeSummaryModel>> GetAllAsync(string? filter, CancellationToken ct)
    {
        var scopeFilter = string.IsNullOrWhiteSpace(filter) ? null : new ApiScopeFilter { Name = filter };
        var items = await StorageQueryPaging.ReadAllAsync(range =>
            admin.QueryAsync(QueryRequest.Create<ApiScopeFilter, ApiScopeSortField>(scopeFilter, range), ct));

        return items.Select(x => new ApiScopeSummaryModel
        {
            Name = x.Name,
            DisplayName = x.DisplayName
        });
    }

    public async Task<ApiScopeModel?> GetByIdAsync(string id, CancellationToken ct)
    {
        var result = await admin.GetByNameAsync(id, ct);
        if (!result.Found || result.Item is null)
        {
            return null;
        }

        var scope = result.Item;
        var combinedClaims = scope.UserClaims.Concat(WellKnownClaims).Distinct().ToArray();

        return new ApiScopeModel
        {
            Name = scope.Name,
            DisplayName = scope.DisplayName,
            UserClaims = [.. scope.UserClaims],
            ClaimsSuggestions = combinedClaims,
            DataVersion = result.Version.ToString()
        };
    }

    public async Task CreateAsync(ApiScopeModel model, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(model);

        // Pre-check for a friendly duplicate-name error so a create surfaces a validation message
        // instead of a raw persistence failure.
        var existing = await admin.GetByNameAsync(model.Name, ct);
        if (existing.Found)
        {
            throw new ValidationException($"An API Scope with the name '{model.Name}' already exists.");
        }

        var create = new CreateApiScope
        {
            Name = model.Name,
            DisplayName = model.DisplayName?.Trim(),
            UserClaims = [.. (model.UserClaims ?? []).Where(uc => !string.IsNullOrWhiteSpace(uc))]
        };

        var result = await admin.CreateAsync(create, ct);
        if (!result.IsSuccess)
        {
            throw new ValidationException(string.Join("; ", result.Errors.Select(e => e.Message)));
        }
    }

    public async Task UpdateAsync(ApiScopeModel model, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(model);

        var existing = await admin.GetByNameAsync(model.Name, ct);
        if (!existing.Found || existing.Item is null)
        {
            throw new ArgumentException("Invalid Api Scope");
        }

        var update = existing.Item.ToUpdate();
        update.DisplayName = model.DisplayName?.Trim();
        update.UserClaims = [.. (model.UserClaims ?? []).Where(uc => !string.IsNullOrWhiteSpace(uc))];

        if (!DataVersion.TryCreate(model.DataVersion, out var expectedVersion))
        {
            throw new ValidationException("Missing or invalid concurrency token; please reload and try again.");
        }

        var id = await FindIdAsync(model.Name, ct) ?? throw new ArgumentException("Invalid Api Scope");

        var result = await admin.UpdateAsync(id, update, expectedVersion, ct);
        if (!result.IsSuccess)
        {
            throw new ValidationException(string.Join("; ", result.Errors.Select(e => e.Message)));
        }
    }

    public async Task DeleteAsync(string id, CancellationToken ct)
    {
        // Already gone (e.g. deleted concurrently) counts as success.
        if (await FindIdAsync(id, ct) is not { } scopeId)
        {
            return;
        }

        (await admin.DeleteAsync(scopeId, ct)).EnsureDeleted();
    }

    private async Task<ApiScopeId?> FindIdAsync(string name, CancellationToken ct)
    {
        var scopeFilter = new ApiScopeFilter { Name = name };
        var items = await StorageQueryPaging.ReadAllAsync(range =>
            admin.QueryAsync(QueryRequest.Create<ApiScopeFilter, ApiScopeSortField>(scopeFilter, range), ct));
        return items.FirstOrDefault(x => x.Name == name)?.Id;
    }
}
