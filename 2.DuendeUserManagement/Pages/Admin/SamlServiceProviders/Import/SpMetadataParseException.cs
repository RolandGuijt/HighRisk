namespace Test.Pages.Admin.SamlServiceProviders.Import;

/// <summary>
/// Thrown when SAML SP metadata cannot be safely parsed (malformed XML, prohibited
/// constructs such as DTDs/external entities, oversized documents, or content that
/// does not describe a SAML 2.0 Service Provider).
/// </summary>
/// <remarks>
/// The <see cref="Exception.Message" /> is always a safe, operator-facing string that
/// does not echo back raw parser/framework exception text (which could leak internal
/// details or unescaped attacker-controlled content into an admin UI).
/// </remarks>
public class SpMetadataParseException : Exception
{
    public SpMetadataParseException(string message)
        : base(message)
    {
    }

    public SpMetadataParseException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Thrown when the supplied metadata document describes more than one
/// <c>EntityDescriptor</c> with an <c>SPSSODescriptor</c> and the caller did not
/// explicitly select which one to import.
/// </summary>
public sealed class AmbiguousSpMetadataException : SpMetadataParseException
{
    public AmbiguousSpMetadataException(IReadOnlyList<string> candidateEntityIds)
        : base(
            "The metadata document describes multiple Service Provider entities. " +
            "An explicit entityId selection is required to disambiguate.") =>
        CandidateEntityIds = candidateEntityIds;

    /// <summary>
    /// The entityID values of every <c>SPSSODescriptor</c>-bearing <c>EntityDescriptor</c>
    /// found in the document. The caller must present these to the operator and re-invoke
    /// the parser with one of them as the explicit selection.
    /// </summary>
    public IReadOnlyList<string> CandidateEntityIds { get; }
}
