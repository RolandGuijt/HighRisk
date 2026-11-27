using Duende.IdentityServer.Services;
using Duende.IdentityServer.Stores;
using Microsoft.AspNetCore.Mvc;

namespace Test.Pages.Admin.Components.ServerSideSessions;

public class ServerSideSessionsViewComponent(ISessionManagementService sessions) : ViewComponent
{
    private const int PageSize = 1000;
    private const int MaxPages = 10;

    public async Task<IViewComponentResult> InvokeAsync() =>
        View(await CountAsync(sessions, HttpContext.RequestAborted));

    // Stores may not report TotalCount (Duende.Storage pages by token), so count by paging.
    public static async Task<ServerSideSessionsViewModel> CountAsync(ISessionManagementService sessions, CancellationToken ct)
    {
        var query = new SessionQuery { CountRequested = PageSize };
        var result = await sessions.QuerySessionsAsync(query, ct);
        if (result.TotalCount is { } total)
        {
            return new ServerSideSessionsViewModel { Count = total };
        }

        var count = result.Results.Count;
        for (var page = 1; result.HasNextResults && page < MaxPages; page++)
        {
            query.ResultsToken = result.ResultsToken;
            result = await sessions.QuerySessionsAsync(query, ct);
            count += result.Results.Count;
        }

        return new ServerSideSessionsViewModel { Count = count, IsApproximate = result.HasNextResults };
    }
}

public class ServerSideSessionsViewModel
{
    public int Count { get; init; }

    /// <summary>True when counting stopped at the cap and more sessions exist.</summary>
    public bool IsApproximate { get; init; }
}
