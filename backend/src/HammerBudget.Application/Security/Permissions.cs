using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Security;

public static class Permissions
{
    public const string DashboardGlobal = "dashboard:global";
    public const string DashboardCountry = "dashboard:country";
    public const string ForecastRead = "forecast:read";
    public const string ForecastWrite = "forecast:write";
    public const string ForecastSubmit = "forecast:submit";
    public const string ForecastApprove = "forecast:approve";
    public const string ForecastDelegate = "forecast:delegate";
    public const string HrStaffRead = "hr:staff:read";
    public const string HrStaffWrite = "hr:staff:write";
    public const string ChangeRequestWrite = "changerequest:write";
    public const string ChangeRequestApprove = "changerequest:approve";
    public const string CloseRead = "close:read";
    public const string CloseWrite = "close:write";
    public const string CloseApprove = "close:approve";
    public const string AnalysisRead = "analysis:read";
    public const string UsersManageAll = "users:manage:all";
    public const string UsersManageCountry = "users:manage:country";
    public const string AdminConfig = "admin:config";
    public const string AuditRead = "audit:read";
    public const string AuditVerify = "audit:verify";
}

public static class RolePermissionMap
{
    private static readonly IReadOnlyDictionary<UserRole, IReadOnlySet<string>> Map =
        new Dictionary<UserRole, IReadOnlySet<string>>
        {
            [UserRole.HIGH_BOARD] = new HashSet<string>(StringComparer.Ordinal)
            {
                Permissions.DashboardGlobal,
                Permissions.ForecastRead,
                Permissions.ForecastApprove,
                Permissions.ChangeRequestApprove,
                Permissions.CloseRead,
                Permissions.CloseApprove,
                Permissions.AnalysisRead
            },
            [UserRole.COUNTRY_MANAGER] = new HashSet<string>(StringComparer.Ordinal)
            {
                Permissions.DashboardCountry,
                Permissions.ForecastRead,
                Permissions.ForecastWrite,
                Permissions.ForecastSubmit,
                Permissions.ForecastDelegate,
                Permissions.ChangeRequestWrite,
                Permissions.AnalysisRead,
                Permissions.UsersManageCountry
            },
            [UserRole.COUNTRY_FINANCE] = new HashSet<string>(StringComparer.Ordinal)
            {
                Permissions.ForecastRead,
                Permissions.ForecastWrite,
                Permissions.CloseRead,
                Permissions.CloseWrite,
                Permissions.AnalysisRead
            },
            [UserRole.COUNTRY_HR] = new HashSet<string>(StringComparer.Ordinal)
            {
                Permissions.HrStaffRead,
                Permissions.HrStaffWrite
            },
            [UserRole.SYSTEM_ADMIN] = new HashSet<string>(StringComparer.Ordinal)
            {
                Permissions.DashboardGlobal,
                Permissions.UsersManageAll,
                Permissions.AdminConfig,
                Permissions.AuditRead,
                Permissions.AuditVerify
            }
        };

    public static IReadOnlySet<string> GetPermissions(UserRole role) =>
        Map.TryGetValue(role, out var perms) ? perms : new HashSet<string>(StringComparer.Ordinal);

    public static bool HasPermission(UserRole role, string permission) =>
        Map.TryGetValue(role, out var perms) && perms.Contains(permission);
}
