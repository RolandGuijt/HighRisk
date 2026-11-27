using Duende.Storage.Pagination;
using Duende.Storage.Querying;
using Duende.UserManagement.Membership;
using Duende.UserManagement.Profiles;
using Test.Authentication;
using Serilog;

namespace Test;

public static partial class AdminBootstrap
{
    private static async partial Task EnsureStoreAdminAsync(IServiceProvider services, string normalizedEmail, string configuredEmail, CancellationToken cancellationToken)
    {
        var profileAdmin = services.GetRequiredService<IUserProfileAdmin>();
        var roleAdmin = services.GetRequiredService<IRoleAdmin>();
        var membershipAdmin = services.GetRequiredService<IMembershipAdmin>();

        // Locally-verified-email gate: this identity store's only signup path
        // (Pages/Account/Otp/LoginVerify.cshtml.cs) creates a user profile after the subject has
        // successfully verified a one-time code sent to that address. So "a profile exists for
        // this email" already is this store's local-verification proof; there is no separate
        // "email confirmed" flag layered on top. If no profile exists yet, the operator's
        // configured email has not signed up (or hasn't finished OTP verification), so wait, do
        // not create/verify it here.
        // Stored emails keep the case the user typed and the lookup is case-sensitive, so also try
        // the as-configured spelling (covers existing mixed-case accounts).
        var profile = await profileAdmin.TryGetAsync(UserAttributes.Email.Code, normalizedEmail, cancellationToken);
        if (profile is null && configuredEmail != normalizedEmail)
        {
            profile = await profileAdmin.TryGetAsync(UserAttributes.Email.Code, configuredEmail, cancellationToken);
        }

        if (profile is null)
        {
            Log.Information(
                "AdminBootstrap: waiting for {Email} to sign up and verify their email before granting the '{Role}' role.",
                normalizedEmail,
                AdminRoleName);
            return;
        }

        RoleId? roleId;
        try
        {
            roleId = await GetOrCreateAdminRoleAsync(roleAdmin, cancellationToken);
        }
        catch (Exception ex)
        {
            // Roles and Groups is a licensed UserManagement feature; on a license that does not
            // include it, IRoleAdmin.CreateAsync throws. Never let this best-effort example
            // bootstrap crash the whole app at startup: log clearly and no-op instead.
            Log.Warning(
                ex,
                "AdminBootstrap: could not create/find the '{Role}' role (is the Roles and Groups feature licensed?); no admin was granted.",
                AdminRoleName);
            return;
        }

        if (roleId is null)
        {
            Log.Warning("AdminBootstrap: the '{Role}' role could not be resolved; no admin was granted.", AdminRoleName);
            return;
        }

        // Additive + idempotent: AssignRoleAsync auto-creates the membership record if needed and
        // succeeds as a no-op if the role is already assigned. It never touches any other
        // roles/claims the subject may already have.
        var result = await membershipAdmin.AssignRoleAsync(profile.SubjectId, roleId, cancellationToken);
        if (result.IsSuccess)
        {
            Log.Information(
                "AdminBootstrap: granted the '{Role}' role to {Email} (subject {SubjectId}). This takes effect the " +
                "next time they sign in.",
                AdminRoleName,
                normalizedEmail,
                profile.SubjectId);
        }
        else
        {
            Log.Warning(
                "AdminBootstrap: could not grant the '{Role}' role to {Email}: {Errors}",
                AdminRoleName,
                normalizedEmail,
                string.Join(", ", result.Errors ?? []));
        }
    }

    private static async Task<RoleId?> GetOrCreateAdminRoleAsync(IRoleAdmin roleAdmin, CancellationToken cancellationToken)
    {
        var created = await roleAdmin.CreateAsync(new Role { Name = RoleName.Create(AdminRoleName) }, cancellationToken);
        if (created.IsSuccess)
        {
            return created.Id;
        }

        // Idempotent path: the role already exists from a prior run. Look it up by exact name
        // (RoleFilter.Name is a contains-match, so an exact comparison is applied afterward).
        // The query is paged (25 by default), so follow continuation tokens to the end.
        var range = DataRange.FromContinuationToken(ContinuationTokenDataRange.Beginning(DataRangeSize.MaxValue));
        while (true)
        {
            var page = await roleAdmin.QueryAsync(
                QueryRequest.Create<RoleFilter, RoleSortField>(new RoleFilter { Name = AdminRoleName }, range),
                cancellationToken);

            var match = page.Items.FirstOrDefault(
                role => string.Equals(role.Name.ToString(), AdminRoleName, StringComparison.Ordinal));
            if (match is not null)
            {
                return match.Id;
            }

            if (!page.HasMoreData || page.NextToken is not { } next || page.Items.Count == 0)
            {
                return null;
            }

            range = DataRange.FromContinuationToken(next, DataRangeSize.MaxValue);
        }
    }
}
