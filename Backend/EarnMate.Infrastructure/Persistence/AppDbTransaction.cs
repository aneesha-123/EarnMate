using System.Data;
using EarnMate.Application.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Persistence;

public sealed class AppDbTransaction : IAppDbTransaction
{
    private readonly EarnMateDbContext _db;

    public AppDbTransaction(EarnMateDbContext db)
    {
        _db = db;
    }

    public async Task<T> ExecuteSerializableAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default
    )
    {
        if (_db.Database.CurrentTransaction is not null)
        {
            return await operation(cancellationToken);
        }

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken
            );
            try
            {
                var result = await operation(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }
}
