using Duende.UserManagement.Authentication.Passkeys;

namespace Test.Authentication;

/// <summary>
/// Configures the passkey ceremony invariants for the user-management identity store's single-factor
/// (no password) passwordless sign-in.
/// </summary>
internal static class PasskeyOptionsSetup
{
    /// <summary>
    /// Applies this application's passkey ceremony configuration to <paramref name="passkeys"/>:
    /// <list type="bullet">
    /// <item>
    /// <see cref="PasskeyConstants.UserVerificationRequirement.Required"/>: since there is no separate
    /// password factor, the authenticator itself (PIN/biometric) must verify the user on every
    /// ceremony.
    /// </item>
    /// <item>
    /// <see cref="PasskeyConstants.ResidentKeyRequirement.Required"/>: credentials must be discoverable
    /// so a returning user can sign in via a discoverable (usernameless) passkey ceremony.
    /// </item>
    /// <item>
    /// <c>ServerDomain</c>/<c>AllowedOrigins</c> are read from the <c>Passkeys</c> configuration
    /// section (deliberately never derived from the incoming request, which would allow spoofing)
    /// and never a wildcard.
    /// </item>
    /// </list>
    /// </summary>
    /// <param name="passkeys">The passkey options to configure.</param>
    /// <param name="configuration">
    /// The application configuration, expected to contain a <c>Passkeys:ServerDomain</c> value and a
    /// <c>Passkeys:AllowedOrigins</c> array.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when <c>Passkeys:AllowedOrigins</c> is missing or empty: fails fast at startup rather than
    /// silently leaving passkey ceremonies unrestricted or non-functional.
    /// </exception>
    public static void Configure(PasskeyOptions passkeys, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(passkeys);
        ArgumentNullException.ThrowIfNull(configuration);

        passkeys.UserVerificationRequirement = PasskeyConstants.UserVerificationRequirement.Required;
        passkeys.ResidentKeyRequirement = PasskeyConstants.ResidentKeyRequirement.Required;
        passkeys.ServerDomain = configuration["Passkeys:ServerDomain"];

        var allowedOrigins = configuration.GetSection("Passkeys:AllowedOrigins").Get<string[]>();
        if (allowedOrigins is not { Length: > 0 })
        {
            throw new InvalidOperationException(
                "The 'Passkeys:AllowedOrigins' configuration section is required and must list this " +
                "application's exact deployed HTTPS origin(s) (no wildcards). See appsettings.json.");
        }

        passkeys.AllowedOrigins = allowedOrigins;
    }
}
