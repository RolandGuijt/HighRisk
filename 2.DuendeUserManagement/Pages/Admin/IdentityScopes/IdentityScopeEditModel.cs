using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Test.Pages.Admin.IdentityScopes;

public class IdentityScopeSummaryModel
{
    [Required]
    [DisplayName("Name")]
    public string Name { get; set; } = default!;
    [DisplayName("Display Name")]
    public string? DisplayName { get; set; }
}

public class IdentityScopeModel : IdentityScopeSummaryModel
{
    [DisplayName("User Claims")]
    public string[] UserClaims { get; set; } = [];

    public string[] ClaimsSuggestions { get; set; } = [];

    /// <summary>
    /// Optimistic-concurrency token, round-tripped as a hidden form field by
    /// <c>Html.ConcurrencyTokenField</c>. Populated only by data stores that use concurrency
    /// tokens (Duende.Storage); left null and not rendered by the EF Core store.
    /// </summary>
    public string? DataVersion { get; set; }
}
