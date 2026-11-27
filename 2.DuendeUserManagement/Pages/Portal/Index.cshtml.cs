using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Portal;

public class Index(IPortalClientStore repository) : PageModel
{
    public IEnumerable<ThirdPartyInitiatedLoginLink> Clients { get; private set; } = default!;

    public async Task OnGetAsync(CancellationToken ct) => Clients = ThirdPartyInitiatedLoginLink.Sanitize(await repository.GetClientsWithLoginUrisAsync(null, ct));
}
