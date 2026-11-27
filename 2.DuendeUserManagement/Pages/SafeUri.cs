namespace Test.Pages;

/// <summary>Guards persisted, user-supplied URIs before they are rendered as href/src.</summary>
public static class SafeUri
{
    private static readonly string[] blockedSchemes = ["javascript", "data", "vbscript"];

    /// <summary>Returns the value only when it is an absolute http/https URI; otherwise null.</summary>
    public static string? Http(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? value
            : null;

    /// <summary>True for script-capable schemes that must never be stored as a URI.</summary>
    public static bool IsBlockedScheme(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        blockedSchemes.Contains(uri.Scheme, StringComparer.OrdinalIgnoreCase);
}
