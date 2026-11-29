using System.Data;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Igraonica.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private const string ConflictMessage = "Termin je u medjuvremenu zauzet od strane druge rezervacije.";

    private readonly ApplicationDbContext _db;

    public UnitOfWork(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IDbContextTransactionHandle> BeginTransactionAsync(IsolationLevel level, CancellationToken ct)
    {
        var transaction = await _db.Database.BeginTransactionAsync(level, ct);
        return new TransactionHandle(transaction);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (IsConflict(ex))
        {
            throw new ConcurrencyConflictException(ConflictMessage);
        }
    }

    // PostgreSQL pod nivoom Serializable odbija transakciju sa SQLSTATE 40001, a
    // delimicni jedinstveni indeks nad terminom sa 23505. EF Core gresku moze da
    // umota u vise slojeva, pa se pretrazuje ceo lanac izuzetaka.
    private static bool IsConflict(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
                return true;

            if (current is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Reservations_ActiveSlot" })
                return true;
        }

        return false;
    }

    private sealed class TransactionHandle : IDbContextTransactionHandle
    {
        private readonly IDbContextTransaction _transaction;

        public TransactionHandle(IDbContextTransaction transaction)
        {
            _transaction = transaction;
        }

        public async Task CommitAsync(CancellationToken ct)
        {
            try
            {
                await _transaction.CommitAsync(ct);
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                throw new ConcurrencyConflictException(ConflictMessage);
            }
        }

        public Task RollbackAsync(CancellationToken ct) => _transaction.RollbackAsync(ct);

        public ValueTask DisposeAsync() => _transaction.DisposeAsync();
    }
}
