using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.IdentityScopes;

[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
public class DeleteModel(IIdentityScopeStore repository) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string Id { get; set; } = default!;

    public void OnGet(string id) => Id = id;

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        try
        {
            await repository.DeleteAsync(Id, ct);
            return RedirectToPage("/Admin/IdentityScopes/Index");
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return Page();
        }
    }
}
