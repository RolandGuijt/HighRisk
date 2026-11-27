using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Duende.IdentityServer.Models;

namespace Test.Pages.Admin.SamlServiceProviders.Import;

/// <summary>
/// Hardened parser that turns SAML 2.0 SP metadata (an
/// <c>EntityDescriptor</c>/<c>EntitiesDescriptor</c> document describing a relying
/// party's <c>SPSSODescriptor</c>) into a <see cref="SpMetadataParseResult" /> prefill
/// model for the SP admin New/Edit form.
/// </summary>
/// <remarks>
/// <para>
/// Hardened parsing: DTD prohibited, no external entity resolver, no entity expansion,
/// bounded document size.
/// </para>
/// <para>
/// Security posture: this parser only produces <em>untrusted</em> data. Certificates are
/// exposed with their fingerprint for manual operator confirmation
/// (<see cref="CertificateCandidate.Thumbprint" />) and only become trusted for the
/// specific SP an operator explicitly registers/edits; nothing here writes to any OS or
/// machine trust store. All string output must be treated as attacker-controlled until
/// escaped, see <see cref="SpMetadataPreviewFormatter" />.
/// </para>
/// </remarks>
public static class SecureSpMetadataParser
{
    /// <summary>
    /// Default maximum allowed size for an imported metadata document (1 MB).
    /// </summary>
    public const int DefaultMaxDocumentBytes = 1_048_576;

    /// <summary>Maximum nesting depth of <c>EntitiesDescriptor</c> groups.</summary>
    public const int MaxGroupNestingDepth = 8;

    /// <summary>Maximum number of <c>EntityDescriptor</c> elements considered.</summary>
    public const int MaxEntityDescriptors = 1000;

    /// <summary>Maximum number of certificates imported from one SP descriptor.</summary>
    public const int MaxCertificates = 20;

    private static readonly XNamespace Md = "urn:oasis:names:tc:SAML:2.0:metadata";
    private static readonly XNamespace Ds = "http://www.w3.org/2000/09/xmldsig#";

    private const string HttpRedirectBindingUrn = "urn:oasis:names:tc:SAML:2.0:bindings:HTTP-Redirect";
    private const string HttpPostBindingUrn = "urn:oasis:names:tc:SAML:2.0:bindings:HTTP-POST";

    /// <summary>
    /// Parses SAML SP metadata into a prefill model.
    /// </summary>
    /// <param name="xml">The raw metadata document (pasted text or an uploaded file's contents).</param>
    /// <param name="selectedEntityId">
    /// When the metadata describes more than one SP entity, the entityID of the one to
    /// import. Pass <see langword="null" /> on the first attempt; if the document is
    /// ambiguous, an <see cref="AmbiguousSpMetadataException" /> is thrown listing every
    /// candidate entityID so the caller can re-invoke with an explicit selection.
    /// </param>
    /// <param name="maxDocumentBytes">
    /// Maximum allowed document size in UTF-8 bytes. Defaults to <see cref="DefaultMaxDocumentBytes" />.
    /// </param>
    /// <exception cref="SpMetadataParseException">
    /// Thrown for oversized, malformed, non-SAML, or otherwise unsafe/invalid input.
    /// </exception>
    /// <exception cref="AmbiguousSpMetadataException">
    /// Thrown when multiple SP entities are present and <paramref name="selectedEntityId" /> is <see langword="null" />.
    /// </exception>
    public static SpMetadataParseResult Parse(string xml, string? selectedEntityId = null, int maxDocumentBytes = DefaultMaxDocumentBytes)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            throw new SpMetadataParseException("Metadata content is empty.");
        }

        // Enforce a byte bound before ever handing the content to the XML reader, since
        // multi-byte content can be small in .NET char count but large in bytes.
        var byteCount = Encoding.UTF8.GetByteCount(xml);
        if (byteCount > maxDocumentBytes)
        {
            throw new SpMetadataParseException(
                $"Metadata document exceeds the maximum allowed size of {maxDocumentBytes} bytes " +
                $"(actual: {byteCount} bytes). Import rejected.");
        }

        if (xml.Length > maxDocumentBytes)
        {
            throw new SpMetadataParseException(
                $"Metadata document exceeds the maximum allowed size of {maxDocumentBytes} characters. Import rejected.");
        }

        XDocument document;
        try
        {
            using var stringReader = new StringReader(xml);
            using var xmlReader = XmlReader.Create(stringReader, CreateSecureSettings(maxDocumentBytes));
            document = XDocument.Load(xmlReader, LoadOptions.None);
        }
        catch (XmlException ex)
        {
            // Do not leak the underlying framework message verbatim - it can include
            // fragments of attacker-controlled input and internal parser detail.
            throw new SpMetadataParseException(
                "The metadata document could not be parsed. It may be malformed, contain a " +
                "prohibited construct (DOCTYPE/DTD, external entity), or exceed size limits.",
                ex);
        }

        var root = document.Root
            ?? throw new SpMetadataParseException("The metadata document has no root element.");

        if (root.Name.Namespace != Md || (root.Name.LocalName != "EntityDescriptor" && root.Name.LocalName != "EntitiesDescriptor"))
        {
            throw new SpMetadataParseException(
                "The document is not valid SAML 2.0 metadata: expected an <EntityDescriptor> or " +
                "<EntitiesDescriptor> element in the 'urn:oasis:names:tc:SAML:2.0:metadata' namespace.");
        }

        var entityDescriptors = new List<XElement>();
        if (root.Name.LocalName == "EntityDescriptor")
        {
            entityDescriptors.Add(root);
        }
        else
        {
            CollectEntityDescriptors(root, 1, entityDescriptors);
        }

        var spEntityDescriptors = entityDescriptors
            .Where(e => e.Element(Md + "SPSSODescriptor") is not null)
            .ToList();

        if (spEntityDescriptors.Count == 0)
        {
            throw new SpMetadataParseException(
                "No <SPSSODescriptor> was found in the metadata document. This parser only imports " +
                "Service Provider metadata.");
        }

        var candidateEntityIds = spEntityDescriptors
            .Select(GetRequiredEntityId)
            .ToList();

        XElement selectedEntityDescriptor;
        if (spEntityDescriptors.Count == 1)
        {
            selectedEntityDescriptor = spEntityDescriptors[0];
        }
        else if (selectedEntityId is null)
        {
            throw new AmbiguousSpMetadataException(candidateEntityIds);
        }
        else
        {
            selectedEntityDescriptor = spEntityDescriptors
                .FirstOrDefault(e => string.Equals(GetRequiredEntityId(e), selectedEntityId, StringComparison.Ordinal))
                ?? throw new SpMetadataParseException(
                    $"No Service Provider entity with entityID '{selectedEntityId}' was found in the metadata document.");
        }

        var entityId = GetRequiredEntityId(selectedEntityDescriptor);
        var spSsoDescriptor = selectedEntityDescriptor.Element(Md + "SPSSODescriptor")!;

        var authnRequestsSigned = ParseBoolean(spSsoDescriptor, "AuthnRequestsSigned");

        var warnings = new List<string>();

        // IdentityServer only accepts HTTP-POST ACS endpoints with absolute http(s) locations.
        var acsEndpoints = new List<AcsEndpointCandidate>();
        foreach (var candidate in spSsoDescriptor.Elements(Md + "AssertionConsumerService").Select(ParseAcsEndpoint))
        {
            if (candidate.Binding != SamlBinding.HttpPost)
            {
                warnings.Add($"Skipped ACS endpoint '{candidate.Location}': binding '{candidate.RawBindingUrn}' is not HTTP-POST.");
            }
            else if (SafeUri.Http(candidate.Location) is null)
            {
                warnings.Add($"Skipped ACS endpoint '{candidate.Location}': location is not an absolute http(s) URL.");
            }
            else
            {
                acsEndpoints.Add(candidate);
            }
        }

        if (acsEndpoints.Count == 0)
        {
            throw new SpMetadataParseException(
                "The metadata contains no HTTP-POST AssertionConsumerService with an absolute http(s) location.");
        }

        var sloEndpoints = new List<SloEndpointCandidate>();
        foreach (var candidate in spSsoDescriptor.Elements(Md + "SingleLogoutService").Select(ParseSloEndpoint))
        {
            if (SafeUri.Http(candidate.Location) is null)
            {
                warnings.Add($"Skipped SLO endpoint '{candidate.Location}': location is not an absolute http(s) URL.");
            }
            else
            {
                sloEndpoints.Add(candidate);
            }
        }

        var certificates = spSsoDescriptor
            .Elements(Md + "KeyDescriptor")
            .SelectMany(ParseKeyDescriptor)
            .Take(MaxCertificates + 1)
            .ToList();

        if (certificates.Count > MaxCertificates)
        {
            throw new SpMetadataParseException(
                $"The metadata document contains more than {MaxCertificates} certificates. Import rejected.");
        }

        return new SpMetadataParseResult
        {
            EntityId = entityId,
            AssertionConsumerServices = acsEndpoints,
            SingleLogoutServices = sloEndpoints,
            Certificates = certificates,
            AuthnRequestsSigned = authnRequestsSigned,
            Warnings = warnings
        };
    }

    // Walks only direct md:EntitiesDescriptor/md:EntityDescriptor children, never md:Extensions.
    private static void CollectEntityDescriptors(XElement group, int depth, List<XElement> result)
    {
        if (depth > MaxGroupNestingDepth)
        {
            throw new SpMetadataParseException(
                $"The metadata document nests <EntitiesDescriptor> groups deeper than {MaxGroupNestingDepth} levels. Import rejected.");
        }

        foreach (var child in group.Elements())
        {
            if (child.Name == Md + "EntityDescriptor")
            {
                if (result.Count >= MaxEntityDescriptors)
                {
                    throw new SpMetadataParseException(
                        $"The metadata document contains more than {MaxEntityDescriptors} entities. Import rejected.");
                }

                result.Add(child);
            }
            else if (child.Name == Md + "EntitiesDescriptor")
            {
                CollectEntityDescriptors(child, depth + 1, result);
            }
        }
    }

    private static string GetRequiredEntityId(XElement entityDescriptor)
    {
        var entityId = (string?)entityDescriptor.Attribute("entityID");
        if (string.IsNullOrWhiteSpace(entityId))
        {
            throw new SpMetadataParseException("An <EntityDescriptor> is missing a required 'entityID' attribute.");
        }

        return entityId;
    }

    private static AcsEndpointCandidate ParseAcsEndpoint(XElement element)
    {
        var location = (string?)element.Attribute("Location");
        if (string.IsNullOrWhiteSpace(location))
        {
            throw new SpMetadataParseException("An <AssertionConsumerService> is missing a required 'Location' attribute.");
        }

        var rawBinding = (string?)element.Attribute("Binding") ?? string.Empty;
        var index = ParseIndex(element);
        var isDefault = ParseBoolean(element, "isDefault");

        return new AcsEndpointCandidate
        {
            Location = location,
            RawBindingUrn = rawBinding,
            Binding = TryMapBinding(rawBinding),
            Index = index,
            IsDefault = isDefault
        };
    }

    // xs:unsignedShort: digits only, 0..65535.
    private static int ParseIndex(XElement element)
    {
        var raw = ((string?)element.Attribute("index"))?.Trim(' ', '\t', '\r', '\n');
        if (raw is null)
        {
            return 0;
        }

        if (!ushort.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
        {
            throw new SpMetadataParseException(
                $"An <{element.Name.LocalName}> has an invalid index; expected an integer from 0 to 65535.");
        }

        return index;
    }

    // xs:boolean: true, false, 1, 0 (XML whitespace trimmed).
    private static bool ParseBoolean(XElement element, string attributeName)
    {
        var raw = (string?)element.Attribute(attributeName);
        if (raw is null)
        {
            return false;
        }

        try
        {
            return XmlConvert.ToBoolean(raw.Trim(' ', '\t', '\r', '\n'));
        }
        catch (FormatException ex)
        {
            throw new SpMetadataParseException(
                $"The '{attributeName}' attribute on <{element.Name.LocalName}> is not a valid boolean (true, false, 1 or 0).", ex);
        }
    }

    private static SloEndpointCandidate ParseSloEndpoint(XElement element)
    {
        var location = (string?)element.Attribute("Location");
        if (string.IsNullOrWhiteSpace(location))
        {
            throw new SpMetadataParseException("A <SingleLogoutService> is missing a required 'Location' attribute.");
        }

        var rawBinding = (string?)element.Attribute("Binding") ?? string.Empty;

        return new SloEndpointCandidate
        {
            Location = location,
            RawBindingUrn = rawBinding,
            Binding = TryMapBinding(rawBinding)
        };
    }

    private static IEnumerable<CertificateCandidate> ParseKeyDescriptor(XElement keyDescriptor)
    {
        var use = (string?)keyDescriptor.Attribute("use");
        var keyUse = use switch
        {
            "signing" => KeyUse.Signing,
            "encryption" => KeyUse.Encryption,
            null or "" => KeyUse.Both,
            _ => throw new SpMetadataParseException($"Unsupported KeyDescriptor 'use' value: '{use}'.")
        };

        // Only the expected ds:KeyInfo/ds:X509Data/ds:X509Certificate path; no descendant search.
        var certElements = keyDescriptor
            .Elements(Ds + "KeyInfo")
            .Elements(Ds + "X509Data")
            .Elements(Ds + "X509Certificate");

        foreach (var certElement in certElements)
        {
            var candidate = ParseCertificate(certElement.Value, keyUse);
            if (candidate is not null)
            {
                yield return candidate;
            }
        }
    }

    private static CertificateCandidate? ParseCertificate(string base64Cert, KeyUse keyUse)
    {
        if (string.IsNullOrWhiteSpace(base64Cert))
        {
            // No embedded certificate: skip rather than failing the whole import.
            return null;
        }

        var cleaned = RemoveWhitespace(base64Cert);

        byte[] certBytes;
        try
        {
            certBytes = Convert.FromBase64String(cleaned);
        }
        catch (FormatException ex)
        {
            throw new SpMetadataParseException("A KeyDescriptor contains a certificate that is not valid base64.", ex);
        }

        X509Certificate2 certificate;
        try
        {
            certificate = X509CertificateLoader.LoadCertificate(certBytes);
        }
        catch (CryptographicException ex)
        {
            throw new SpMetadataParseException("A KeyDescriptor contains data that is not a valid X.509 certificate.", ex);
        }

        return new CertificateCandidate
        {
            Certificate = certificate,
            Use = keyUse,
            Thumbprint = certificate.Thumbprint,
            Subject = certificate.Subject,
            NotBefore = certificate.NotBefore,
            NotAfter = certificate.NotAfter
        };
    }

    private static string RemoveWhitespace(string value)
    {
        var buffer = value.Length <= 4096 ? stackalloc char[value.Length] : new Span<char>(new char[value.Length]);
        var count = 0;
        foreach (var c in value)
        {
            if (!char.IsWhiteSpace(c))
            {
                buffer[count++] = c;
            }
        }

        return new string(buffer[..count]);
    }

    private static SamlBinding? TryMapBinding(string bindingUrn) => bindingUrn switch
    {
        HttpRedirectBindingUrn => SamlBinding.HttpRedirect,
        HttpPostBindingUrn => SamlBinding.HttpPost,
        _ => null
    };

    /// <summary>
    /// Creates the hardened <see cref="XmlReaderSettings" /> used for all SP metadata parsing.
    /// DTDs are prohibited, no external entity resolution is possible, entity expansion
    /// is disabled, and the document is bounded in size.
    /// </summary>
    private static XmlReaderSettings CreateSecureSettings(int maxDocumentSize) => new()
    {
        // Prohibit DTD processing to prevent DTD-based attacks.
        DtdProcessing = DtdProcessing.Prohibit,

        // Disable external entity/DTD resolution to prevent XXE attacks.
        XmlResolver = null,

        // Prevent entity expansion attacks (e.g. "billion laughs").
        MaxCharactersFromEntities = 0,

        // Bound overall document size to prevent resource exhaustion.
        MaxCharactersInDocument = maxDocumentSize,

        // SP metadata signatures (when present) are not validated by this prefill
        // parser, so comments carry no semantic weight here.
        IgnoreComments = false,

        // Reduce attack surface: processing instructions have no legitimate role in
        // SAML metadata.
        IgnoreProcessingInstructions = true,

        // Require a single well-formed document.
        ConformanceLevel = ConformanceLevel.Document
    };
}
