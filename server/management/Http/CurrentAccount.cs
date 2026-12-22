using System.Security.Claims;

namespace Tabletop.Management.Http;

public static class CurrentAccount
{
    public static Guid Id(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(Identity.StytchAuthentication.AccountClaim), out var id) ? id
            : throw new UnauthorizedAccessException("The session carries no account_id claim.");

    /// <summary>The session's roles claim names the admin role (a Stytch RBAC role, stamped by Sessions.Complete).</summary>
    public static bool IsAdmin(ClaimsPrincipal user) => user.FindAll(Identity.StytchAuthentication.RolesClaim).Any(c => c.Value == AdminRole);

    public const string AdminRole = "admin";
}
