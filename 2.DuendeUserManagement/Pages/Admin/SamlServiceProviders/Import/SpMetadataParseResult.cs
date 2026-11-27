using System.Security.Cryptography.X509Certificates;
using Duende.IdentityServer.Models;

namespace Test.Pages.Admin.SamlServiceProviders.Import;

/// <summary>
/// A candidate Assertion Consumer Service endpoint extracted from imported SP metadata.
/// Maps 1:1 onto <see cref="IndexedEndpoint" /> for prefilling a
/// <see cref="Duende.IdentityServer.Models.SamlServiceProvider" />.
/// </summary>
public sealed class AcsEndpointCandidate
{
    public required string Location { get; init; }

    /// <summary>
    /// The resolved binding, or <see langword="null" /> when the metadata specified a
    /// binding URN that is not one of the two supported by this IdentityServer
    /// (HTTP-POST / HTTP-Redirect). Unsupported-binding endpoints are still reported so
    /// the operator can see what was in the metadata, but they are excluded from
    /// <see cref="SpMetadataParseResult.AssertionConsumerServices" /> unless
    /// <see cref="Binding" /> is non-null.
    /// </summary>
    public SamlBinding? Binding { get; init; }

    /// <summary>
    /// The raw binding URN as it appeared in the metadata (for display only).
    /// </summary>
    public required string RawBindingUrn { get; init; }

    public int Index { get; init; }

    public bool IsDefault { get; init; }
}

/// <summary>
/// A candidate Single Logout Service endpoint extracted from imported SP metadata.
/// Maps 1:1 onto <see cref="SamlEndpointType" />.
/// </summary>
public sealed class SloEndpointCandidate
{
    public required string Location { get; init; }

    public SamlBinding? Binding { get; init; }

    public required string RawBindingUrn { get; init; }
}

/// <summary>
/// An untrusted X.509 certificate extracted from imported SP metadata.
/// </summary>
/// <remarks>
/// This certificate has been parsed but not validated against any certification
/// authority and must never be treated as trusted by virtue of having been parsed.
/// It becomes trusted, for the single SP being registered/edited, only after an
/// operator reviews the <see cref="Thumbprint" /> (and other displayed fields) and
/// explicitly confirms the save. No OS/machine trust store is consulted or modified.
/// </remarks>
public sealed class CertificateCandidate
{
    public required X509Certificate2 Certificate { get; init; }

    public required KeyUse Use { get; init; }

    /// <summary>
    /// The SHA-1 thumbprint (hex, uppercase, no separators) as produced by
    /// <see cref="X509Certificate2.Thumbprint" />, shown to the operator so they can
    /// manually corroborate the certificate out-of-band before trusting it for this SP.
    /// </summary>
    public required string Thumbprint { get; init; }

    public required string Subject { get; init; }

    public required DateTimeOffset NotBefore { get; init; }

    public required DateTimeOffset NotAfter { get; init; }
}

/// <summary>
/// The result of successfully parsing SAML SP metadata: a prefill model for the SP
/// admin New/Edit form. Every string value here originates from attacker-controlled
/// metadata and must be HTML-encoded (see <see cref="SpMetadataPreviewFormatter" />)
/// before being rendered in any preview UI.
/// </summary>
public sealed class SpMetadataParseResult
{
    /// <summary>
    /// The SP's entityID, taken from the selected <c>EntityDescriptor</c>'s
    /// <c>entityID</c> attribute. Maps onto
    /// <see cref="Duende.IdentityServer.Models.SamlServiceProvider.EntityId" />.
    /// </summary>
    public required string EntityId { get; init; }

    /// <summary>
    /// Assertion Consumer Service endpoints with a supported binding.
    /// Maps onto <see cref="Duende.IdentityServer.Models.SamlServiceProvider.AssertionConsumerServiceUrls" />.
    /// </summary>
    public required IReadOnlyList<AcsEndpointCandidate> AssertionConsumerServices { get; init; }

    /// <summary>
    /// Single Logout Service endpoints with a supported binding.
    /// Maps onto <see cref="Duende.IdentityServer.Models.SamlServiceProvider.SingleLogoutServiceUrls" />.
    /// </summary>
    public required IReadOnlyList<SloEndpointCandidate> SingleLogoutServices { get; init; }

    /// <summary>
    /// Certificates found in the SPSSODescriptor's <c>KeyDescriptor</c> elements.
    /// Untrusted until an operator confirms them for the specific SP being saved -
    /// see <see cref="CertificateCandidate" />.
    /// </summary>
    public required IReadOnlyList<CertificateCandidate> Certificates { get; init; }

    /// <summary>
    /// True when the SPSSODescriptor declared <c>AuthnRequestsSigned="true"</c>, a hint
    /// (not a decision) for whether <see cref="Duende.IdentityServer.Models.SamlServiceProvider.RequireSignedAuthnRequests" />
    /// should be prefilled true. The operator must still confirm this explicitly.
    /// </summary>
    public bool AuthnRequestsSigned { get; init; }

    /// <summary>Endpoints skipped during parsing (unsupported binding or unsafe location).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
