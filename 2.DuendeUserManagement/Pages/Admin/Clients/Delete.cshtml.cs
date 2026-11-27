using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.Clients;

[Authorize(Config.Policies.Admin)]
public class DeleteModel(IClientStore clientRepository) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string ClientId { get; set; } = default!;

    [BindProperty]
    public string? Button { get; set; }

    public void OnGet(string clientId) => ClientId = clientId;

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        try
        {
            await clientRepository.DeleteAsync(ClientId, ct);
            return RedirectToPage("/Admin/Clients/Index");
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return Page();
        }
    }
}
