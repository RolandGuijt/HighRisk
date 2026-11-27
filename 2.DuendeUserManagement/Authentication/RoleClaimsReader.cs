using System.Security.Claims;
using Duende.IdentityModel;
using Duende.Storage.Pagination;
using Duende.Storage.Querying;
using Duende.UserManagement;
using Duende.UserManagement.Membership;

namespace Test.Authentication;

/// <summary>
/// Builds "role" claims for the local sign-in cookie by reading a user's currently-assigned roles
/// (direct and transitive-via-group) from the UserManagement store. This reflects existing store
/// state, it never grants or assigns a role. A user with no roles gets no role claims back. The
/// only path that ever grants the "admin" role is the config-driven admin bootstrap
/// (<see cref="Test.AdminBootstrap"/>); reading roles here is what makes a grant
/// made there actually take effect the next time that user signs in, since the OIDC/userinfo
/// pipeline (<c>UserManagementProfileService.GetRoleClaimsAsync</c>, in
/// Duende.IdentityServer.UserManagement) and the local sign-in cookie built by the Account pages are
/// two separate places that both need to reflect the same store state.
/// </summary>
public static class RoleClaimsReader
{
    /// <summary>
    /// Gets "role" claims (<see cref="JwtClaimTypes.Role"/>) reflecting every role currently
    /// assigned to <paramref name="subjectId"/>, directly or via group membership. Never grants a
    /// role: an unrecognized or role-less subject simply yields an empty list.
    /// </summary>
    public static async Task<IReadOnlyList<Claim>> GetRoleClaimsAsync(
        IMembershipAdmin membershipAdmin, UserSubjectId subjectId, CancellationToken cancellationToken)
    {
        var direct = await GetAllRolesAsync(
            (range, ct) => membershipAdmin.GetDirectRolesAsync(subjectId, range, ct), cancellationToken);
        var transitive = await GetAllRolesAsync(
            (range, ct) => membershipAdmin.GetTransitiveRolesAsync(subjectId, range, ct), cancellationToken);

        return direct
            .Concat(transitive)
            .DistinctBy(r => r.Id)
            .Select(r => new Claim(JwtClaimTypes.Role, r.Name.ToString()))
            .ToList();
    }

    private static async Task<List<RoleListItem>> GetAllRolesAsync(
        Func<DataRange?, CancellationToken, Task<QueryResult<RoleListItem>>> fetch,
        CancellationToken cancellationToken)
    {
        // Membership link queries only support page-number paging (no continuation tokens).
        var all = new List<RoleListItem>();
        for (var page = 1; ; page++)
        {
            var result = await fetch(DataRange.FromPage(page), cancellationToken);
            all.AddRange(result.Items);

            if (!result.HasMoreData || result.Items.Count == 0)
            {
                break;
            }
        }

        return all;
    }
}
