using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Home;

[AllowAnonymous]
public class Index : PageModel
{
}
