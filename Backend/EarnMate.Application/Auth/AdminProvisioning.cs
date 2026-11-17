namespace EarnMate.Application.Auth;

/// <summary>
/// Admin accounts must never self-register. Provisioning is an offline/ops concern.
/// See Backend/docs/razorpay-webhook-ops/production-readiness.md § Admin provisioning.
/// </summary>
public static class AdminProvisioning
{
    public const string RoleName = "Admin";
    public const int RoleId = 3;

    /// <summary>
    /// Documented SQL template for binding an existing user to Admin.
    /// Operators must substitute @UserId; never embed passwords in source control.
    /// </summary>
    public const string AssignExistingUserSql =
        """
        -- Idempotent Admin role assignment for an existing Users.Id.
        -- EarnMate stores a single RoleId on dbo.Users (no UserRoles join table).
        -- Do NOT create users or set passwords with this script.
        UPDATE dbo.Users
        SET RoleId = 3,
            UpdatedAt = SYSUTCDATETIME()
        WHERE Id = @UserId
          AND RoleId <> 3;
        """;
}
