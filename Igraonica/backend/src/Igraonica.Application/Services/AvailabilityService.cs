using Igraonica.Application.DTOs;
using Igraonica.Application.Options;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;
using Igraonica.Domain.Rules;
using Microsoft.Extensions.Options;

namespace Igraonica.Application.Services;

public class AvailabilityService : IAvailabilityService
{
    private const int MaxRangeDays = 366;

    private readonly IReservationRepository _reservationRepository;
    private readonly BusinessRulesOptions _rules;

    public AvailabilityService(IReservationRepository reservationRepository, IOptions<BusinessRulesOptions> rules)
    {
        _reservationRepository = reservationRepository;
        _rules = rules.Value;
    }

    public async Task<IReadOnlyList<AvailabilityDayDto>> GetAvailabilityAsync(
        DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from)
            (from, to) = (to, from);

        if (to.DayNumber - from.DayNumber > MaxRangeDays)
            throw new DomainValidationException($"Raspon datuma ne sme biti duzi od {MaxRangeDays} dana.");

        var booked = await _reservationRepository.GetBookedTimeSlotsInRangeAsync(from, to, ct);

        var days = new List<AvailabilityDayDto>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var capacity = CapacityRules.GetDailyCapacity(date, _rules.WeekdayCapacity, _rules.WeekendCapacity);
            var slots = booked.TryGetValue(date, out var ids) ? ids : [];

            days.Add(new AvailabilityDayDto(
                date,
                CapacityRules.IsWeekend(date),
                capacity,
                slots.Count,
                Math.Max(0, capacity - slots.Count),
                slots));
        }

        return days;
    }
}
