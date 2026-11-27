using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.IdentityScopes;

[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
public class EditModel(IIdentityScopeStore repository) : PageModel
{
    [BindProperty]
    public IdentityScopeModel InputModel { get; set; } = default!;

    [BindProperty]
    public string Button { get; set; } = default!;

    [TempData]
    public bool Updated { get; set; } = false;

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken ct)
    {
        var model = await repository.GetByIdAsync(id, ct);

        if (model == null)
        {
            return RedirectToPage("/Admin/IdentityScopes/Index");
        }
        else
        {
            InputModel = model;
            return Page();
        }
    }

    public async Task<IActionResult> OnPostAsync(string id, CancellationToken ct)
    {
        if (Button == "delete")
        {
            try
            {
                await repository.DeleteAsync(id, ct);
                return RedirectToPage("/Admin/IdentityScopes/Index");
            }
            catch (ValidationException ex)
            {
                // Re-display the form with the error below instead of a 500.
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }

        if (ModelState.IsValid)
        {
            try
            {
                await repository.UpdateAsync(InputModel, ct);
                Updated = true;

                return RedirectToPage("/Admin/IdentityScopes/Edit", new { id });
            }
            catch (ValidationException ex)
            {
                // Surface save-time validation errors (including any optimistic-concurrency
                // conflict) by re-displaying the form instead of a hard 500.
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }

        return Page();
    }
}
