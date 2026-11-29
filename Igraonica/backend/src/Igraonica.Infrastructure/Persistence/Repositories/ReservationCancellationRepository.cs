using Igraonica.Domain.Entities;
using Igraonica.Domain.Repositories;

namespace Igraonica.Infrastructure.Persistence.Repositories;

public class ReservationCancellationRepository : IReservationCancellationRepository
{
    private readonly ApplicationDbContext _db;

    public ReservationCancellationRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(ReservationCancellation cancellation, CancellationToken ct) =>
        await _db.ReservationCancellations.AddAsync(cancellation, ct);
}
