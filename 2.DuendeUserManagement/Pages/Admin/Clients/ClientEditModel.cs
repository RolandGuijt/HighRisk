using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Test.Pages.Admin.Clients;

public class ClientSummaryModel
{
    [Required]
    [DisplayName("Client Id")]
    public string ClientId { get; set; } = default!;

    [DisplayName("Display Name")]
    public string? Name { get; set; }

    [Required]
    [DisplayName("Flow")]
    public Flow Flow { get; set; }
}

public class CreateClientModel : ClientSummaryModel
{
    [DisplayName("Client Secret")]
    public string? Secret { get; set; }

    [DisplayName("Require Consent")]
    public bool RequireConsent { get; set; } = false;

    [DisplayName("Allow Remember Consent")]
    public bool AllowRememberConsent { get; set; } = false;

    [DisplayName("Application Base URL")]
    public string? BaseUrl { get; set; } = string.Empty;
}

public class EditClientModel : CreateClientModel, IValidatableObject
{
    [Required]
    [DisplayName("Allowed Scopes")]
    public List<string> AllowedScopes { get; set; } = [];

    [DisplayName("Initiate Login URI")]
    public string? InitiateLoginUri { get; set; }

    [DisplayName("Logo URI")]
    public string? LogoUri { get; set; }

    [DisplayName("Redirect URIs")]
    public string? RedirectUrisText { get; set; }

    [DisplayName("Post Logout Redirect URIs")]
    public string? PostLogoutRedirectUrisText { get; set; }

    [DisplayName("Front Channel Logout URI")]
    public string? FrontChannelLogoutUri { get; set; }

    [DisplayName("Back Channel Logout URI")]
    public string? BackChannelLogoutUri { get; set; }

    [DisplayName("Access Token Lifetime in Seconds")]
    public int AccessTokenLifetime { get; set; } = 3600;

    /// <summary>
    /// Optimistic-concurrency token, round-tripped as a hidden form field by
    /// <c>Html.ConcurrencyTokenField</c>. Populated only by data stores that use concurrency
    /// tokens (Duende.Storage); left null and not rendered by the EF Core store.
    /// </summary>
    public string? DataVersion { get; set; }

    /// <summary>Splits a comma/newline-separated text block into distinct, trimmed values.</summary>
    public static List<string> ParseList(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : [.. text.Split(['\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()];

    /// <summary>Joins values into a newline-separated block for a textarea.</summary>
    public static string JoinList(IEnumerable<string>? values) =>
        values is null ? string.Empty : string.Join(Environment.NewLine, values);

    private static readonly string[] redirectNames = [nameof(RedirectUrisText)];
    private static readonly string[] postLogoutNames = [nameof(PostLogoutRedirectUrisText)];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var errors = new List<ValidationResult>();

        AddNonHttpUri(errors, InitiateLoginUri, "Initiate Login URI", nameof(InitiateLoginUri));
        AddNonHttpUri(errors, LogoUri, "Logo URI", nameof(LogoUri));
        AddNonHttpUri(errors, FrontChannelLogoutUri, "Front Channel Logout URI", nameof(FrontChannelLogoutUri));
        AddNonHttpUri(errors, BackChannelLogoutUri, "Back Channel Logout URI", nameof(BackChannelLogoutUri));
        AddBlockedSchemes(errors, ParseList(RedirectUrisText), "Redirect URI", redirectNames);
        AddBlockedSchemes(errors, ParseList(PostLogoutRedirectUrisText), "Post Logout Redirect URI", postLogoutNames);

        if (Flow == Flow.CodeFlowWithPkce)
        {
            var redirects = ParseList(RedirectUrisText);
            if (redirects.Count == 0)
            {
                errors.Add(new ValidationResult("At least one Redirect URI is required.", redirectNames));
            }

            AddInvalidUris(errors, redirects, "Redirect URI", redirectNames);
            AddInvalidUris(errors, ParseList(PostLogoutRedirectUrisText), "Post Logout Redirect URI", postLogoutNames);
        }

        return errors;
    }

    private static void AddNonHttpUri(List<ValidationResult> errors, string? value, string label, string member)
    {
        if (!string.IsNullOrWhiteSpace(value) && SafeUri.Http(value.Trim()) is null)
        {
            errors.Add(new ValidationResult($"{label} must be an absolute http or https URI.", [member]));
        }
    }

    private static void AddBlockedSchemes(List<ValidationResult> errors, List<string> values, string label, string[] members)
    {
        foreach (var value in values.Where(SafeUri.IsBlockedScheme))
        {
            errors.Add(new ValidationResult($"{label} '{value}' uses a disallowed scheme.", members));
        }
    }

    private static void AddInvalidUris(List<ValidationResult> errors, List<string> values, string label, string[] members)
    {
        foreach (var value in values.Where(v => !(Uri.TryCreate(v, UriKind.Absolute, out var uri) && uri.Scheme != Uri.UriSchemeFile)))
        {
            errors.Add(new ValidationResult($"{label} '{value}' is not an absolute URI.", members));
        }
    }

    public string? ClientConfigurationSample { get; set; }
}

public enum Flow
{
    ClientCredentials,
    CodeFlowWithPkce
}
