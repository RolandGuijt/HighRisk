using Duende.IdentityServer.Admin;
using Duende.IdentityServer.Admin.IdentityResources;
using Duende.Storage.Querying;
using Test.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace Test.Pages.Admin.Components.IdentityScopes;

// Shows the count via the Duende storage admin query API. The view only reads Model.Count.
public class IdentityScopesViewComponent(IIdentityResourceAdmin admin) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var count = await StorageQueryPaging.CountAsync(range =>
            admin.QueryAsync(QueryRequest.Create<IdentityResourceFilter, IdentityResourceSortField>(range), CancellationToken.None));

        return View(new IdentityScopesViewModel
        {
            Count = count
        });
    }
}
