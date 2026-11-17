namespace EarnMate.Application.Contracts;

/// <summary>
/// Runs work against the scoped DbContext inside a single database transaction.
/// Used for publish funding checks that must not race concurrent payment changes.
/// </summary>
public interface IAppDbTransaction
{
    Task<T> ExecuteSerializableAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default
    );
}
