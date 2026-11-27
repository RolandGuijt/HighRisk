using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Admin.SamlServiceProviders.Import;

/// <summary>
/// Imports SAML 2.0 SP metadata (pasted XML or an uploaded file), shows a server-side,
/// XSS-safe preview of what was parsed (entity id, ACS/SLO endpoints, certificates with
/// fingerprints), lets the operator disambiguate multi-entity documents, and - only after
/// explicit confirmation - hands off a prefilled <see cref="SamlServiceProviderEditModel"/>
/// to the existing New SP create flow.
/// </summary>
/// <remarks>
/// <para>
/// This page never persists a <c>SamlServiceProvider</c> itself. Parsing is delegated
/// entirely to <see cref="SecureSpMetadataParser"/> (hardened against XXE/DTD/oversized
/// input). Once the operator clicks "Confirm import", the prefilled form posts to the
/// normal New SP create handler, so persistence goes through the same, already-reviewed
/// create path unchanged.
/// </para>
/// <para>
/// Certificates parsed from metadata are untrusted until the operator reviews the displayed
/// fingerprint/subject and submits that final form; they then become part of the single SP
/// being created and are never added to, or consulted from, any OS/machine trust store.
/// </para>
/// </remarks>
[SecurityHeaders]
[Authorize(Config.Policies.Admin)]
[RequestSizeLimit(MaxUploadBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
public class IndexModel : PageModel
{
    /// <summary>
    /// Hard request-body ceiling enforced by <see cref="RequestSizeLimitAttribute"/> and
    /// <see cref="RequestFormLimitsAttribute"/> before this handler runs at all. Four times the
    /// parser's own document-size bound: the preview/confirm steps post the document back as a
    /// URL-encoded hidden field, where each byte can expand to three (<c>%XX</c>), plus headroom
    /// for the other form fields. The parser still rejects documents over its own bound.
    /// </summary>
    private const int MaxUploadBytes = SecureSpMetadataParser.DefaultMaxDocumentBytes * 4;

    /// <summary>
    /// The stage of the import wizard currently being rendered.
    /// </summary>
    public enum ImportStage
    {
        /// <summary>Awaiting pasted XML or an uploaded file.</summary>
        Input,

        /// <summary>The metadata described multiple SP entities; awaiting an explicit selection.</summary>
        Disambiguate,

        /// <summary>Parsed successfully; showing a read-only preview awaiting operator confirmation.</summary>
        Preview,

        /// <summary>Operator confirmed; showing the prefilled form that posts to the New SP create handler.</summary>
        Confirmed
    }

    [BindProperty]
    public string? PastedXml { get; set; }

    [BindProperty]
    public IFormFile? UploadedFile { get; set; }

    /// <summary>
    /// The metadata document being worked on, round-tripped through a hidden form field
    /// across the disambiguation/preview/confirm postbacks so the operator never needs to
    /// re-paste or re-upload it.
    /// </summary>
    [BindProperty]
    public string? PendingXml { get; set; }

    /// <summary>
    /// The entityID the operator picked when the metadata was ambiguous (or, once resolved,
    /// the entityID of the single entity being imported).
    /// </summary>
    [BindProperty]
    public string? SelectedEntityId { get; set; }

    public ImportStage Stage { get; private set; } = ImportStage.Input;

    /// <summary>
    /// A safe, operator-facing error message. Never echoes raw parser/framework exception
    /// text or attacker-controlled content verbatim - see <see cref="SpMetadataParseException"/>.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    /// Candidate entityIDs to choose from when the metadata describes multiple SP entities.
    /// </summary>
    public IReadOnlyList<string> CandidateEntityIds { get; private set; } = [];

    public SpMetadataParseResult? ParseResult { get; private set; }

    /// <summary>
    /// An XSS-safe, human-readable rendering of <see cref="ParseResult"/> for the preview
    /// stage. HTML-encoded by <see cref="SpMetadataPreviewFormatter"/>; the Razor view also
    /// relies on its own auto-encoding for every interpolated value, so this is
    /// defense-in-depth, not the only control.
    /// </summary>
    public string? PreviewText { get; private set; }

    /// <summary>
    /// Populated once the operator confirms the import; the New SP form is rendered
    /// prefilled from this model.
    /// </summary>
    public SamlServiceProviderEditModel? PrefillModel { get; private set; }

    /// <summary>
    /// Reads the pasted text or uploaded file (enforcing the byte-size bound before ever
    /// calling the parser), then parses it. On success shows the read-only preview; on an
    /// ambiguous multi-entity document, shows the candidate list instead; on any other
    /// rejection, shows a safe error message and returns to the input stage.
    /// </summary>
    public async Task<IActionResult> OnPostParseAsync(CancellationToken cancellationToken)
    {
        string xml;
        try
        {
            xml = await ReadMetadataAsync(cancellationToken);
        }
        catch (SpMetadataParseException ex)
        {
            ErrorMessage = ex.Message;
            Stage = ImportStage.Input;
            return Page();
        }

        _ = TryParse(xml, selectedEntityId: null);
        return Page();
    }

    /// <summary>
    /// Re-parses the pending document with the operator's explicit entityID selection. Never
    /// auto-picks a candidate.
    /// </summary>
    public IActionResult OnPostSelectEntity()
    {
        if (string.IsNullOrWhiteSpace(PendingXml))
        {
            ErrorMessage = "The pending metadata document was lost; please paste or upload it again.";
            Stage = ImportStage.Input;
            return Page();
        }

        if (string.IsNullOrWhiteSpace(SelectedEntityId))
        {
            ErrorMessage = "Choose one of the listed Service Provider entities to continue.";
            _ = TryParse(PendingXml, selectedEntityId: null);
            return Page();
        }

        _ = TryParse(PendingXml, SelectedEntityId);
        return Page();
    }

    /// <summary>
    /// Operator confirmation gate: re-parses the pending document one more time (never
    /// trusting any client-echoed preview data) and, only on success, builds the prefilled
    /// <see cref="SamlServiceProviderEditModel"/> and moves to the <see cref="ImportStage.Confirmed"/>
    /// stage, where the operator still reviews the values before the final "Create" submit
    /// persists anything.
    /// </summary>
    public IActionResult OnPostConfirm()
    {
        if (string.IsNullOrWhiteSpace(PendingXml))
        {
            ErrorMessage = "The pending metadata document was lost; please paste or upload it again.";
            Stage = ImportStage.Input;
            return Page();
        }

        if (!TryParse(PendingXml, SelectedEntityId))
        {
            return Page();
        }

        PrefillModel = BuildPrefillModel(ParseResult!);
        Stage = ImportStage.Confirmed;
        return Page();
    }

    private bool TryParse(string xml, string? selectedEntityId)
    {
        PendingXml = xml;
        try
        {
            ParseResult = SecureSpMetadataParser.Parse(xml, selectedEntityId);
            SelectedEntityId = ParseResult.EntityId;
            PreviewText = SpMetadataPreviewFormatter.BuildPlainTextPreview(ParseResult);
            Stage = ImportStage.Preview;
            return true;
        }
        catch (AmbiguousSpMetadataException ex)
        {
            CandidateEntityIds = ex.CandidateEntityIds;
            Stage = ImportStage.Disambiguate;
            return false;
        }
        catch (SpMetadataParseException ex)
        {
            ErrorMessage = ex.Message;
            Stage = ImportStage.Input;
            return false;
        }
    }

    private async Task<string> ReadMetadataAsync(CancellationToken cancellationToken)
    {
        if (UploadedFile is { Length: > 0 } file)
        {
            if (file.Length > SecureSpMetadataParser.DefaultMaxDocumentBytes)
            {
                throw new SpMetadataParseException(
                    $"Uploaded file exceeds the maximum allowed size of {SecureSpMetadataParser.DefaultMaxDocumentBytes} bytes " +
                    $"(actual: {file.Length} bytes). Import rejected.");
            }

            await using var stream = file.OpenReadStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(PastedXml))
        {
            var byteCount = Encoding.UTF8.GetByteCount(PastedXml);
            if (byteCount > SecureSpMetadataParser.DefaultMaxDocumentBytes)
            {
                throw new SpMetadataParseException(
                    $"Pasted metadata exceeds the maximum allowed size of {SecureSpMetadataParser.DefaultMaxDocumentBytes} bytes " +
                    $"(actual: {byteCount} bytes). Import rejected.");
            }

            return PastedXml;
        }

        throw new SpMetadataParseException("Paste SAML metadata XML or choose a file to upload.");
    }

    /// <summary>
    /// Maps a successful parse result onto the store-agnostic <see cref="SamlServiceProviderEditModel"/>
    /// used by the New/Edit forms. Endpoints with a binding this IdentityServer does not
    /// support are intentionally omitted (the operator can add the corresponding endpoint by
    /// hand); if that leaves zero ACS endpoints, one empty default row is added so the New
    /// form's "at least one ACS endpoint" validation still has something to show. Certificates
    /// are re-exported to DER/base64 so they round-trip through the same field the New form's
    /// certificate textarea uses; nothing here is trusted for any SP other than the one about
    /// to be created, and no OS/machine trust store is touched.
    /// </summary>
    internal static SamlServiceProviderEditModel BuildPrefillModel(SpMetadataParseResult result)
    {
        var acsEndpoints = result.AssertionConsumerServices
            .Where(a => a.Binding is not null)
            .Select(a => new AcsEndpointInputModel
            {
                Location = a.Location,
                Binding = a.Binding!.Value,
                Index = a.Index,
                IsDefault = a.IsDefault
            })
            .ToList();

        if (acsEndpoints.Count == 0)
        {
            acsEndpoints.Add(new AcsEndpointInputModel { IsDefault = true });
        }

        var sloEndpoints = result.SingleLogoutServices
            .Where(s => s.Binding is not null)
            .Select(s => new SloEndpointInputModel
            {
                Location = s.Location,
                Binding = s.Binding!.Value
            })
            .ToList();

        var certificates = result.Certificates
            .Select(c => new CertificateInputModel
            {
                Base64Data = Convert.ToBase64String(c.Certificate.Export(X509ContentType.Cert)),
                Use = c.Use,
                Fingerprint = c.Thumbprint,
                Subject = c.Subject
            })
            .ToList();

        return new SamlServiceProviderEditModel
        {
            EntityId = result.EntityId,
            AcsEndpoints = acsEndpoints,
            SloEndpoints = sloEndpoints,
            Certificates = certificates,
            RequireSignedAuthnRequests = result.AuthnRequestsSigned ? true : null
        };
    }
}
