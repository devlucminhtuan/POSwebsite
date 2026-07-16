using Microsoft.AspNetCore.Authorization;

namespace SuperMarketMini.Attributes
{
    /// <summary>
    /// Attribute to authorize based on user roles
    /// Usage: [RoleAuthorize("Admin")] or [RoleAuthorize("Admin", "Manager")]
    /// </summary>
    public class RoleAuthorizeAttribute : AuthorizeAttribute
    {
        public RoleAuthorizeAttribute(params string[] roles)
        {
            Roles = string.Join(",", roles);
        }
    }
}
