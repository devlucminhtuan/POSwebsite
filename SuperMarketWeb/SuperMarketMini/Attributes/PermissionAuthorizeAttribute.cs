using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace SuperMarketMini.Attributes
{
    /// <summary>
    /// Attribute to authorize based on user permissions
    /// Usage: [PermissionAuthorize("products.create")] or [PermissionAuthorize("products.create", "products.edit")]
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class PermissionAuthorizeAttribute : AuthorizeAttribute, IAsyncAuthorizationFilter
    {
        private readonly string[] _permissions;

        public PermissionAuthorizeAttribute(params string[] permissions)
        {
            _permissions = permissions;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;

            // Check if user is authenticated
            if (!user.Identity?.IsAuthenticated ?? true)
            {
                context.Result = new UnauthorizedResult();
                return;
            }

            // ✅ ADMIN BYPASS: Admin role has all permissions automatically
            var userRole = user.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (userRole == "Admin")
            {
                await Task.CompletedTask;
                return; // Admin passes all permission checks
            }

            // Get user permissions from claims
            var userPermissions = user.FindAll("Permission").Select(c => c.Value).ToList();

            // Debug logging (remove in production)
            Console.WriteLine($"[PermissionAuthorize] Required: {string.Join(",", _permissions)}");
            Console.WriteLine($"[PermissionAuthorize] User has: {string.Join(",", userPermissions)}");

            // Check if user has any of the required permissions
            var hasPermission = _permissions.Any(p => userPermissions.Contains(p));

            if (!hasPermission)
            {
                context.Result = new ForbidResult();
            }

            await Task.CompletedTask;
        }
    }
}