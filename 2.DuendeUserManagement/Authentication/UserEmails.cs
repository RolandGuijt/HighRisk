using Duende.UserManagement.Profiles;

namespace Test.Authentication;

/// <summary>
/// Emails are stored trimmed and lowercase, and profile lookups are case-sensitive. Accounts created
/// earlier with a mixed-case email keep their original address.
/// </summary>
internal static class UserEmails
{
    public static async Task<string> ResolveStoredEmailAsync(IUserProfileAdmin profileAdmin, string email, CancellationToken cancellationToken)
    {
        var typedEmail = email.Trim();
        var canonical = typedEmail.ToLowerInvariant();
        if (canonical != typedEmail
            && await profileAdmin.TryGetAsync(UserAttributes.Email.Code, canonical, cancellationToken) is null
            && await profileAdmin.TryGetAsync(UserAttributes.Email.Code, typedEmail, cancellationToken) is not null)
        {
            return typedEmail;
        }

        return canonical;
    }
}
