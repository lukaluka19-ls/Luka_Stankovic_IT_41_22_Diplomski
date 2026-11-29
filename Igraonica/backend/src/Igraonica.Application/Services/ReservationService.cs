using System.Data;
using System.Text.Json;
using Igraonica.Application.Abstractions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Emails;
using Igraonica.Application.Mappings;
using Igraonica.Application.Options;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Enums;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;
using Igraonica.Domain.Rules;
using Microsoft.Extensions.Options;

namespace Igraonica.Application.Services;

public class ReservationService : IReservationService
{
    private readonly IReservationRepository _reservationRepository;
    private readonly IReservationCancellationRepository _cancellationRepository;
    private readonly IPackageRepository _packageRepository;
    private readonly ITimeSlotRepository _timeSlotRepository;
    private readonly IUserRepository _userRepository;
    private readonly IOutboxRepository _outbox;
    private readonly IAuditLogRepository _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IReservationNumberGenerator _numberGenerator;
    private readonly BusinessRulesOptions _rules;

    public ReservationService(
        IReservationRepository reservationRepository,
        IReservationCancellationRepository cancellationRepository,
        IPackageRepository packageRepository,
        ITimeSlotRepository timeSlotRepository,
        IUserRepository userRepository,
        IOutboxRepository outbox,
        IAuditLogRepository auditLog,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IReservationNumberGenerator numberGenerator,
        IOptions<BusinessRulesOptions> rules)
    {
        _reservationRepository = reservationRepository;
        _cancellationRepository = cancellationRepository;
        _packageRepository = packageRepository;
        _timeSlotRepository = timeSlotRepository;
        _userRepository = userRepository;
        _outbox = outbox;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _numberGenerator = numberGenerator;
        _rules = rules.Value;
    }

    public async Task<ReservationDto> CreateAsync(CreateReservationRequest request, Guid userId, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(userId, ct)
            ?? throw new EntityNotFoundException("Korisnik nije pronadjen.");

        if (!user.IsEmailVerified)
            throw new EmailNotVerifiedException(
                "Rezervaciju moze da kreira samo korisnik koji je potvrdio svoju adresu elektronske poste.");

        var package = await _packageRepository.GetActiveAsync(request.PackageId, ct)
            ?? throw new EntityNotFoundException("Izabrani paket nije dostupan.");

        var timeSlot = await _timeSlotRepository.GetByIdAsync(request.TimeSlotId, ct);
        if (timeSlot is null || !timeSlot.IsActive)
            throw new EntityNotFoundException("Izabrani termin nije dostupan.");

        // Bez nivoa izolacije Serializable dva istovremena zahteva za isti datum
        // mogla bi oba da prodju proveru kapaciteta pre nego sto bilo koji upise podatak.
        await using var tx = await _unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var existing = await _reservationRepository.CountActiveByDateAsync(request.EventDate, ct);

        CapacityRules.EnsureCapacityAvailable(request.EventDate, existing,
            _rules.WeekdayCapacity, _rules.WeekendCapacity);

        if (await _reservationRepository.IsTimeSlotTakenAsync(request.EventDate, request.TimeSlotId, ct))
            throw new TimeSlotUnavailableException(
                $"Termin \"{timeSlot.Name}\" je vec zauzet za {request.EventDate:dd.MM.yyyy.}. Izaberite drugi termin.");

        var reservation = Reservation.Create(userId, request.ChildName, request.ChildAge,
            request.EventDate, request.TimeSlotId, request.NumberOfChildren, package,
            _clock.UtcNow, _rules.ConfirmationDeadlineDays);

        reservation.AssignNumber(await _numberGenerator.NextAsync(ct));

        await _reservationRepository.AddAsync(reservation, ct);
        await EnqueueEmailAsync(OutboxMessageType.ReservationCreated, user.Email,
            EmailTemplates.ReservationCreated(reservation), ct);
        await AddAuditLogAsync(userId, "CreateReservation", reservation.Id, new
        {
            reservation.ReservationNumber, reservation.EventDate, reservation.TotalPrice,
        }, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            // Druga transakcija je u medjuvremenu zauzela termin.
            throw new CapacityExceededException(
                $"Termin za {request.EventDate:dd.MM.yyyy.} je upravo zauzet. Molimo izaberite drugi datum ili termin.");
        }

        return reservation.ToDto(package, timeSlot, _clock.UtcNow);
    }

    public async Task CancelByClientAsync(Guid id, Guid userId, string reason, CancellationToken ct)
    {
        var reservation = await GetReservationAsync(id, ct);

        if (reservation.UserId != userId)
            throw new ForbiddenException("Nemate pravo pristupa ovoj rezervaciji.");

        reservation.CancelByClient(reason, _clock.UtcNow, _rules.CancellationNoticeDays);

        await _cancellationRepository.AddAsync(
            ReservationCancellation.Create(reservation.Id, reason, _clock.UtcNow, userId), ct);

        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is not null)
            await EnqueueEmailAsync(OutboxMessageType.ReservationCancelled, user.Email,
                EmailTemplates.ReservationCancelled(reservation, reason), ct);

        await AddAuditLogAsync(userId, "CancelReservationByClient", reservation.Id, new { reason }, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task CancelByAdminAsync(Guid id, Guid adminId, string? reason, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(reason) && reason.Trim().Length < _rules.MinCancellationReasonLength)
            throw new DomainValidationException(
                $"Razlog otkazivanja mora imati najmanje {_rules.MinCancellationReasonLength} znakova ili ostati prazan.");

        var reservation = await GetReservationAsync(id, ct);

        reservation.CancelByAdmin(_clock.UtcNow);

        var effectiveReason = string.IsNullOrWhiteSpace(reason)
            ? "Rezervacija je otkazana od strane administratora igraonice."
            : reason.Trim();

        await _cancellationRepository.AddAsync(
            ReservationCancellation.Create(reservation.Id, effectiveReason, _clock.UtcNow, adminId), ct);

        var user = await _userRepository.GetByIdAsync(reservation.UserId, ct);
        if (user is not null)
            await EnqueueEmailAsync(OutboxMessageType.ReservationCancelled, user.Email,
                EmailTemplates.ReservationCancelled(reservation, effectiveReason), ct);

        await AddAuditLogAsync(adminId, "CancelReservationByAdmin", reservation.Id,
            new { reason = effectiveReason }, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<ReservationDto> ConfirmArrivalAsync(Guid id, Guid adminId, CancellationToken ct)
    {
        var reservation = await GetReservationAsync(id, ct);

        reservation.ConfirmArrival(_clock.UtcNow);

        var user = await _userRepository.GetByIdAsync(reservation.UserId, ct);
        if (user is not null)
            await EnqueueEmailAsync(OutboxMessageType.ReservationConfirmed, user.Email,
                EmailTemplates.ReservationConfirmed(reservation), ct);

        await AddAuditLogAsync(adminId, "ConfirmReservationArrival", reservation.Id, new { }, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return await ToDtoAsync(reservation, ct);
    }

    public async Task<ReservationDto> GetByIdAsync(Guid id, Guid requestingUserId, bool isAdmin, CancellationToken ct)
    {
        var reservation = await GetReservationAsync(id, ct);

        if (!isAdmin && reservation.UserId != requestingUserId)
            throw new ForbiddenException("Nemate pravo pristupa ovoj rezervaciji.");

        return await ToDtoAsync(reservation, ct);
    }

    public async Task<PagedResultDto<ReservationDto>> GetByUserAsync(
        Guid userId, int page, int pageSize, CancellationToken ct)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var result = await _reservationRepository.GetByUserAsync(userId, page, pageSize, ct);
        return await MapPagedAsync(result, ct);
    }

    public async Task<PagedResultDto<ReservationDto>> GetFilteredAsync(
        AdminReservationFilterQuery query, CancellationToken ct)
    {
        ReservationStatus? status = null;
        if (!string.IsNullOrWhiteSpace(query.Status) &&
            Enum.TryParse<ReservationStatus>(query.Status, true, out var parsed))
        {
            status = parsed;
        }

        var (page, pageSize) = Paging.Normalize(query.Page, query.PageSize);
        var filter = new ReservationFilter(status, query.FromDate, query.ToDate, query.UserId, page, pageSize);

        var result = await _reservationRepository.GetFilteredAsync(filter, ct);
        return await MapPagedAsync(result, ct);
    }

    public async Task<int> ExpireOverdueReservationsAsync(CancellationToken ct)
    {
        var due = await _reservationRepository.GetDueForExpirationAsync(_clock.UtcNow, ct);
        var count = 0;

        foreach (var reservation in due)
        {
            try
            {
                reservation.AutoExpire(_clock.UtcNow);

                var user = await _userRepository.GetByIdAsync(reservation.UserId, ct);
                if (user is not null)
                    await EnqueueEmailAsync(OutboxMessageType.ReservationAutoExpired, user.Email,
                        EmailTemplates.ReservationAutoExpired(reservation, _rules.ConfirmationDeadlineDays), ct);

                await AddAuditLogAsync(reservation.UserId, "AutoExpireReservation", reservation.Id, new { }, ct);
                await _unitOfWork.SaveChangesAsync(ct);
                count++;
            }
            catch (DomainException)
            {
                // Vec obradjena u medjuvremenu - preskace se.
            }
        }

        return count;
    }

    public async Task<int> CompleteOverdueReservationsAsync(CancellationToken ct)
    {
        var due = await _reservationRepository.GetDueForCompletionAsync(_clock.UtcNow, ct);
        var count = 0;

        foreach (var reservation in due)
        {
            try
            {
                reservation.Complete(_clock.UtcNow);
                await _unitOfWork.SaveChangesAsync(ct);
                count++;
            }
            catch (DomainException)
            {
            }
        }

        return count;
    }

    private async Task<Reservation> GetReservationAsync(Guid id, CancellationToken ct) =>
        await _reservationRepository.GetByIdAsync(id, ct)
            ?? throw new EntityNotFoundException("Rezervacija nije pronadjena.");

    private async Task<ReservationDto> ToDtoAsync(Reservation reservation, CancellationToken ct)
    {
        var package = await _packageRepository.GetByIdAsync(reservation.PackageId, ct);
        var timeSlot = await _timeSlotRepository.GetByIdAsync(reservation.TimeSlotId, ct);
        return reservation.ToDto(package!, timeSlot!, _clock.UtcNow);
    }

    private async Task<PagedResultDto<ReservationDto>> MapPagedAsync(
        PagedResult<Reservation> result, CancellationToken ct)
    {
        var packages = (await _packageRepository.GetAllAsync(ct)).ToDictionary(p => p.Id);
        var timeSlots = (await _timeSlotRepository.GetAllAsync(ct)).ToDictionary(t => t.Id);

        var items = result.Items
            .Select(r => r.ToDto(packages[r.PackageId], timeSlots[r.TimeSlotId], _clock.UtcNow))
            .ToList();

        return new PagedResultDto<ReservationDto>(items, result.TotalCount, result.Page, result.PageSize);
    }

    private Task EnqueueEmailAsync(OutboxMessageType type, string recipient,
        (string Subject, string Body) email, CancellationToken ct) =>
        _outbox.AddAsync(OutboxMessage.Create(type, recipient, email.Subject, email.Body, _clock.UtcNow), ct);

    private Task AddAuditLogAsync(Guid userId, string action, Guid entityId, object details, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(new { entityId, data = details });
        return _auditLog.AddAsync(AuditLog.Create(userId, action, nameof(Reservation), json, _clock.UtcNow), ct);
    }
}
