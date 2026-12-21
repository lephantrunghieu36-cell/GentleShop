using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GentleShop.Filters
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class SessionAuthorizeAttribute : Attribute, IAuthorizationFilter
    {
        private readonly int[] _roles;

        public SessionAuthorizeAttribute(params int[] roles)
        {
            _roles = roles;
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var session = context.HttpContext.Session;
            int? userId = session.GetInt32("UserId");
            int? role = session.GetInt32("Role");

            bool allowed = userId != null
                && role != null
                && (_roles.Length == 0 || _roles.Contains(role.Value));

            if (!allowed)
            {
                context.Result = new RedirectToActionResult(
                    "Forbidden", "Account", new { area = "" });
            }
        }
    }
}