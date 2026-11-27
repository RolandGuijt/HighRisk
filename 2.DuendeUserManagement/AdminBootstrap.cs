using Serilog;

namespace Test;

/// <summary>
/// Example, opt-in admin bootstrap: promotes one configured, locally-verified email address to the
/// <see cref="Config.Policies.Admin"/> ("admin") role, so an operator can reach the admin pages
/// after self-signup. This is sample/starter code, not a hardened product feature; review and
/// adapt before shipping.
///
/// Safety invariants:
/// <list type="bullet">
/// <item>Off by default: nothing happens unless <c>AdminBootstrap:Email</c> is configured.</item>
/// <item>Config-only: never grants from request input or an external IdP claim.</item>
/// <item>Requires the email to belong to a user who already signed up and is locally verified.</item>
/// <item>Additive and idempotent: only adds the role, never removes anything, safe to re-run.</item>
/// <item>Never granted from the signup path itself, only from this explicit bootstrap.</item>
/// <item>Takes effect on the user's next sign-in, not their already-issued cookies/tokens.</item>
/// </list>
/// </summary>
public static partial class AdminBootstrap
{
    /// <summary>
    /// The role name granted by this bootstrap. Matches <see cref="Config.Policies.Admin"/>, the
    /// policy that gates the admin Razor Pages.
    /// </summary>
    public const string AdminRoleName = Config.Policies.Admin;

    /// <summary>
    /// The configuration key read to discover the one admin email to promote. Absent/empty by
    /// default (see the class remarks).
    /// </summary>
    public const string ConfigurationKey = "AdminBootstrap:Email";

    /// <summary>
    /// Reads <see cref="ConfigurationKey"/> and, if a normalized email is configured, attempts to
    /// grant it the admin role for the active identity store. Safe to call on every startup: it is
    /// a documented no-op when unconfigured, when no matching locally-verified user exists yet, or
    /// when the user already has the role.
    /// </summary>
    public static async Task EnsureConfiguredAdminAsync(IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var normalizedEmail = NormalizeEmail(configuration[ConfigurationKey]);
        if (normalizedEmail is null)
        {
            Log.Debug("AdminBootstrap: {ConfigurationKey} is not configured; no admin will be granted.", ConfigurationKey);
            return;
        }

        await EnsureStoreAdminAsync(services, normalizedEmail, configuration[ConfigurationKey]!.Trim(), cancellationToken);
    }

    /// <summary>
    /// Trims and lowercases (invariant culture) a configured email so a simple, deterministic
    /// comparison/uniqueness rule is used regardless of casing/whitespace the operator typed. An
    /// empty/whitespace-only value is treated as "not configured". This is a proposed
    /// normalization, not necessarily identical to whatever case-sensitivity a given identity
    /// store enforces internally; re-verify against the store in a real deployment.
    /// </summary>
    internal static string? NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        return email.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Grants (or reports why it cannot grant) the admin role for the active identity store.
    /// </summary>
    private static partial Task EnsureStoreAdminAsync(IServiceProvider services, string normalizedEmail, string configuredEmail, CancellationToken cancellationToken);
}
