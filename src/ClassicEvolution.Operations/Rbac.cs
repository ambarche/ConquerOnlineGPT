namespace ClassicEvolution.Operations;

public static class AdminPermissions
{
    public const string EventsStart = "events.start";
    public const string EventsStop = "events.stop";
    public const string MonstersSpawn = "monsters.spawn";
    public const string PlayersTeleport = "players.teleport";
    public const string PlayersMute = "players.mute";
    public const string ConfigurationView = "configuration.view";
    public const string ConfigurationPreview = "configuration.preview";
    public const string ConfigurationActivate = "configuration.activate";
    public const string ConfigurationRollback = "configuration.rollback";
    public const string LogsSupportView = "logs.support.view";
    public const string LogsSecurityView = "logs.security.view";
    public const string SecurityCasesReview = "security.cases.review";
    public const string StaffManage = "staff.manage";
    public const string ServicesHealthView = "services.health.view";
    public const string ServicesRestart = "services.restart";

    public static IReadOnlySet<string> All { get; } = new HashSet<string>(
        typeof(AdminPermissions).GetFields()
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!), StringComparer.Ordinal);

    public static void Validate(string permission)
    {
        if (!All.Contains(permission))
            throw new ArgumentException("The permission is not registered.", nameof(permission));
    }
}

public sealed record RoleDefinition
{
    public RoleDefinition(string roleId, string realmId, IEnumerable<string> permissions)
    {
        RoleId = ValidateIdentifier(roleId, nameof(roleId));
        RealmId = ValidateIdentifier(realmId, nameof(realmId));
        var set = permissions?.ToHashSet(StringComparer.Ordinal)
            ?? throw new ArgumentNullException(nameof(permissions));
        foreach (string permission in set) AdminPermissions.Validate(permission);
        Permissions = set;
    }

    public string RoleId { get; }
    public string RealmId { get; }
    public IReadOnlySet<string> Permissions { get; }

    private static string ValidateIdentifier(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128)
            throw new ArgumentException("A bounded nonempty identifier is required.", name);
        return value;
    }
}

public sealed record RoleAssignment(string RoleId, string RealmId, DateTimeOffset? ExpiresAtUtc = null);

public sealed record StaffIdentity(string PrincipalId, bool IsSuspended,
    IReadOnlyList<RoleAssignment> Assignments);

public enum AuthorizationReason
{
    Allowed,
    PrincipalInvalid,
    Suspended,
    UnknownPermission,
    NoMatchingGrant
}

public sealed record AuthorizationDecision(bool Allowed, AuthorizationReason Reason,
    string? RoleId = null);

public sealed class RbacAuthorizer
{
    private readonly IReadOnlyDictionary<string, RoleDefinition> _roles;
    private readonly TimeProvider _timeProvider;

    public RbacAuthorizer(IEnumerable<RoleDefinition> roles, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(roles);
        _roles = roles.ToDictionary(role => RoleKey(role.RealmId, role.RoleId),
            StringComparer.Ordinal);
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public AuthorizationDecision Authorize(StaffIdentity? identity, string permission,
        string realmId)
    {
        if (identity is null || string.IsNullOrWhiteSpace(identity.PrincipalId)
            || identity.Assignments is null || string.IsNullOrWhiteSpace(realmId))
            return new(false, AuthorizationReason.PrincipalInvalid);
        if (identity.IsSuspended) return new(false, AuthorizationReason.Suspended);
        if (!AdminPermissions.All.Contains(permission))
            return new(false, AuthorizationReason.UnknownPermission);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        foreach (RoleAssignment assignment in identity.Assignments)
        {
            if (!string.Equals(assignment.RealmId, realmId, StringComparison.Ordinal)
                || assignment.ExpiresAtUtc is { } expiry && now >= expiry)
                continue;
            if (_roles.TryGetValue(RoleKey(realmId, assignment.RoleId), out RoleDefinition? role)
                && role.Permissions.Contains(permission))
                return new(true, AuthorizationReason.Allowed, role.RoleId);
        }
        return new(false, AuthorizationReason.NoMatchingGrant);
    }

    private static string RoleKey(string realmId, string roleId) => $"{realmId}\n{roleId}";
}

public static class BuiltInRoles
{
    public static RoleDefinition Owner(string realmId) =>
        new("owner", realmId, AdminPermissions.All);
}
