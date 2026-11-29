using System.Text.Json;
using Igraonica.Application.Abstractions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Mappings;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;

namespace Igraonica.Application.Services;

public class PackageService : IPackageService
{
    private readonly IPackageRepository _packageRepository;
    private readonly IAuditLogRepository _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ICurrentUserService _currentUser;

    public PackageService(
        IPackageRepository packageRepository,
        IAuditLogRepository auditLog,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ICurrentUserService currentUser)
    {
        _packageRepository = packageRepository;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<PackageDto>> GetActiveAsync(CancellationToken ct) =>
        (await _packageRepository.GetActivePackagesAsync(ct)).Select(p => p.ToDto()).ToList();

    public async Task<IReadOnlyList<PackageDto>> GetAllAsync(CancellationToken ct) =>
        (await _packageRepository.GetAllAsync(ct)).Select(p => p.ToDto()).ToList();

    public async Task<PackageDto> UpdateAsync(Guid id, UpdatePackageRequest request, CancellationToken ct)
    {
        var package = await _packageRepository.GetByIdAsync(id, ct)
            ?? throw new EntityNotFoundException("Paket nije pronadjen.");

        package.UpdateDetails(request.Name, request.Description);
        package.UpdatePricing(request.BasePrice, request.PricePerChild);

        if (request.IsActive)
            package.Activate();
        else
            package.Deactivate();

        await _auditLog.AddAsync(AuditLog.Create(_currentUser.UserId, "UpdatePackage", nameof(Package),
            JsonSerializer.Serialize(new { entityId = id, data = request }), _clock.UtcNow), ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return package.ToDto();
    }
}
