using System.Data;
using Igraonica.Application.Abstractions;
using Igraonica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Igraonica.Infrastructure.Services;

// Broj rezervacije dolazi iz sekvence u bazi, pa je jedinstven bez obzira na transakciju.
public class ReservationNumberGenerator : IReservationNumberGenerator
{
    private readonly ApplicationDbContext _db;
    private readonly IDateTimeProvider _clock;

    public ReservationNumberGenerator(ApplicationDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<string> NextAsync(CancellationToken ct)
    {
        var connection = _db.Database.GetDbConnection();
        var wasClosed = connection.State != ConnectionState.Open;
        if (wasClosed)
            await connection.OpenAsync(ct);

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT nextval('reservation_number_seq')";
            command.Transaction = _db.Database.CurrentTransaction?.GetDbTransaction();

            var value = Convert.ToInt64(await command.ExecuteScalarAsync(ct));
            return $"REZ-{_clock.UtcNow.Year}-{value:D5}";
        }
        finally
        {
            if (wasClosed)
                await connection.CloseAsync();
        }
    }
}
