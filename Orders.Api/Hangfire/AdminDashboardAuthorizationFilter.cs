using Hangfire.Dashboard;

namespace Orders.Api.Hangfire;

/// <summary>
///
/// </summary>
public class AdminDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    /// <summary>
    ///
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public bool Authorize(DashboardContext context)
    {
        var user = context.GetHttpContext().User;

        if (user.Identity?.IsAuthenticated == true && user.IsInRole("admin"))
        {
            return true;
        }

        return false;
    }
}
