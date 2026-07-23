using System.Data;
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClinicBook.Infrastructure;

public class EfUnitOfWork(ClinicBookDbContext db) : IUnitOfWork
{
    public async Task ExecuteSerializableAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await action(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex) when (IsSerializationFailure(ex))
        {
            // Postgres aborted one of two conflicting serializable transactions (SQLSTATE 40001)
            throw new ConflictException("The slot was booked by someone else at the same moment. Please pick another slot.");
        }
    }

    private static bool IsSerializationFailure(Exception ex) =>
        (ex as PostgresException ?? ex.InnerException as PostgresException)?.SqlState == "40001";
}
