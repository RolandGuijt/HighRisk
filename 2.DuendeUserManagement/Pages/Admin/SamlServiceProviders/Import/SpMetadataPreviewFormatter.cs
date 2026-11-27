using System.Net;

namespace Test.Pages.Admin.SamlServiceProviders.Import;

/// <summary>
/// Produces XSS-safe (HTML-encoded) string representations of parsed SP metadata for
/// server-side preview rendering.
/// </summary>
/// <remarks>
/// Every value inside a <see cref="SpMetadataParseResult" /> originates from an
/// attacker-controlled metadata document. The admin preview page must never
/// interpolate these values directly into HTML/Razor without encoding. This helper
/// centralizes that encoding so callers can't accidentally skip it.
/// </remarks>
public static class SpMetadataPreviewFormatter
{
    /// <summary>
    /// HTML-encodes a single value for safe inclusion in a preview page.
    /// Returns an empty string for <see langword="null" /> input.
    /// </summary>
    public static string Escape(string? value) => WebUtility.HtmlEncode(value) ?? string.Empty;

    /// <summary>
    /// Builds an XSS-safe, human-readable preview of a parse result. Intended for
    /// logging/testing and as a reference for how the admin preview page
    /// should encode each field; the actual Razor preview UI renders these fields
    /// directly via Razor's own auto-encoding, using <see cref="Escape" /> only for
    /// values written into raw HTML attributes or scripts.
    /// </summary>
    public static string BuildPlainTextPreview(SpMetadataParseResult result)
    {
        var lines = new List<string>
        {
            $"EntityId: {Escape(result.EntityId)}"
        };

        foreach (var acs in result.AssertionConsumerServices)
        {
            lines.Add(
                $"ACS[{acs.Index}]{(acs.IsDefault ? " (default)" : string.Empty)}: " +
                $"{Escape(acs.Location)} ({Escape(acs.RawBindingUrn)})");
        }

        foreach (var slo in result.SingleLogoutServices)
        {
            lines.Add($"SLO: {Escape(slo.Location)} ({Escape(slo.RawBindingUrn)})");
        }

        foreach (var cert in result.Certificates)
        {
            lines.Add($"Certificate[{Escape(cert.Use.ToString())}]: {Escape(cert.Subject)} thumbprint={Escape(cert.Thumbprint)}");
        }

        return string.Join(Environment.NewLine, lines);
    }
}
