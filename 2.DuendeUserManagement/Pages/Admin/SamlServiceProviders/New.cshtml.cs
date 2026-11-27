using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.SamlServiceProviders;

/// <summary>
/// Creates a new SAML Service Provider. Backed by the app's configured <see cref="ISamlServiceProviderStore"/>.
/// </summary>
[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
public class NewModel(ISamlServiceProviderStore store) : PageModel
{
    [BindProperty]
    public SamlServiceProviderEditModel InputModel { get; set; } = new();

    public void OnGet() => InputModel = new SamlServiceProviderEditModel
    {
        AcsEndpoints = [new AcsEndpointInputModel { IsDefault = true }]
    };

    public IActionResult OnPostAddAcsEndpoint()
    {
        InputModel.AcsEndpoints.Add(new AcsEndpointInputModel { Index = InputModel.AcsEndpoints.Count });
        ModelState.Clear();
        return Page();
    }

    public IActionResult OnPostRemoveAcsEndpoint(int index)
    {
        if (index >= 0 && index < InputModel.AcsEndpoints.Count)
        {
            InputModel.AcsEndpoints.RemoveAt(index);
        }

        ModelState.Clear();
        return Page();
    }

    public IActionResult OnPostAddSloEndpoint()
    {
        InputModel.SloEndpoints.Add(new SloEndpointInputModel());
        ModelState.Clear();
        return Page();
    }

    public IActionResult OnPostRemoveSloEndpoint(int index)
    {
        if (index >= 0 && index < InputModel.SloEndpoints.Count)
        {
            InputModel.SloEndpoints.RemoveAt(index);
        }

        ModelState.Clear();
        return Page();
    }

    public IActionResult OnPostAddCertificate()
    {
        InputModel.Certificates.Add(new CertificateInputModel());
        ModelState.Clear();
        return Page();
    }

    public IActionResult OnPostRemoveCertificate(int index)
    {
        if (index >= 0 && index < InputModel.Certificates.Count)
        {
            InputModel.Certificates.RemoveAt(index);
        }

        ModelState.Clear();
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        if (InputModel.AcsEndpoints.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "At least one Assertion Consumer Service endpoint is required.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            _ = await store.CreateAsync(InputModel, cancellationToken);
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return Page();
        }

        return RedirectToPage("./Index");
    }
}
