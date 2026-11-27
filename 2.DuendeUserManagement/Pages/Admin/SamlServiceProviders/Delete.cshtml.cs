using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.SamlServiceProviders;

/// <summary>
/// Confirms and deletes a SAML Service Provider.
/// </summary>
[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
public class DeleteModel(ISamlServiceProviderStore store) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string Id { get; set; } = default!;

    public string? EntityId { get; set; }

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        Id = id;

        var model = await store.GetByIdAsync(id, cancellationToken);
        if (model == null)
        {
            return NotFound();
        }

        EntityId = model.EntityId;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        try
        {
            await store.DeleteAsync(Id, cancellationToken);
            return RedirectToPage("./Index");
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            EntityId = (await store.GetByIdAsync(Id, cancellationToken))?.EntityId;
            return Page();
        }
    }
}
