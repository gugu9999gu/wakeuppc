using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Server;

public sealed class RemoteCommandExecutor
{
    private readonly SessionLockWatcher _lockWatcher;
    private readonly ActivityStateTracker _tracker;

    public RemoteCommandExecutor(SessionLockWatcher lockWatcher, ActivityStateTracker tracker)
    {
        _lockWatcher = lockWatcher;
        _tracker = tracker;
    }

    public RemoteCommandResponse Execute(RemoteCommandRequest request)
    {
        var action = (request.Action ?? string.Empty).Trim().ToLowerInvariant();
        var commandId = string.IsNullOrWhiteSpace(request.CommandId)
            ? Guid.NewGuid().ToString("N")[..8]
            : request.CommandId;

        if (action == RemoteCommandActions.Ping)
        {
            return new RemoteCommandResponse(
                CommandId: commandId,
                Action: RemoteCommandActions.Ping,
                Success: true,
                Message: "pong",
                IsLocked: _tracker.IsLocked,
                ExecutedAtUtc: DateTimeOffset.UtcNow);
        }

        if (action == RemoteCommandActions.LockWorkstation)
        {
            var success = _lockWatcher.TryLockWorkstation(out var message);
            return new RemoteCommandResponse(
                CommandId: commandId,
                Action: RemoteCommandActions.LockWorkstation,
                Success: success,
                Message: message,
                IsLocked: _tracker.IsLocked,
                ExecutedAtUtc: DateTimeOffset.UtcNow);
        }

        return new RemoteCommandResponse(
            CommandId: commandId,
            Action: action,
            Success: false,
            Message: $"지원하지 않는 명령입니다: {action}",
            IsLocked: _tracker.IsLocked,
            ExecutedAtUtc: DateTimeOffset.UtcNow);
    }
}
