using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Client;

[Authorize("RecentMfa")]
public class BothModel(ILogger<BothModel> logger) : PageModel
{
    public ILogger<BothModel> Logger { get; } = logger;

    public void OnGet()
    {

    }
}
