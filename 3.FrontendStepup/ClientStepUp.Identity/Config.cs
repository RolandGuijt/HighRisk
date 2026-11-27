using Duende.IdentityServer.Models;

namespace ClientStepUp.Identity;

public static class Config
{
    private static readonly IdentityResources.OpenId OpenId = new();

    static Config()
    {
        OpenId.UserClaims.Add("acr");
    }

    public static IEnumerable<IdentityResource> IdentityResources =>
    [
        OpenId,
        new IdentityResources.Profile()
    ];

    public static IEnumerable<ApiScope> ApiScopes =>
    [
        new ApiScope("scope1", ["acr"]),
        new ApiScope("scope2", ["acr"])
    ];

    public static IEnumerable<Client> Clients =>
    [
        new()
        {
            ClientId = "step-up",
            ClientName = "Step Up Demo",
            ClientSecrets = { new Secret("secret".Sha256()) },

            AllowedGrantTypes = GrantTypes.Code,

            RedirectUris = { "https://localhost:7245/signin-oidc" },
            FrontChannelLogoutUri = "https://localhost:7245/signout-oidc",
            PostLogoutRedirectUris = { "https://localhost:7245/signout-callback-oidc" },

            AllowedScopes = { "openid", "profile", "scope1" }
        }
    ];
}