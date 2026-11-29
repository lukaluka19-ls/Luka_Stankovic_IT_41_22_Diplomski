using Igraonica.Application.DTOs;
using Igraonica.Domain.Enums;
using Igraonica.Domain.Repositories;

namespace Igraonica.Application.Services;

public class AdminService : IAdminService
{
    private readonly IReservationRepository _reservationRepository;
    private readonly IPackageRepository _packageRepository;
    private readonly IAuditLogRepository _auditLogRepository;

    public AdminService(
        IReservationRepository reservationRepository,
        IPackageRepository packageRepository,
        IAuditLogRepository auditLogRepository)
    {
        _reservationRepository = reservationRepository;
        _packageRepository = packageRepository;
        _auditLogRepository = auditLogRepository;
    }

    public async Task<StatisticsDto> GetStatisticsAsync(CancellationToken ct)
    {
        var rows = await _reservationRepository.GetSummaryAsync(ct);
        var packageNames = (await _packageRepository.GetAllAsync(ct)).ToDictionary(p => p.Id, p => p.Name);

        int CountOf(ReservationStatus status) => rows.Where(r => r.Status == status).Sum(r => r.Count);

        var popular = rows
            .GroupBy(r => r.PackageId)
            .Select(g => new PackagePopularityDto(
                packageNames.TryGetValue(g.Key, out var name) ? name : "Nepoznat paket",
                g.Sum(r => r.Count)))
            .OrderByDescending(p => p.Count)
            .ToList();

        var revenue = rows
            .Where(r => r.Status is ReservationStatus.Confirmed or ReservationStatus.Completed)
            .Sum(r => r.TotalPrice);

        return new StatisticsDto(
            TotalReservations: rows.Sum(r => r.Count),
            PendingConfirmation: CountOf(ReservationStatus.PendingConfirmation),
            Confirmed: CountOf(ReservationStatus.Confirmed),
            Completed: CountOf(ReservationStatus.Completed),
            CancelledByClient: CountOf(ReservationStatus.CancelledByClient),
            CancelledByAdmin: CountOf(ReservationStatus.CancelledByAdmin),
            AutoExpired: CountOf(ReservationStatus.AutoExpired),
            TotalRevenue: revenue,
            PopularPackages: popular);
    }

    public async Task<PagedResultDto<AuditLogDto>> GetAuditLogsAsync(int page, int pageSize, CancellationToken ct)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);

        var result = await _auditLogRepository.GetPagedAsync(page, pageSize, ct);
        var items = result.Items
            .Select(a => new AuditLogDto(a.Id, a.UserId, a.Action, a.EntityName, a.Details, a.Timestamp))
            .ToList();

        return new PagedResultDto<AuditLogDto>(items, result.TotalCount, result.Page, result.PageSize);
    }
}
