using System.Data;
using System.Data.Common;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace EarnMate.Infrastructure.Repositories;

public class PaymentRepository : Repository<Payment>, IPaymentRepository
{
    private readonly ILogger<PaymentRepository> _logger;

    public PaymentRepository(EarnMateDbContext db, ILogger<PaymentRepository> logger)
        : base(db)
    {
        _logger = logger;
    }

    public Task<Payment?> GetByShiftAndSlotAsync(
        int shiftId,
        int slotNumber,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                payment => payment.ShiftId == shiftId && payment.SlotNumber == slotNumber,
                cancellationToken
            );
    }

    public Task<Payment?> GetByIdForUpdateAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        return Set
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM dbo.Payment WITH (UPDLOCK, ROWLOCK)
                WHERE Id = {paymentId}
                """
            )
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Payment>> ListByShiftIdAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        return await Set.AsNoTracking()
            .Where(payment => payment.ShiftId == shiftId)
            .OrderBy(payment => payment.SlotNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Payment>> ListByShiftIdForUpdateAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        // Hold exclusive locks until the ambient transaction commits so publish cannot
        // race a concurrent payment status change for the same shift.
        return await Set
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM dbo.Payment WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                WHERE ShiftId = {shiftId}
                """
            )
            .AsNoTracking()
            .OrderBy(payment => payment.SlotNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<AllocatedPaymentSlot?> TryAllocateLowestAvailableFundedSlotAsync(
        int shiftId,
        int studentsNeeded,
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        const int fundedStatus = (int)PaymentStatus.Funded;

        await Db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = Db.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.CommandText =
                """
                ;WITH cte AS (
                    SELECT TOP (1) Id
                    FROM dbo.Payment WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                    WHERE ShiftId = @shiftId
                      AND SlotNumber >= 1
                      AND SlotNumber <= @studentsNeeded
                      AND Status = @fundedStatus
                      AND PaidAt IS NOT NULL
                      AND StudentUserId IS NULL
                      AND ApplicationId IS NULL
                    ORDER BY SlotNumber
                )
                UPDATE p
                SET StudentUserId = @studentUserId,
                    ApplicationId = @applicationId,
                    UpdatedAt = SYSUTCDATETIME()
                OUTPUT INSERTED.Id, INSERTED.SlotNumber, INSERTED.Amount
                FROM dbo.Payment AS p
                INNER JOIN cte ON cte.Id = p.Id
                WHERE p.StudentUserId IS NULL
                  AND p.ApplicationId IS NULL;
                """;
            command.CommandType = CommandType.Text;
            var currentTransaction = Db.Database.CurrentTransaction;
            if (currentTransaction is not null)
            {
                command.Transaction = currentTransaction.GetDbTransaction();
            }

            AddParameter(command, "@shiftId", shiftId);
            AddParameter(command, "@studentsNeeded", studentsNeeded);
            AddParameter(command, "@fundedStatus", fundedStatus);
            AddParameter(command, "@studentUserId", studentUserId);
            AddParameter(command, "@applicationId", applicationId);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            var allocated = new AllocatedPaymentSlot
            {
                PaymentId = reader.GetInt32(0),
                SlotNumber = reader.GetInt32(1),
                Amount = reader.GetDecimal(2),
            };

            DetachTrackedPayment(allocated.PaymentId);
            return allocated;
        }
        finally
        {
            await Db.Database.CloseConnectionAsync();
        }
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private void DetachTrackedPayment(int paymentId)
    {
        var tracked = Db
            .ChangeTracker.Entries<Payment>()
            .FirstOrDefault(entry => entry.Entity.Id == paymentId);
        if (tracked is not null)
        {
            tracked.State = EntityState.Detached;
        }
    }

    public async Task<PaymentSaveResult> TrySaveChangesAsync(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await Db.SaveChangesAsync(cancellationToken);
            return PaymentSaveResult.Succeeded();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(
                ex,
                "Optimistic concurrency conflict while saving payment changes."
            );
            DetachFailedEntries(ex.Entries);
            return PaymentSaveResult.ConcurrencyConflict(ex);
        }
        catch (DbUpdateException ex)
        {
            DetachFailedEntries(ex.Entries);

            if (IsUniqueConstraintViolation(ex))
            {
                _logger.LogWarning(
                    ex,
                    "Unique constraint violation while saving payment changes."
                );
                return PaymentSaveResult.UniqueConstraintViolation(ex);
            }

            _logger.LogError(ex, "Unexpected database error while saving payment changes.");
            return PaymentSaveResult.Failed(ex);
        }
    }

    private static void DetachFailedEntries(IEnumerable<EntityEntry> entries)
    {
        // Only entries involved in the failed save — leave unrelated tracked entities alone.
        foreach (var entry in entries)
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                entry.State = EntityState.Detached;
            }
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        for (
            Exception? inner = exception.InnerException;
            inner is not null;
            inner = inner.InnerException
        )
        {
            if (inner is SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
            {
                return true;
            }
        }

        return false;
    }
}
