using System.Data;
using EarnMate.Application.Contracts;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public sealed class PayoutFactsReader : IPayoutFactsReader
{
    private readonly EarnMateDbContext _db;

    public PayoutFactsReader(EarnMateDbContext db)
    {
        _db = db;
    }

    public async Task<PayoutApplicationFacts?> GetApplicationFactsAsync(
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var connection = _db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await _db.Database.OpenConnectionAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT
                a.Id,
                a.ShiftId,
                a.StudentUserId,
                a.Status,
                a.HiredAt,
                CASE WHEN s.Id IS NULL THEN CAST(0 AS bit) ELSE CAST(1 AS bit) END
            FROM dbo.ShiftApplication AS a
            LEFT JOIN dbo.Shift AS s ON s.Id = a.ShiftId
            WHERE a.Id = @applicationId
            """;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@applicationId";
        parameter.Value = applicationId;
        command.Parameters.Add(parameter);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new PayoutApplicationFacts
        {
            ApplicationId = reader.GetInt32(0),
            ShiftId = reader.GetInt32(1),
            StudentUserId = reader.GetInt32(2),
            Status = reader.GetByte(3),
            HiredAt = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
            ShiftExists = reader.GetBoolean(5),
        };
    }

    public async Task<PayoutAttendanceFacts?> GetAttendanceByApplicationAsync(
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var attendance = await _db
            .ShiftAttendances.AsNoTracking()
            .Where(row => row.ApplicationId == applicationId)
            .Select(row => new
            {
                row.ApplicationId,
                row.CheckedInAt,
                row.CheckedOutAt,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (attendance is null)
        {
            return null;
        }

        return new PayoutAttendanceFacts
        {
            ApplicationId = attendance.ApplicationId,
            CheckedInAt = attendance.CheckedInAt,
            CheckedOutAt = attendance.CheckedOutAt,
        };
    }
}
