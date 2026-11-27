using Duende.IdentityServer.Admin;
using Duende.IdentityServer.Admin.Clients;
using Duende.Storage.Querying;
using Test.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace Test.Pages.Admin.Components.Clients;

// Shows the count via the Duende storage admin query API. The view only reads Model.Count.
public class ClientsViewComponent(IClientAdmin admin) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var count = await StorageQueryPaging.CountAsync(range =>
            admin.QueryAsync(QueryRequest.Create<ClientFilter, ClientSortField>(range), CancellationToken.None));

        return View(new ClientsViewModel
        {
            Count = count
        });
    }
}
