using RibbonKit.Model;

namespace RibbonKit.Commands;

public sealed record CommandInvocation(string ActionKey, string PlacementId, string? Value = null);
public sealed record CommandResult(bool Success, string? Error = null);

public sealed class RibbonCommandDispatcher : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly HashSet<string> _busy = new(StringComparer.Ordinal);
    private readonly object _sync = new();
    private bool _disposed;

    public bool IsBusy(string actionKey)
    {
        lock (_sync) return _busy.Contains(actionKey);
    }

    public async Task<CommandResult> ExecuteAsync(CommandInvocation invocation, ActionDescription description,
        bool editing, Func<CommandInvocation, CancellationToken, Task<CommandResult>> handler,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(invocation.ActionKey, description.ActionKey, StringComparison.Ordinal) ||
            !description.Visible || !description.Enabled || description.Busy ||
            description.Kind == RibbonControlKind.Status || editing && !description.AllowInEdit)
            return new(false, "Действие сейчас недоступно.");

        CancellationTokenSource token;
        lock (_sync)
        {
            if (_disposed) return new(false, "Рибон закрыт.");
            if (!_busy.Add(invocation.ActionKey)) return new(false, "Действие уже выполняется.");
            token = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        }
        using (token)
        {
            try
            {
                token.Token.ThrowIfCancellationRequested();
                return await handler(invocation, token.Token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return new(false, "Действие отменено.");
            }
            catch (Exception)
            {
                return new(false, "Не удалось выполнить действие.");
            }
            finally
            {
                lock (_sync) _busy.Remove(invocation.ActionKey);
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
        }
        try { _lifetime.Cancel(); }
        finally { _lifetime.Dispose(); }
    }
}
