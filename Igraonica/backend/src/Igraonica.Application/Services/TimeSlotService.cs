using System.Text.Json;
using Igraonica.Application.Abstractions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Mappings;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;

namespace Igraonica.Application.Services;

public class TimeSlotService : ITimeSlotService
{
    private readonly ITimeSlotRepository _timeSlotRepository;
    private readonly IAuditLogRepository _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ICurrentUserService _currentUser;

    public TimeSlotService(
        ITimeSlotRepository timeSlotRepository,
        IAuditLogRepository auditLog,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ICurrentUserService currentUser)
    {
        _timeSlotRepository = timeSlotRepository;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<TimeSlotDto>> GetActiveAsync(CancellationToken ct) =>
        (await _timeSlotRepository.GetActiveAsync(ct)).Select(t => t.ToDto()).ToList();

    public async Task<IReadOnlyList<TimeSlotDto>> GetAllAsync(CancellationToken ct) =>
        (await _timeSlotRepository.GetAllAsync(ct)).Select(t => t.ToDto()).ToList();

    public async Task<TimeSlotDto> CreateAsync(CreateTimeSlotRequest request, CancellationToken ct)
    {
        var timeSlot = TimeSlot.Create(request.StartTime, request.EndTime, request.Name);
        await _timeSlotRepository.AddAsync(timeSlot, ct);

        await _auditLog.AddAsync(AuditLog.Create(_currentUser.UserId, "CreateTimeSlot", nameof(TimeSlot),
            JsonSerializer.Serialize(new { entityId = timeSlot.Id, data = request }), _clock.UtcNow), ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return timeSlot.ToDto();
    }

    public async Task<TimeSlotDto> SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var timeSlot = await _timeSlotRepository.GetByIdAsync(id, ct)
            ?? throw new EntityNotFoundException("Termin nije pronadjen.");

        if (isActive)
            timeSlot.Activate();
        else
            timeSlot.Deactivate();

        await _auditLog.AddAsync(AuditLog.Create(_currentUser.UserId, isActive ? "ActivateTimeSlot" : "DeactivateTimeSlot",
            nameof(TimeSlot), JsonSerializer.Serialize(new { entityId = timeSlot.Id }), _clock.UtcNow), ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return timeSlot.ToDto();
    }
}
