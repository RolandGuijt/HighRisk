using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Client;

[Authorize("MfaRequired")]
public class MfaRequiredModel(ILogger<MfaRequiredModel> logger) : PageModel
{
    public ILogger<MfaRequiredModel> Logger { get; } = logger;

    public void OnGet()
    {
    }
}
