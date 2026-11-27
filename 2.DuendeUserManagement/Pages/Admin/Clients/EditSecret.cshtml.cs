using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.Clients;

[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
public class EditSecretModel(
    IClientStore clientRepository
    ) : PageModel
{

    [BindProperty(SupportsGet = true)]
    public InputModel Input { get; set; } = default!;

    [BindProperty]
    public string Button { get; set; } = string.Empty;

    [TempData]
    public bool Updated { get; set; } = false;

    [TempData]
    public bool Cleared { get; set; } = false;

    public void OnGet(string clientId) => Input = new InputModel
    {
        ClientId = clientId,
        Secret = string.Empty
    };

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (Button == "clear")
        {
            try
            {
                await clientRepository.ClearClientSecretAsync(Input.ClientId, ct);
                Cleared = true;
            }
            catch (ValidationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return Page();
            }
        }

        if (Button == "save")
        {
            if (string.IsNullOrEmpty(Input.Secret))
            {
                ModelState.AddModelError(string.Empty, "Secret cannot be empty.");
                return Page();
            }

            try
            {
                await clientRepository.SetClientSecretAsync(Input.ClientId, Input.Secret, Input.Description, ct);
                Updated = true;
            }
            catch (ValidationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return Page();
            }
        }

        Input = new InputModel
        {
            ClientId = Input.ClientId
        };

        return Page();
    }
}

public class InputModel
{
    public string ClientId { get; set; } = string.Empty;
    public string? Secret { get; set; } = string.Empty;
    public string? Description { get; set; } = null;
}
