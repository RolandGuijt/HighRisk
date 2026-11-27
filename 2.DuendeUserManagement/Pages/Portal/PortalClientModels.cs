namespace Test.Pages.Portal;

public class ThirdPartyInitiatedLoginLink
{
    public string? LinkText { get; set; }
    public string? InitiateLoginUri { get; set; }
    public string? LogoUri { get; set; }

    // Entries without an http(s) InitiateLoginUri are omitted (not launchable); non-http(s) logos are dropped.
    public static ThirdPartyInitiatedLoginLink[] Sanitize(IEnumerable<ThirdPartyInitiatedLoginLink> links) =>
        [.. links
            .Where(l => SafeUri.Http(l.InitiateLoginUri) is not null)
            .Select(l => new ThirdPartyInitiatedLoginLink
            {
                LinkText = l.LinkText,
                InitiateLoginUri = l.InitiateLoginUri,
                LogoUri = SafeUri.Http(l.LogoUri)
            })];
}
