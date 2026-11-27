using Duende.IdentityServer.Admin;
using Duende.IdentityServer.Admin.ApiScopes;
using Duende.Storage.Querying;
using Test.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace Test.Pages.Admin.Components.ApiScopes;

// Shows the count via the Duende storage admin query API. The view only reads Model.Count.
public class ApiScopesViewComponent(IApiScopeAdmin admin) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var count = await StorageQueryPaging.CountAsync(range =>
            admin.QueryAsync(QueryRequest.Create<ApiScopeFilter, ApiScopeSortField>(range), CancellationToken.None));

        return View(new ApiScopesViewModel
        {
            Count = count
        });
    }
}
