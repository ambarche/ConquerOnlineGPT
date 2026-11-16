using System.Collections.Concurrent;

namespace ClassicEvolution.Operations;

public sealed record AdminCommandRequest(
    string CommandName,
    string RequiredPermission,
    string RealmId,
    string CorrelationId,
    string Reason);

public enum AdminCommandOutcome
{
    Denied,
    Duplicate,
    Accepted,
    Succeeded,
    Failed
}

public sealed record AdminAuditEvent(
    DateTimeOffset OccurredAtUtc,
    string PrincipalId,
    string RealmId,
    string CommandName,
    string RequiredPermission,
    string CorrelationId,
    string Reason,
    AdminCommandOutcome Outcome,
    string? DetailCode = null);

public interface IAdminAuditSink
{
    ValueTask AppendAsync(AdminAuditEvent auditEvent,
        CancellationToken cancellationToken = default);
}

public sealed record AdminCommandResult(AdminCommandOutcome Outcome,
    AuthorizationReason AuthorizationReason);

/// <summary>Single deny-by-default command boundary shared by future admin interfaces.</summary>
public sealed class AuditedAdminCommandExecutor
{
    private readonly RbacAuthorizer _authorizer;
    private readonly IAdminAuditSink _audit;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, byte> _correlations = new(StringComparer.Ordinal);

    public AuditedAdminCommandExecutor(RbacAuthorizer authorizer, IAdminAuditSink audit,
        TimeProvider? timeProvider = null)
    {
        _authorizer = authorizer ?? throw new ArgumentNullException(nameof(authorizer));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async ValueTask<AdminCommandResult> ExecuteAsync(StaffIdentity identity,
        AdminCommandRequest request, Func<CancellationToken, ValueTask> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(action);
        ValidateRequest(request);
        AuthorizationDecision authorization = _authorizer.Authorize(identity,
            request.RequiredPermission, request.RealmId);
        if (!authorization.Allowed)
        {
            await WriteAsync(identity, request, AdminCommandOutcome.Denied,
                authorization.Reason.ToString(), cancellationToken).ConfigureAwait(false);
            return new(AdminCommandOutcome.Denied, authorization.Reason);
        }

        string key = $"{request.RealmId}\n{request.CorrelationId}";
        if (!_correlations.TryAdd(key, 0))
        {
            await WriteAsync(identity, request, AdminCommandOutcome.Duplicate, null,
                cancellationToken).ConfigureAwait(false);
            return new(AdminCommandOutcome.Duplicate, AuthorizationReason.Allowed);
        }

        try
        {
            await WriteAsync(identity, request, AdminCommandOutcome.Accepted, null,
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            _correlations.TryRemove(key, out _);
            throw;
        }
        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            await WriteAsync(identity, request, AdminCommandOutcome.Succeeded, null,
                cancellationToken).ConfigureAwait(false);
            return new(AdminCommandOutcome.Succeeded, AuthorizationReason.Allowed);
        }
        catch (Exception exception)
        {
            await WriteAsync(identity, request, AdminCommandOutcome.Failed,
                exception.GetType().Name, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private ValueTask WriteAsync(StaffIdentity identity, AdminCommandRequest request,
        AdminCommandOutcome outcome, string? detailCode, CancellationToken cancellationToken) =>
        _audit.AppendAsync(new AdminAuditEvent(_timeProvider.GetUtcNow().ToUniversalTime(),
            identity.PrincipalId, request.RealmId, request.CommandName,
            request.RequiredPermission, request.CorrelationId, request.Reason, outcome,
            detailCode), cancellationToken);

    private static void ValidateRequest(AdminCommandRequest request)
    {
        ValidateText(request.CommandName, 128, nameof(request.CommandName));
        AdminPermissions.Validate(request.RequiredPermission);
        ValidateText(request.RealmId, 64, nameof(request.RealmId));
        ValidateText(request.CorrelationId, 128, nameof(request.CorrelationId));
        ValidateText(request.Reason, 512, nameof(request.Reason));
    }

    private static void ValidateText(string value, int maximum, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum
            || value.Any(char.IsControl))
            throw new ArgumentException("A bounded printable value is required.", name);
    }
}
