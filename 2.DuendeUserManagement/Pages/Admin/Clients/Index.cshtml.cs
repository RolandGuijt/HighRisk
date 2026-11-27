using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.Clients;

[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
public class IndexModel(IClientStore repository) : PageModel
{
    public IEnumerable<ClientSummaryModel> Clients { get; private set; } = default!;
    public string? Filter { get; set; }

    public async Task OnGetAsync(string? filter, CancellationToken ct)
    {
        Filter = filter;
        Clients = await repository.GetAllAsync(filter, ct);
    }
}
