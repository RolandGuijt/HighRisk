using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClientStepUp.Web.Pages;

[Authorize]
public class SecureModel(ILogger<SecureModel> logger) : PageModel
{
    public ILogger<SecureModel> Logger { get; } = logger;

    public void OnGet()
    {

    }
}

