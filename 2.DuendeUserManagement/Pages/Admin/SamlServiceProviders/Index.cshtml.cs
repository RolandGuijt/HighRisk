using Duende.IdentityServer.Saml;
using Duende.IdentityServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.SamlServiceProviders;

/// <summary>
/// SAML Service Provider admin landing page. Surfaces the IdP metadata endpoint prominently
/// (with a copy-to-clipboard affordance) so an administrator can hand it to a relying party
/// without hunting through documentation, and lists the registered Service Providers with links
/// to New/Edit/Delete.
/// </summary>
/// <remarks>
/// Backed by the app's configured <see cref="ISamlServiceProviderStore"/>, projected into the
/// same <see cref="SamlServiceProviderSummaryModel"/> shape for the view.
/// </remarks>
[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
public class IndexModel(ISamlServiceProviderStore store, IServerUrls serverUrls) : PageModel
{
    /// <summary>
    /// The absolute URL of this IdP's SAML 2.0 metadata endpoint
    /// (<see cref="SamlConstants.Defaults.Saml2Path"/>, "/Saml2" by default), for display and
    /// copy-to-clipboard in the admin UI. Built from IdentityServer's <see cref="IServerUrls"/>,
    /// so it matches the discovery and metadata endpoints.
    /// </summary>
    public string MetadataUrl { get; private set; } = string.Empty;

    public IEnumerable<SamlServiceProviderSummaryModel> ServiceProviders { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        MetadataUrl = $"{serverUrls.BaseUrl.TrimEnd('/')}{SamlConstants.Defaults.Saml2Path}";
        ServiceProviders = await store.GetAllAsync(filter: null, cancellationToken);
    }
}
