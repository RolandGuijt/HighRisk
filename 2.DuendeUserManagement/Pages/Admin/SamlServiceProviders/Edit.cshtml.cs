using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.SamlServiceProviders;

/// <summary>
/// Edits an existing SAML Service Provider: ACS/SLO endpoints, certificates, claim/authn-context
/// mappings, allowed scopes, NameID format, signing behavior/algorithms, and the IdP-initiated
/// toggle. Backed by the app's configured <see cref="ISamlServiceProviderStore"/>.
/// </summary>
[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
public class EditModel(ISamlServiceProviderStore store) : PageModel
{
    [BindProperty]
    public SamlServiceProviderEditModel InputModel { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        var model = await store.GetByIdAsync(id, cancellationToken);
        if (model == null)
        {
            return NotFound();
        }

        InputModel = model;
        return Page();
    }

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

    public async Task<IActionResult> OnPostSaveAsync(string id, CancellationToken cancellationToken)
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
            await store.UpdateAsync(id, InputModel, cancellationToken);
        }
        catch (ValidationException ex)
        {
            // The posted concurrency token is re-rendered as-is, so retrying fails until reload.
            ModelState.AddModelError(string.Empty, ex.Message);
            return Page();
        }

        return RedirectToPage("./Index");
    }
}
