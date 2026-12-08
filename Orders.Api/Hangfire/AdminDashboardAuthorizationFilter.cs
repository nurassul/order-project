using Hangfire.Dashboard;

namespace Orders.Api.Hangfire;

/// <summary>
/// Проверяет доступ к дашборду Hangfire по роли приложения.
/// </summary>
public class AdminDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    /// <summary>
    /// Разрешает запрос аутентифицированному пользователю с ролью admin.
    /// </summary>
    /// <param name="context">Контекст обработки запроса.</param>
    /// <returns>Признак разрешённого доступа.</returns>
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
