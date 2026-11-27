using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Client;

[Authorize(Policy = "MaxAgeOneMinute")]
public class MaxAgeModel(ILogger<MaxAgeModel> logger) : PageModel
{
    public ILogger<MaxAgeModel> Logger { get; } = logger;

    public void OnGet()
    {
    }
}
