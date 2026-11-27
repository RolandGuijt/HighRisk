using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Duende.IdentityServer.Models;

namespace Test.Pages.Admin.SamlServiceProviders;

/// <summary>
/// Summary projection of a SAML Service Provider for list views.
/// </summary>
public sealed class SamlServiceProviderSummaryModel
{
    /// <summary>
    /// The store-local identifier (the EF <c>SamlServiceProviders.Id</c> primary key, as a string).
    /// </summary>
    public required string Id { get; init; }

    public required string EntityId { get; init; }

    public string? DisplayName { get; init; }

    public bool Enabled { get; init; }

    public int CertificateCount { get; init; }

    public int AllowedScopeCount { get; init; }
}

/// <summary>
/// A single Assertion Consumer Service (ACS) endpoint row in the New/Edit forms.
/// </summary>
public class AcsEndpointInputModel : IValidatableObject
{
    [Required]
    [DisplayName("Location")]
    public string Location { get; set; } = string.Empty;

    [DisplayName("Binding")]
    public SamlBinding Binding { get; set; } = SamlBinding.HttpPost;

    [Range(0, int.MaxValue)]
    [DisplayName("Index")]
    public int Index { get; set; }

    [DisplayName("Is Default")]
    public bool IsDefault { get; set; }

    /// <inheritdoc />
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SafeUri.Http(Location) is null)
        {
            yield return new ValidationResult("ACS location must be an absolute http(s) URL.", [nameof(Location)]);
        }

        if (Binding != SamlBinding.HttpPost)
        {
            yield return new ValidationResult("ACS endpoints support only the HTTP-POST binding.", [nameof(Binding)]);
        }
    }
}

/// <summary>
/// A single Single Logout Service (SLO) endpoint row in the New/Edit forms.
/// </summary>
public class SloEndpointInputModel : IValidatableObject
{
    [Required]
    [DisplayName("Location")]
    public string Location { get; set; } = string.Empty;

    [DisplayName("Binding")]
    public SamlBinding Binding { get; set; } = SamlBinding.HttpRedirect;

    /// <inheritdoc />
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SafeUri.Http(Location) is null)
        {
            yield return new ValidationResult("SLO location must be an absolute http(s) URL.", [nameof(Location)]);
        }
    }
}

/// <summary>
/// A single certificate row in the New/Edit forms.
/// </summary>
public class CertificateInputModel
{
    /// <summary>
    /// Existing certificate identifier (empty/null for a newly-added certificate that has not
    /// been persisted yet).
    /// </summary>
    public string? Id { get; set; }

    [Required]
    [DisplayName("Certificate (base64 DER)")]
    public string Base64Data { get; set; } = string.Empty;

    [DisplayName("Key Use")]
    public KeyUse Use { get; set; } = KeyUse.Signing;

    /// <summary>
    /// Read-only SHA-1 thumbprint, computed for display purposes only when the certificate is
    /// loaded/parsed successfully. Never round-tripped back to the store.
    /// </summary>
    public string? Fingerprint { get; set; }

    /// <summary>
    /// Read-only certificate subject, computed for display purposes only.
    /// </summary>
    public string? Subject { get; set; }
}

/// <summary>
/// Edit model for a SAML Service Provider, shared by the New and Edit pages.
/// </summary>
public class SamlServiceProviderEditModel
{
    /// <summary>
    /// The store's local identifier, represented as a string. Unset on create.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Optimistic-concurrency token, round-tripped as a hidden form field by
    /// <c>Html.ConcurrencyTokenField</c>. Populated only by data stores that use concurrency
    /// tokens (Duende.Storage); left null and not rendered by the EF Core store.
    /// </summary>
    public string? DataVersion { get; set; }

    [Required]
    [DisplayName("Entity Id")]
    public string EntityId { get; set; } = string.Empty;

    [DisplayName("Display Name")]
    public string? DisplayName { get; set; }

    [DisplayName("Description")]
    public string? Description { get; set; }

    [DisplayName("Enabled")]
    public bool Enabled { get; set; } = true;

    [DisplayName("Clock Skew (seconds)")]
    public int? ClockSkewSeconds { get; set; }

    [DisplayName("Request Max Age (seconds)")]
    public int? RequestMaxAgeSeconds { get; set; }

    [DisplayName("Assertion Lifetime (seconds)")]
    public int? AssertionLifetimeSeconds { get; set; }

    [DisplayName("Assertion Consumer Service Endpoints")]
    public List<AcsEndpointInputModel> AcsEndpoints { get; set; } = [];

    [DisplayName("Single Logout Service Endpoints")]
    public List<SloEndpointInputModel> SloEndpoints { get; set; } = [];

    [DisplayName("Certificates")]
    public List<CertificateInputModel> Certificates { get; set; } = [];

    [DisplayName("Require Signed AuthnRequests")]
    public bool? RequireSignedAuthnRequests { get; set; }

    [DisplayName("Require Signed Logout Responses")]
    public bool? RequireSignedLogoutResponses { get; set; }

    [DisplayName("Allow IdP-Initiated SSO")]
    public bool AllowIdpInitiated { get; set; }

    [DisplayName("Allowed Scopes (comma or newline separated)")]
    public string AllowedScopesText { get; set; } = "openid\nprofile";

    [DisplayName("Requested Claim Types (comma or newline separated)")]
    public string RequestedClaimTypesText { get; set; } = string.Empty;

    [DisplayName("Claim Mappings (one 'claimType=samlAttribute' per line)")]
    public string ClaimMappingsText { get; set; } = string.Empty;

    [DisplayName("Authn Context Mappings (one 'acrOrAmr=authnContextClassRef' per line)")]
    public string AuthnContextMappingsText { get; set; } = string.Empty;

    [DisplayName("Default NameId Format")]
    public string? DefaultNameIdFormat { get; set; } = "urn:oasis:names:tc:SAML:1.1:nameid-format:unspecified";

    [DisplayName("Email NameId Claim Type Override")]
    public string? EmailNameIdClaimType { get; set; }

    [DisplayName("Signing Behavior")]
    public SamlSigningBehavior? SigningBehavior { get; set; }

    [DisplayName("Allowed Signature Algorithms (comma or newline separated)")]
    public string AllowedSignatureAlgorithmsText { get; set; } = string.Empty;

    /// <summary>
    /// Splits a comma/newline-separated text block into a de-duplicated list of trimmed values.
    /// </summary>
    public static List<string> ParseList(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : [.. text.Split(['\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()];

    /// <summary>
    /// Joins a list of values into a newline-separated text block for display in a textarea.
    /// </summary>
    public static string JoinList(IEnumerable<string>? values) => values is null ? string.Empty : string.Join(Environment.NewLine, values);

    /// <summary>
    /// Parses a textarea of "key=value" lines into a dictionary.
    /// </summary>
    public static Dictionary<string, string> ParseMap(string? text)
    {
        var result = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return result;
        }

        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('=', 2);
            if (parts.Length != 2)
            {
                continue;
            }

            var key = parts[0].Trim();
            var value = parts[1].Trim();
            if (key.Length > 0)
            {
                result[key] = value;
            }
        }

        return result;
    }

    /// <summary>
    /// Joins a dictionary into a "key=value" per-line textarea block for display.
    /// </summary>
    public static string JoinMap(IEnumerable<KeyValuePair<string, string>>? values) =>
        values is null ? string.Empty : string.Join(Environment.NewLine, values.Select(kv => $"{kv.Key}={kv.Value}"));
}
