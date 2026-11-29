using Igraonica.Domain.Entities;
using Igraonica.Domain.Enums;
using Igraonica.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Igraonica.Infrastructure.Persistence.Repositories;

public class ReservationRepository : IReservationRepository
{
    private static readonly ReservationStatus[] ActiveStatuses =
    [
        ReservationStatus.PendingConfirmation, ReservationStatus.Confirmed,
    ];

    private readonly ApplicationDbContext _db;

    public ReservationRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    public Task<Reservation?> GetByIdAsync(Guid id, CancellationToken ct) =>
        _db.Reservations.FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<int> CountActiveByDateAsync(DateOnly date, CancellationToken ct) =>
        _db.Reservations.CountAsync(r => r.EventDate == date && ActiveStatuses.Contains(r.Status), ct);

    public Task<bool> IsTimeSlotTakenAsync(DateOnly date, Guid timeSlotId, CancellationToken ct) =>
        _db.Reservations.AnyAsync(r =>
            r.EventDate == date && r.TimeSlotId == timeSlotId && ActiveStatuses.Contains(r.Status), ct);

    public async Task<PagedResult<Reservation>> GetByUserAsync(
        Guid userId, int page, int pageSize, CancellationToken ct)
    {
        var query = _db.Reservations.Where(r => r.UserId == userId).OrderByDescending(r => r.CreatedAt);
        return await ToPagedAsync(query, page, pageSize, ct);
    }

    public async Task<PagedResult<Reservation>> GetFilteredAsync(ReservationFilter filter, CancellationToken ct)
    {
        var query = _db.Reservations.AsQueryable();

        if (filter.Status is not null)
            query = query.Where(r => r.Status == filter.Status);

        if (filter.FromDate is not null)
            query = query.Where(r => r.EventDate >= filter.FromDate);

        if (filter.ToDate is not null)
            query = query.Where(r => r.EventDate <= filter.ToDate);

        if (filter.UserId is not null)
            query = query.Where(r => r.UserId == filter.UserId);

        return await ToPagedAsync(query.OrderByDescending(r => r.CreatedAt), filter.Page, filter.PageSize, ct);
    }

    public async Task<IReadOnlyList<Reservation>> GetDueForExpirationAsync(DateTimeOffset now, CancellationToken ct) =>
        await _db.Reservations
            .Where(r => r.Status == ReservationStatus.PendingConfirmation && r.ConfirmationDeadline <= now)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Reservation>> GetDueForCompletionAsync(DateTimeOffset now, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        return await _db.Reservations
            .Where(r => r.Status == ReservationStatus.Confirmed && r.EventDate < today)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<DateOnly, IReadOnlyList<Guid>>> GetBookedTimeSlotsInRangeAsync(
        DateOnly from, DateOnly to, CancellationToken ct)
    {
        var rows = await _db.Reservations
            .Where(r => r.EventDate >= from && r.EventDate <= to && ActiveStatuses.Contains(r.Status))
            .Select(r => new { r.EventDate, r.TimeSlotId })
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.EventDate)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(r => r.TimeSlotId).ToList());
    }

    public async Task<IReadOnlyList<ReservationSummaryRow>> GetSummaryAsync(CancellationToken ct) =>
        await _db.Reservations
            .GroupBy(r => new { r.Status, r.PackageId })
            .Select(g => new ReservationSummaryRow(g.Key.Status, g.Key.PackageId, g.Count(), g.Sum(r => r.TotalPrice)))
            .ToListAsync(ct);

    public async Task AddAsync(Reservation reservation, CancellationToken ct) =>
        await _db.Reservations.AddAsync(reservation, ct);

    private static async Task<PagedResult<Reservation>> ToPagedAsync(
        IQueryable<Reservation> query, int page, int pageSize, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<Reservation>(items, total, page, pageSize);
    }
}
